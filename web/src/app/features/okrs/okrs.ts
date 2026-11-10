import { Component, computed, inject, signal } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { RouterLink } from '@angular/router';
import { CardModule } from 'primeng/card';
import { TagModule } from 'primeng/tag';
import { ProgressBarModule } from 'primeng/progressbar';
import { Api } from '../../core/api.service';
import { IdentityService } from '../../core/identity.service';
import { RegistryStore } from '../../core/registry.store';
import { KeyResult, KeyResultRequest, Objective, OkrStatus } from '../../core/models';
import { keyResultProgress, okrProgress, okrSeverity, okrStatusLabels } from '../../shared/okr-utils';

interface KrForm {
  description: string;
  baseline: string;
  target: string;
  current: string;
  unit: string;
  linkedOutcome: string;
  ownerId: string;
  status: OkrStatus;
}

const EMPTY_KR: KrForm = {
  description: '',
  baseline: '',
  target: '',
  current: '',
  unit: '',
  linkedOutcome: '',
  ownerId: '',
  status: 'NotStarted'
};

/** Statuses offered in the KR editor — mirrors the Domain OkrStatus enum. */
const STATUSES: OkrStatus[] = ['NotStarted', 'Planned', 'InProgress', 'OnTrack', 'AtRisk', 'Done'];

/**
 * OKRs (spec §4.2) — the genuinely vacant slot in the MS stack now that Viva
 * Goals has retired (see plan §5A). Objectives with their key results and a
 * best-effort numeric progress bar. Objectives are edited through the generic
 * register form (link-outs); key results are managed inline here.
 */
@Component({
  selector: 'app-okrs',
  imports: [NgTemplateOutlet, RouterLink, CardModule, TagModule, ProgressBarModule],
  templateUrl: './okrs.html',
  styleUrl: './okrs.scss'
})
export class Okrs {
  private readonly api = inject(Api);
  private readonly registry = inject(RegistryStore);
  private readonly identity = inject(IdentityService);

  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly objectives = signal<Objective[]>([]);

  protected readonly canWrite = this.identity.canWrite;
  protected readonly canDelete = this.identity.canDelete;
  protected readonly statuses = STATUSES;
  protected readonly statusLabels = okrStatusLabels;

  protected okrProgress = okrProgress;
  protected okrSeverity = okrSeverity;

  // Inline KR editor state. Only one form is open at a time.
  protected readonly creatingFor = signal<string | null>(null); // objectiveId being added to
  protected readonly editingKrId = signal<string | null>(null);
  protected readonly krForm = signal<KrForm>({ ...EMPTY_KR });
  protected readonly saving = signal(false);
  protected readonly busyKrId = signal<string | null>(null);
  protected readonly savedNote = signal(false);
  private savedTimer: ReturnType<typeof setTimeout> | null = null;

  /** Active people for the owner picker. */
  protected readonly ownerOptions = computed(() =>
    this.registry.people().filter((p) => p.isActive)
  );

  constructor() {
    void this.registry.ensureLoaded();
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.error.set(null);
    this.api.okrs().subscribe({
      next: (objectives) => {
        this.objectives.set(objectives);
        this.loading.set(false);
      },
      error: (e) => {
        this.error.set(this.describe(e, 'load the OKRs'));
        this.loading.set(false);
      }
    });
  }

  protected owner(id?: string | null): string {
    return this.registry.personName(id);
  }

  protected krProgress(kr: KeyResult): number | null {
    return keyResultProgress(kr);
  }

  // ---- Create KR ----
  protected openCreate(objectiveId: string): void {
    this.krForm.set({ ...EMPTY_KR });
    this.editingKrId.set(null);
    this.creatingFor.set(objectiveId);
  }

  protected cancelForm(): void {
    this.creatingFor.set(null);
    this.editingKrId.set(null);
  }

  protected patchForm<K extends keyof KrForm>(key: K, value: KrForm[K]): void {
    this.krForm.set({ ...this.krForm(), [key]: value });
  }

  protected submitCreate(event: Event, objectiveId: string): void {
    event.preventDefault();
    const form = this.krForm();
    if (!form.description.trim() || this.saving()) return;
    this.saving.set(true);
    this.error.set(null);
    this.api.createKeyResult(objectiveId, this.toRequest(form)).subscribe({
      next: () => this.afterMutation(),
      error: (e) => {
        this.error.set(this.describe(e, 'add the key result'));
        this.saving.set(false);
      }
    });
  }

  // ---- Edit KR ----
  protected startEdit(kr: KeyResult): void {
    this.creatingFor.set(null);
    this.editingKrId.set(kr.id);
    this.krForm.set({
      description: kr.description,
      baseline: kr.baseline ?? '',
      target: kr.target ?? '',
      current: kr.current ?? '',
      unit: kr.unit ?? '',
      linkedOutcome: kr.linkedOutcome ?? '',
      ownerId: kr.ownerId ?? '',
      status: kr.status
    });
  }

  protected submitEdit(event: Event, kr: KeyResult): void {
    event.preventDefault();
    const form = this.krForm();
    if (!form.description.trim() || this.saving()) return;
    this.saving.set(true);
    this.error.set(null);
    this.api.updateKeyResult(kr.id, this.toRequest(form)).subscribe({
      next: () => this.afterMutation(),
      error: (e) => {
        this.error.set(this.describe(e, 'update the key result'));
        this.saving.set(false);
      }
    });
  }

  // ---- Delete KR ----
  protected remove(kr: KeyResult): void {
    if (this.busyKrId()) return;
    const confirmed = window.confirm(`Remove key result "${kr.description}"? This can't be undone.`);
    if (!confirmed) return;
    this.busyKrId.set(kr.id);
    this.error.set(null);
    this.api.deleteKeyResult(kr.id).subscribe({
      next: () => {
        this.busyKrId.set(null);
        this.flash();
        this.load();
      },
      error: (e) => {
        this.error.set(this.describe(e, 'remove the key result'));
        this.busyKrId.set(null);
      }
    });
  }

  private afterMutation(): void {
    this.saving.set(false);
    this.creatingFor.set(null);
    this.editingKrId.set(null);
    this.flash();
    this.load();
  }

  private toRequest(form: KrForm): KeyResultRequest {
    return {
      description: form.description.trim(),
      baseline: form.baseline.trim() || null,
      target: form.target.trim() || null,
      current: form.current.trim() || null,
      unit: form.unit.trim() || null,
      linkedOutcome: form.linkedOutcome.trim() || null,
      ownerId: form.ownerId || null,
      status: form.status
    };
  }

  private describe(err: unknown, action: string): string {
    const status = (err as { status?: number })?.status;
    if (status === 403) return `You don't have permission to ${action}.`;
    if (status === 404) return 'That objective or key result no longer exists.';
    if (status === 400) return `Could not ${action}: please check the fields and try again.`;
    return `Could not ${action}. Please try again.`;
  }

  private flash(): void {
    this.savedNote.set(true);
    if (this.savedTimer) clearTimeout(this.savedTimer);
    this.savedTimer = setTimeout(() => this.savedNote.set(false), 1800);
  }
}
