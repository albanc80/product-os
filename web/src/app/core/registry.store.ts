import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { Api } from './api.service';
import { Person, RegisterDescriptor, layerName } from './models';

export interface LayerGroup {
  layer: number;
  name: string;
  registers: RegisterDescriptor[];
}

/**
 * Loads the register catalogue + people roster once and caches them.
 * Backs the layer-grouped sidebar and owner-GUID → display-name resolution.
 */
@Injectable({ providedIn: 'root' })
export class RegistryStore {
  private readonly api = inject(Api);

  private readonly _registers = signal<RegisterDescriptor[]>([]);
  private readonly _people = signal<Person[]>([]);
  private readonly _loaded = signal(false);
  private readonly _failed = signal(false);
  private loading?: Promise<void>;

  readonly registers = this._registers.asReadonly();
  readonly people = this._people.asReadonly();
  readonly loaded = this._loaded.asReadonly();
  readonly failed = this._failed.asReadonly();

  readonly groupedByLayer = computed<LayerGroup[]>(() => {
    const byLayer = new Map<number, RegisterDescriptor[]>();
    for (const reg of this._registers()) {
      const bucket = byLayer.get(reg.layer) ?? [];
      bucket.push(reg);
      byLayer.set(reg.layer, bucket);
    }
    return [...byLayer.entries()]
      .sort((a, b) => a[0] - b[0])
      .map(([layer, registers]) => ({
        layer,
        name: layerName(layer),
        registers: registers.sort((a, b) => a.displayName.localeCompare(b.displayName))
      }));
  });

  private readonly _peopleById = computed(() => {
    const map = new Map<string, Person>();
    for (const p of this._people()) map.set(p.id, p);
    return map;
  });

  bySlug(slug: string): RegisterDescriptor | undefined {
    return this._registers().find((r) => r.slug === slug);
  }

  personName(id: string | null | undefined): string {
    if (!id) return '';
    return this._peopleById().get(id)?.displayName ?? id;
  }

  async ensureLoaded(): Promise<void> {
    if (this._loaded()) return;
    const pending = this.loading ??= this.loadInternal();
    try {
      await pending;
    } finally {
      if (this.loading === pending) this.loading = undefined;
    }
  }

  /** Force a reload (e.g. after a workbook import adds registers/people). */
  async reload(): Promise<void> {
    this._loaded.set(false);
    this.loading = undefined;
    await this.ensureLoaded();
  }

  private async loadInternal(): Promise<void> {
    this._failed.set(false);
    try {
      const [registers, people] = await Promise.all([
        firstValueFrom(this.api.registers()),
        firstValueFrom(this.api.people(true))
      ]);
      this._registers.set(registers);
      this._people.set(people);
      this._loaded.set(true);
    } catch (error) {
      this._failed.set(true);
      throw error;
    }
  }
}
