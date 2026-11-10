import { Component, computed, effect, inject, input, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { Api } from '../../core/api.service';
import { RegistryStore } from '../../core/registry.store';
import { SearchHit } from '../../core/models';

interface HitGroup {
  slug: string;
  name: string;
  hits: SearchHit[];
}

/**
 * Cross-register search (spec §5.3). The query term is bound from the `q`
 * route query param (via withComponentInputBinding) so the top-bar search box
 * deep-links here; a local box lets the user refine in place.
 */
@Component({
  selector: 'app-search',
  imports: [RouterLink],
  templateUrl: './search.html'
})
export class Search {
  private readonly api = inject(Api);
  private readonly registry = inject(RegistryStore);
  private readonly router = inject(Router);

  /** Bound from the ?q= query param. */
  readonly q = input<string>('');

  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly hits = signal<SearchHit[]>([]);
  protected readonly term = signal('');

  protected readonly grouped = computed<HitGroup[]>(() => {
    const map = new Map<string, HitGroup>();
    for (const hit of this.hits()) {
      const group = map.get(hit.registerSlug) ?? {
        slug: hit.registerSlug,
        name: hit.registerName,
        hits: []
      };
      group.hits.push(hit);
      map.set(hit.registerSlug, group);
    }
    return [...map.values()].sort((a, b) => a.name.localeCompare(b.name));
  });

  constructor() {
    void this.registry.ensureLoaded();
    effect(() => {
      const q = (this.q() ?? '').trim();
      this.term.set(q);
      if (q.length < 2) {
        this.hits.set([]);
        this.error.set(null);
        return;
      }
      this.run(q);
    });
  }

  protected submit(): void {
    const q = this.term().trim();
    void this.router.navigate(['/search'], { queryParams: q ? { q } : {} });
  }

  private run(q: string): void {
    this.loading.set(true);
    this.error.set(null);
    this.api.search(q).subscribe({
      next: (hits) => {
        this.hits.set(hits);
        this.loading.set(false);
      },
      error: () => {
        this.error.set('Search failed. Is the API running?');
        this.loading.set(false);
      }
    });
  }
}
