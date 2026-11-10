import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { Api } from '../../core/api.service';
import { RegistryStore } from '../../core/registry.store';
import { GapItem, layerName } from '../../core/models';

interface RegisterOption {
  slug: string;
  name: string;
}

/**
 * Gaps & Ownership backlog (spec §5.4) — surfaces every open item the importer
 * derived from the workbook's [assign]/[confirm] markers plus any missing
 * required field. This is the flagship "stop the artifacts rotting" view.
 */
@Component({
  selector: 'app-gaps',
  imports: [RouterLink, TableModule, TagModule],
  templateUrl: './gaps.html'
})
export class Gaps {
  private readonly api = inject(Api);
  private readonly registry = inject(RegistryStore);

  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly all = signal<GapItem[]>([]);

  protected readonly registerFilter = signal('');
  protected readonly kindFilter = signal('');

  protected readonly total = computed(() => this.all().length);
  protected readonly missing = computed(
    () => this.all().filter((g) => g.kind === 'MissingRequired').length
  );
  protected readonly markers = computed(
    () => this.all().filter((g) => g.kind === 'OpenMarker').length
  );

  protected readonly registers = computed<RegisterOption[]>(() => {
    const map = new Map<string, string>();
    for (const g of this.all()) map.set(g.registerSlug, g.registerName);
    return [...map.entries()]
      .map(([slug, name]) => ({ slug, name }))
      .sort((a, b) => a.name.localeCompare(b.name));
  });

  protected readonly filtered = computed(() => {
    const reg = this.registerFilter();
    const kind = this.kindFilter();
    return this.all().filter(
      (g) => (!reg || g.registerSlug === reg) && (!kind || g.kind === kind)
    );
  });

  protected layerName = layerName;

  constructor() {
    void this.registry.ensureLoaded();
    this.api.gaps().subscribe({
      next: (g) => {
        this.all.set(g);
        this.loading.set(false);
      },
      error: () => {
        this.error.set('Could not load the gap report. Is the API running?');
        this.loading.set(false);
      }
    });
  }

  protected detail(gap: GapItem): string {
    return gap.hint ?? gap.marker ?? '';
  }

  protected setRegister(value: string): void {
    this.registerFilter.set(value);
  }

  protected setKind(value: string): void {
    this.kindFilter.set(value);
  }

  protected clear(): void {
    this.registerFilter.set('');
    this.kindFilter.set('');
  }
}
