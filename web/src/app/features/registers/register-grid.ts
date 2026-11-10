import {
  Component,
  computed,
  effect,
  inject,
  input,
  signal
} from '@angular/core';
import { RouterLink } from '@angular/router';
import { TableLazyLoadEvent, TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { ButtonModule } from 'primeng/button';
import { Api } from '../../core/api.service';
import { RegistryStore } from '../../core/registry.store';
import { FieldDescriptor, GapItem, RegisterRecord } from '../../core/models';
import { camel, displayValue, recordLabel, visibleFields } from '../../shared/record-utils';

@Component({
  selector: 'app-register-grid',
  imports: [RouterLink, TableModule, TagModule, ButtonModule],
  templateUrl: './register-grid.html',
  styleUrl: './registers.scss'
})
export class RegisterGrid {
  private readonly api = inject(Api);
  private readonly registry = inject(RegistryStore);

  /** Bound from the `:slug` route param via component input binding. */
  readonly slug = input.required<string>();

  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly rows = signal<RegisterRecord[]>([]);
  protected readonly total = signal(0);
  protected readonly search = signal('');
  protected readonly gapCounts = signal(new Map<string, number>());

  protected readonly pageSize = 25;
  private lastEvent: TableLazyLoadEvent = { first: 0, rows: this.pageSize };

  protected readonly descriptor = computed(() => this.registry.bySlug(this.slug()));
  protected readonly title = computed(
    () => this.descriptor()?.displayName ?? this.slug()
  );
  protected readonly columns = computed<FieldDescriptor[]>(() =>
    visibleFields(this.descriptor()).slice(0, 8)
  );
  protected readonly canWrite = computed(() => this.registry.registers().length >= 0);

  constructor() {
    // Reload whenever the slug changes (navigation between registers reuses the component).
    effect(() => {
      const slug = this.slug();
      void this.registry.ensureLoaded();
      this.loadGaps(slug);
      this.load(slug, this.lastEvent);
    });
  }

  protected onLazyLoad(event: TableLazyLoadEvent): void {
    this.lastEvent = event;
    this.load(this.slug(), event);
  }

  protected applySearch(): void {
    this.lastEvent = { ...this.lastEvent, first: 0 };
    this.load(this.slug(), this.lastEvent);
  }

  protected clearSearch(): void {
    this.search.set('');
    this.applySearch();
  }

  protected cell(row: RegisterRecord, field: FieldDescriptor): string {
    const key = camel(field.name);
    const value = row[key];
    if (field.isOwnerRef && typeof value === 'string') {
      return this.registry.personName(value);
    }
    return displayValue(value);
  }

  protected label(row: RegisterRecord): string {
    return recordLabel(row, this.descriptor());
  }

  /** camelCase JSON key for a Pascal field name (row access + sort field). */
  protected lower(name: string): string {
    return camel(name);
  }

  protected gapsFor(row: RegisterRecord): number {
    return this.gapCounts().get(row['id'] as string) ?? 0;
  }

  private load(slug: string, event: TableLazyLoadEvent): void {
    this.loading.set(true);
    this.error.set(null);
    const first = event.first ?? 0;
    const take = event.rows ?? this.pageSize;
    const sortField = Array.isArray(event.sortField) ? event.sortField[0] : event.sortField;
    const desc = sortField ? event.sortOrder === -1 : true;
    this.api
      .list(slug, {
        skip: first,
        take,
        sort: sortField ? pascal(sortField) : undefined,
        desc,
        q: this.search().trim() || undefined
      })
      .subscribe({
        next: (page) => {
          this.rows.set(page.items);
          this.total.set(page.total);
          this.loading.set(false);
        },
        error: () => {
          this.error.set('Could not load records.');
          this.rows.set([]);
          this.total.set(0);
          this.loading.set(false);
        }
      });
  }

  private loadGaps(slug: string): void {
    this.api.gapsFor(slug).subscribe({
      next: (gaps: GapItem[]) => {
        const map = new Map<string, number>();
        for (const g of gaps) map.set(g.entityId, (map.get(g.entityId) ?? 0) + 1);
        this.gapCounts.set(map);
      },
      error: () => this.gapCounts.set(new Map())
    });
  }
}

function pascal(name: string): string {
  return name ? name.charAt(0).toUpperCase() + name.slice(1) : name;
}
