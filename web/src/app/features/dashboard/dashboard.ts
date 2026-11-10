import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom, forkJoin } from 'rxjs';
import { CardModule } from 'primeng/card';
import { TagModule } from 'primeng/tag';
import { TableModule } from 'primeng/table';
import { ProgressBarModule } from 'primeng/progressbar';
import { Api } from '../../core/api.service';
import { RegistryStore } from '../../core/registry.store';
import {
  GapItem,
  Objective,
  RegisterDescriptor,
  RegisterRecord,
  layerName
} from '../../core/models';
import { okrProgress, okrSeverity, okrStatusLabels } from '../../shared/okr-utils';
import { recordLabel } from '../../shared/record-utils';

interface ProductRow {
  id: string;
  label: string;
  gaps: number;
}

@Component({
  selector: 'app-dashboard',
  imports: [RouterLink, CardModule, TagModule, TableModule, ProgressBarModule],
  templateUrl: './dashboard.html',
  styleUrl: './dashboard.scss'
})
export class Dashboard {
  private readonly api = inject(Api);
  private readonly registry = inject(RegistryStore);

  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly productsUnavailable = signal(false);

  protected readonly gaps = signal<GapItem[]>([]);
  protected readonly okrs = signal<Objective[]>([]);
  protected readonly products = signal<ProductRow[]>([]);
  protected readonly componentsSlug = signal<string | null>(null);

  protected readonly people = this.registry.people;
  protected readonly layers = this.registry.groupedByLayer;

  protected readonly gapTotal = computed(() => this.gaps().length);
  protected readonly gapMissing = computed(
    () => this.gaps().filter((g) => g.kind === 'MissingRequired').length
  );
  protected readonly gapMarkers = computed(
    () => this.gaps().filter((g) => g.kind === 'OpenMarker').length
  );

  protected readonly gapsByLayer = computed(() => {
    const map = new Map<number, number>();
    for (const g of this.gaps()) map.set(g.layer, (map.get(g.layer) ?? 0) + 1);
    return [...map.entries()]
      .sort((a, b) => a[0] - b[0])
      .map(([layer, count]) => ({ layer, name: layerName(layer), count }));
  });

  protected readonly okrSummary = computed(() =>
    this.okrs().map((o) => ({
      id: o.id,
      title: o.title,
      status: okrStatusLabels[o.status],
      severity: okrSeverity(o.status),
      progress: okrProgress(o)
    }))
  );

  protected readonly registerCount = computed(() => this.registry.registers().length);

  constructor() {
    void this.load();
  }

  protected okrProgress = okrProgress;

  protected async load(): Promise<void> {
    this.loading.set(true);
    this.error.set(null);
    this.productsUnavailable.set(false);
    try {
      await this.registry.ensureLoaded();
      const slug = this.resolveComponentsSlug(this.registry.registers());
      this.componentsSlug.set(slug);

      const { gaps, okrs } = await firstValueFrom(forkJoin({
        gaps: this.api.gaps(),
        okrs: this.api.okrs()
      }));
      this.gaps.set(gaps);
      this.okrs.set(okrs);
      if (slug) await this.loadProducts(slug, gaps);
    } catch {
      this.error.set('Dashboard data is unavailable. Check that Product OS is running, then retry.');
    } finally {
      this.loading.set(false);
    }
  }

  private async loadProducts(slug: string, gaps: GapItem[]): Promise<void> {
    const descriptor = this.registry.bySlug(slug);
    const gapCounts = new Map<string, number>();
    for (const g of gaps) {
      if (g.registerSlug === slug) {
        gapCounts.set(g.entityId, (gapCounts.get(g.entityId) ?? 0) + 1);
      }
    }
    try {
      const page = await firstValueFrom(this.api.list(slug, { take: 100, sort: 'CreatedAt', desc: false }));
      this.products.set(
        page.items.map((r: RegisterRecord) => ({
          id: r['id'] as string,
          label: recordLabel(r, descriptor),
          gaps: gapCounts.get(r['id'] as string) ?? 0
        }))
      );
    } catch {
      this.productsUnavailable.set(true);
    }
  }

  private resolveComponentsSlug(registers: RegisterDescriptor[]): string | null {
    const exact = registers.find((r) => r.slug === 'components');
    if (exact) return exact.slug;
    const byName = registers.find((r) =>
      /component|ownership|raci/i.test(`${r.displayName} ${r.module}`)
    );
    return byName?.slug ?? null;
  }
}
