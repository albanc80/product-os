import { Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { Api } from '../../core/api.service';
import { IdentityService } from '../../core/identity.service';
import { WorkspaceStore } from '../../core/workspace.store';
import { CreateWorkspaceRequest, UpdateWorkspaceRequest, Workspace } from '../../core/models';

interface WorkspaceForm {
  name: string;
  key: string;
  description: string;
  color: string;
}

const EMPTY_FORM: WorkspaceForm = { name: '', key: '', description: '', color: '#2563EB' };

/**
 * Workspace management surface (§ multi-workspace). Lets a product manager create, edit, switch,
 * soft-delete, restore and (Admin) purge the top-level product containers.
 *
 * Register data is scoped to the active workspace on the server; switching here re-scopes the whole
 * app. Soft-deleted workspaces stay restorable for 30 days (retention window) before auto-purge.
 * Mutations refresh both this screen's lists and the shared {@link WorkspaceStore} that backs the
 * top-bar switcher.
 */
@Component({
  selector: 'app-workspaces',
  imports: [DatePipe],
  templateUrl: './workspaces.html',
  styleUrl: './workspaces.scss'
})
export class Workspaces {
  private readonly api = inject(Api);
  private readonly store = inject(WorkspaceStore);
  private readonly identity = inject(IdentityService);

  protected readonly active = signal<Workspace[]>([]);
  protected readonly deleted = signal<Workspace[]>([]);
  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly busyId = signal<string | null>(null);

  protected readonly activeId = this.store.activeWorkspaceId;
  protected readonly canWrite = this.identity.canWrite;
  protected readonly isAdmin = this.identity.isAdmin;

  // Create form.
  protected readonly creating = signal(false);
  protected readonly createForm = signal<WorkspaceForm>({ ...EMPTY_FORM });
  protected readonly saving = signal(false);

  // Inline edit.
  protected readonly editingId = signal<string | null>(null);
  protected readonly editForm = signal<WorkspaceForm>({ ...EMPTY_FORM });

  protected readonly savedNote = signal(false);
  private savedTimer: ReturnType<typeof setTimeout> | null = null;

  protected readonly hasDeleted = computed(() => this.deleted().length > 0);

  constructor() {
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.error.set(null);
    this.api.workspaces(true).subscribe({
      next: (all) => {
        this.active.set(all.filter((w) => !w.isDeleted));
        this.deleted.set(all.filter((w) => w.isDeleted));
        this.loading.set(false);
      },
      error: (e) => {
        this.error.set(this.describe(e, 'load the workspaces'));
        this.loading.set(false);
      }
    });
  }

  protected isActive(ws: Workspace): boolean {
    return this.activeId() === ws.id;
  }

  protected switchTo(ws: Workspace): void {
    if (this.isActive(ws)) return;
    this.store.setActive(ws.id);
    window.location.reload();
  }

  protected viewAll(): void {
    if (!this.activeId()) return;
    this.store.setActive(null);
    window.location.reload();
  }

  // ---- Create ----
  protected openCreate(): void {
    this.createForm.set({ ...EMPTY_FORM });
    this.creating.set(true);
    this.editingId.set(null);
  }

  protected cancelCreate(): void {
    this.creating.set(false);
  }

  protected patchCreate<K extends keyof WorkspaceForm>(key: K, value: string): void {
    this.createForm.set({ ...this.createForm(), [key]: value });
  }

  protected submitCreate(event: Event): void {
    event.preventDefault();
    const form = this.createForm();
    if (!form.name.trim() || this.saving()) return;
    this.saving.set(true);
    this.error.set(null);
    this.api.createWorkspace(this.toCreate(form)).subscribe({
      next: () => {
        this.saving.set(false);
        this.creating.set(false);
        this.flash();
        this.refresh();
      },
      error: (e) => {
        this.error.set(this.describe(e, 'create the workspace'));
        this.saving.set(false);
      }
    });
  }

  // ---- Edit ----
  protected startEdit(ws: Workspace): void {
    this.editingId.set(ws.id);
    this.creating.set(false);
    this.editForm.set({
      name: ws.name,
      key: ws.key ?? '',
      description: ws.description ?? '',
      color: ws.color ?? EMPTY_FORM.color
    });
  }

  protected cancelEdit(): void {
    this.editingId.set(null);
  }

  protected patchEdit<K extends keyof WorkspaceForm>(key: K, value: string): void {
    this.editForm.set({ ...this.editForm(), [key]: value });
  }

  protected submitEdit(event: Event, ws: Workspace): void {
    event.preventDefault();
    const form = this.editForm();
    if (!form.name.trim() || this.saving()) return;
    this.saving.set(true);
    this.error.set(null);
    const body: UpdateWorkspaceRequest = { ...this.toCreate(form), status: ws.status };
    this.api.updateWorkspace(ws.id, body).subscribe({
      next: () => {
        this.saving.set(false);
        this.editingId.set(null);
        this.flash();
        this.refresh();
      },
      error: (e) => {
        this.error.set(this.describe(e, 'update the workspace'));
        this.saving.set(false);
      }
    });
  }

  // ---- Lifecycle ----
  protected remove(ws: Workspace): void {
    if (this.busyId()) return;
    const confirmed = window.confirm(
      `Delete "${ws.name}"? Its data is kept and can be restored for 30 days, then permanently removed.`
    );
    if (!confirmed) return;
    this.mutate(ws.id, this.api.deleteWorkspace(ws.id), 'delete the workspace', () => {
      // If the deleted workspace was active, drop back to the portfolio-wide view.
      if (this.activeId() === ws.id) this.store.setActive(null);
    });
  }

  protected restore(ws: Workspace): void {
    if (this.busyId()) return;
    this.mutate(ws.id, this.api.restoreWorkspace(ws.id), 'restore the workspace');
  }

  protected purge(ws: Workspace): void {
    if (this.busyId()) return;
    const confirmed = window.confirm(
      `Permanently delete "${ws.name}" and ALL of its data now? This cannot be undone.`
    );
    if (!confirmed) return;
    this.mutate(ws.id, this.api.purgeWorkspace(ws.id), 'purge the workspace', () => {
      if (this.activeId() === ws.id) this.store.setActive(null);
    });
  }

  private mutate(
    id: string,
    call: ReturnType<Api['deleteWorkspace']>,
    action: string,
    onSuccess?: () => void
  ): void {
    this.busyId.set(id);
    this.error.set(null);
    call.subscribe({
      next: () => {
        this.busyId.set(null);
        onSuccess?.();
        this.flash();
        this.refresh();
      },
      error: (e) => {
        this.error.set(this.describe(e, action));
        this.busyId.set(null);
      }
    });
  }

  private refresh(): void {
    this.load();
    void this.store.reload();
  }

  private toCreate(form: WorkspaceForm): CreateWorkspaceRequest {
    return {
      name: form.name.trim(),
      key: form.key.trim() || null,
      description: form.description.trim() || null,
      color: form.color.trim() || null
    };
  }

  private describe(err: unknown, action: string): string {
    const status = (err as { status?: number })?.status;
    if (status === 403) return `You don't have permission to ${action}.`;
    if (status === 410)
      return 'The 30-day restore window has passed; this workspace can no longer be restored.';
    if (status === 404) return 'That workspace no longer exists.';
    return `Could not ${action}. Please try again.`;
  }

  private flash(): void {
    this.savedNote.set(true);
    if (this.savedTimer) clearTimeout(this.savedTimer);
    this.savedTimer = setTimeout(() => this.savedNote.set(false), 1800);
  }
}
