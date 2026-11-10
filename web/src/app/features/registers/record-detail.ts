import { Component, computed, effect, inject, input, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { forkJoin, of } from 'rxjs';
import { catchError } from 'rxjs/operators';
import { CardModule } from 'primeng/card';
import { ButtonModule } from 'primeng/button';
import { TagModule } from 'primeng/tag';
import { Api } from '../../core/api.service';
import { RegistryStore } from '../../core/registry.store';
import { IdentityService } from '../../core/identity.service';
import {
  ChangeEvent,
  FieldChange,
  FieldDescriptor,
  Link,
  RegisterRecord
} from '../../core/models';
import { camel, displayValue, recordLabel, visibleFields } from '../../shared/record-utils';

type FieldKind = 'bool' | 'number' | 'date' | 'enum' | 'owner' | 'textarea' | 'text';

interface RelatedRow {
  slug: string | null;
  type: string;
  id: string;
  linkType: string;
  note?: string | null;
}

interface HistoryRow {
  id: string;
  action: string;
  changedBy?: string | null;
  changedAt: string;
  changes: FieldChange[];
}

const LONG_TEXT = /(description|note|summary|detail|context|rationale|body|comment|hint|criteri|mitigation|outcome|scope)/i;
const NUMERIC = new Set(['Int32', 'Int64', 'Double', 'Decimal', 'Single']);
const DATE_TYPES = new Set(['DateTime', 'DateOnly', 'DateTimeOffset']);

@Component({
  selector: 'app-record-detail',
  imports: [RouterLink, FormsModule, CardModule, ButtonModule, TagModule],
  templateUrl: './record-detail.html',
  styleUrl: './registers.scss'
})
export class RecordDetail {
  private readonly api = inject(Api);
  private readonly registry = inject(RegistryStore);
  private readonly identity = inject(IdentityService);
  private readonly router = inject(Router);

  readonly slug = input.required<string>();
  readonly id = input.required<string>();

  protected readonly loading = signal(false);
  protected readonly saving = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly fieldErrors = signal<Record<string, string[]>>({});
  protected readonly saved = signal(false);
  protected readonly editing = signal(false);

  protected readonly record = signal<RegisterRecord | null>(null);
  protected readonly form = signal<Record<string, unknown>>({});
  protected readonly history = signal<HistoryRow[]>([]);
  protected readonly related = signal<RelatedRow[]>([]);

  protected readonly canWrite = this.identity.canWrite;
  protected readonly canDelete = this.identity.canDelete;

  protected readonly descriptor = computed(() => this.registry.bySlug(this.slug()));
  protected readonly fields = computed<FieldDescriptor[]>(() => visibleFields(this.descriptor()));
  protected readonly isNew = computed(() => this.id() === 'new');
  protected readonly title = computed(() => {
    const rec = this.record();
    if (this.isNew()) return `New ${this.descriptor()?.displayName ?? this.slug()}`;
    return rec ? recordLabel(rec, this.descriptor()) : '…';
  });

  constructor() {
    effect(() => {
      const slug = this.slug();
      const id = this.id();
      void this.registry.ensureLoaded().then(() => this.load(slug, id));
    });
  }

  // ---- rendering helpers ----
  protected kind(field: FieldDescriptor): FieldKind {
    if (field.enumValues?.length) return 'enum';
    if (field.isOwnerRef) return 'owner';
    if (field.clrType === 'Boolean') return 'bool';
    if (NUMERIC.has(field.clrType)) return 'number';
    if (DATE_TYPES.has(field.clrType)) return 'date';
    if (LONG_TEXT.test(field.name)) return 'textarea';
    return 'text';
  }

  protected key(field: FieldDescriptor): string {
    return camel(field.name);
  }

  protected people() {
    return this.registry.people();
  }

  protected view(field: FieldDescriptor): string {
    const value = this.record()?.[this.key(field)];
    if (field.isOwnerRef && typeof value === 'string') {
      return this.registry.personName(value);
    }
    return displayValue(value);
  }

  /**
   * Delivery link-out (spec §5A "conductor over delivery tools"): when a field
   * holds an absolute URL — e.g. RepositoryUrl, WorkItemRef, ExternalRef, Url —
   * surface it as a real click-through. Only absolute http(s) values are
   * linkified; we never fabricate a base URL for a bare id.
   */
  protected linkHref(field: FieldDescriptor): string | null {
    const value = this.record()?.[this.key(field)];
    if (typeof value !== 'string') return null;
    const trimmed = value.trim();
    return /^https?:\/\//i.test(trimmed) ? trimmed : null;
  }

  protected formValue(field: FieldDescriptor): unknown {
    return this.form()[this.key(field)];
  }

  protected setValue(field: FieldDescriptor, value: unknown): void {
    this.form.update((f) => ({ ...f, [this.key(field)]: value }));
  }

  // ---- actions ----
  protected startEdit(): void {
    this.saved.set(false);
    this.form.set(this.toForm(this.record() ?? {}));
    this.editing.set(true);
  }

  protected cancelEdit(): void {
    if (this.isNew()) {
      void this.router.navigate(['/r', this.slug()]);
      return;
    }
    this.editing.set(false);
    this.error.set(null);
    this.fieldErrors.set({});
  }

  protected save(): void {
    this.saving.set(true);
    this.error.set(null);
    this.fieldErrors.set({});
    const payload = this.buildPayload();
    const slug = this.slug();
    const req = this.isNew()
      ? this.api.create(slug, payload)
      : this.api.update(slug, this.id(), payload);
    req.subscribe({
      next: (rec) => {
        this.saving.set(false);
        this.saved.set(true);
        this.editing.set(false);
        if (this.isNew()) {
          void this.router.navigate(['/r', slug, (rec as RegisterRecord).id]);
        } else {
          this.load(slug, this.id());
        }
      },
      error: (err) => {
        this.saving.set(false);
        this.applyError(err);
      }
    });
  }

  protected remove(): void {
    if (!confirm('Delete this record? It will be soft-deleted and recoverable by an admin.')) {
      return;
    }
    this.api.remove(this.slug(), this.id()).subscribe({
      next: () => void this.router.navigate(['/r', this.slug()]),
      error: (err) => this.applyError(err)
    });
  }

  protected parseChanges = (raw?: string | null): FieldChange[] => {
    if (!raw) return [];
    try {
      const parsed = JSON.parse(raw);
      return Array.isArray(parsed) ? (parsed as FieldChange[]) : [];
    } catch {
      return [];
    }
  };

  protected display = displayValue;

  // ---- loading ----
  private load(slug: string, id: string): void {
    this.error.set(null);
    this.fieldErrors.set({});
    if (id === 'new') {
      this.record.set(null);
      this.form.set(this.toForm({}));
      this.editing.set(true);
      this.history.set([]);
      this.related.set([]);
      return;
    }
    this.loading.set(true);
    this.editing.set(false);
    const entityType = this.descriptor()?.entityType ?? '';
    forkJoin({
      record: this.api.record(slug, id),
      history: entityType ? this.api.history(entityType, id).pipe(catchError(() => of([] as ChangeEvent[]))) : of([] as ChangeEvent[]),
      links: entityType ? this.api.links(entityType, id).pipe(catchError(() => of([] as Link[]))) : of([] as Link[])
    }).subscribe({
      next: ({ record, history, links }) => {
        this.record.set(record);
        this.form.set(this.toForm(record));
        this.history.set(
          history.map((h) => ({
            id: h.id,
            action: h.action,
            changedBy: h.changedBy,
            changedAt: h.changedAt,
            changes: this.parseChanges(h.changesJson)
          }))
        );
        this.related.set(this.mapLinks(links, entityType, id));
        this.loading.set(false);
      },
      error: () => {
        this.error.set('Record not found or could not be loaded.');
        this.loading.set(false);
      }
    });
  }

  private mapLinks(links: Link[], entityType: string, id: string): RelatedRow[] {
    return links.map((l) => {
      const isFrom = l.fromId === id && l.fromType === entityType;
      const type = isFrom ? l.toType : l.fromType;
      const otherId = isFrom ? l.toId : l.fromId;
      const target = this.registry.registers().find((r) => r.entityType === type);
      return {
        slug: target?.slug ?? null,
        type,
        id: otherId,
        linkType: l.type,
        note: l.note
      };
    });
  }

  private toForm(record: RegisterRecord | Record<string, unknown>): Record<string, unknown> {
    const out: Record<string, unknown> = {};
    for (const field of this.fields()) {
      const k = this.key(field);
      let value = (record as Record<string, unknown>)[k];
      const kind = this.kind(field);
      if (kind === 'date' && typeof value === 'string' && value) {
        value = value.slice(0, 10); // ISO → yyyy-MM-dd for <input type=date>
      }
      if (value === undefined || value === null) {
        value = kind === 'bool' ? false : '';
      }
      out[k] = value;
    }
    return out;
  }

  private buildPayload(): Record<string, unknown> {
    const form = this.form();
    const out: Record<string, unknown> = {};
    for (const field of this.fields()) {
      const k = this.key(field);
      const kind = this.kind(field);
      let value = form[k];
      if (kind === 'number') {
        value = value === '' || value === null ? null : Number(value);
      } else if (kind === 'bool') {
        value = Boolean(value);
      } else if (value === '') {
        value = null;
      }
      out[k] = value;
    }
    return out;
  }

  private applyError(err: unknown): void {
    const e = err as { status?: number; error?: { errors?: Record<string, string[]>; detail?: string; title?: string } };
    if (e?.status === 403) {
      this.error.set('You do not have permission for this action with the current role.');
      return;
    }
    if (e?.error?.errors) {
      const normalised: Record<string, string[]> = {};
      for (const [k, v] of Object.entries(e.error.errors)) {
        normalised[camel(k)] = v;
      }
      this.fieldErrors.set(normalised);
      this.error.set('Please fix the highlighted fields.');
      return;
    }
    this.error.set(e?.error?.detail ?? e?.error?.title ?? 'Save failed.');
  }

  protected errorsFor(field: FieldDescriptor): string[] {
    return this.fieldErrors()[this.key(field)] ?? [];
  }
}
