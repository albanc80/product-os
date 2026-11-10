import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { Api } from './api.service';
import { Workspace } from './models';

const STORAGE_KEY = 'productos.workspace';

/**
 * Tracks the workspace a product manager is currently working in and the list of active workspaces
 * that back the top-bar switcher. The active id is persisted to this browser and read by
 * {@link workspaceInterceptor} on every `/api` call (as the `X-Workspace-Id` header), so all scoped
 * register data is isolated per workspace on the server.
 *
 * `activeWorkspaceId === null` means "All workspaces" — the header is omitted and the server returns
 * data across every workspace (a deliberate portfolio-wide view, not a bug).
 */
@Injectable({ providedIn: 'root' })
export class WorkspaceStore {
  private readonly api = inject(Api);

  private readonly _workspaces = signal<Workspace[]>([]);
  private readonly _activeId = signal<string | null>(this.loadActiveId());
  private readonly _loaded = signal(false);
  private loading?: Promise<void>;

  readonly workspaces = this._workspaces.asReadonly();
  readonly activeWorkspaceId = this._activeId.asReadonly();
  readonly loaded = this._loaded.asReadonly();

  /** The active workspace object, or null for the "All workspaces" portfolio view. */
  readonly active = computed<Workspace | null>(() => {
    const id = this._activeId();
    if (!id) return null;
    return this._workspaces().find((w) => w.id === id) ?? null;
  });

  /** True once more than one workspace exists — the point at which switching becomes meaningful. */
  readonly hasMultiple = computed(() => this._workspaces().length > 1);

  async ensureLoaded(): Promise<void> {
    if (this._loaded()) return;
    this.loading ??= this.loadInternal();
    return this.loading;
  }

  /** Refresh the switcher list after a create/delete/restore elsewhere. */
  async reload(): Promise<void> {
    this._loaded.set(false);
    this.loading = undefined;
    await this.ensureLoaded();
  }

  /**
   * Change the active workspace and persist it. Pass `null` for the "All workspaces" view.
   * Callers that display already-loaded scoped data should reload that view afterwards, since only
   * new requests pick up the changed header.
   */
  setActive(id: string | null): void {
    if (this._activeId() === id) return;
    this._activeId.set(id);
    try {
      if (id) localStorage.setItem(STORAGE_KEY, id);
      else localStorage.removeItem(STORAGE_KEY);
    } catch {
      /* storage unavailable — non-fatal */
    }
  }

  private async loadInternal(): Promise<void> {
    const list = await firstValueFrom(this.api.workspaces());
    this._workspaces.set(list);
    // Drop a stale persisted id (e.g. a workspace deleted in another session) so the header never
    // points at something the user can no longer see.
    const active = this._activeId();
    if (active && !list.some((w) => w.id === active)) this.setActive(null);
    this._loaded.set(true);
  }

  private loadActiveId(): string | null {
    try {
      return localStorage.getItem(STORAGE_KEY);
    } catch {
      return null;
    }
  }
}
