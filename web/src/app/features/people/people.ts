import { Component, computed, inject, signal } from '@angular/core';
import { Api } from '../../core/api.service';
import { IdentityService } from '../../core/identity.service';
import { RegistryStore } from '../../core/registry.store';
import { CreatePersonRequest, Person, UpdatePersonRequest } from '../../core/models';

interface PersonForm {
  displayName: string;
  email: string;
  title: string;
  suggestedArea: string;
  managerId: string;
  isActive: boolean;
}

const EMPTY_FORM: PersonForm = {
  displayName: '',
  email: '',
  title: '',
  suggestedArea: '',
  managerId: '',
  isActive: true
};

/**
 * People directory (spec §5.1) — the roster the importer built from the Ownership RACI tab.
 * Backs owner pickers across the app. People are Admin-managed here: create, inline-edit,
 * reassign a manager, toggle active, and soft-delete. Mutations refresh the shared
 * {@link RegistryStore} so owner/manager pickers elsewhere stay in sync.
 */
@Component({
  selector: 'app-people',
  imports: [],
  templateUrl: './people.html',
  styleUrl: './people.scss'
})
export class People {
  private readonly api = inject(Api);
  private readonly registry = inject(RegistryStore);
  private readonly identity = inject(IdentityService);

  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly people = signal<Person[]>([]);

  protected readonly isAdmin = this.identity.isAdmin;

  // Create form.
  protected readonly creating = signal(false);
  protected readonly createForm = signal<PersonForm>({ ...EMPTY_FORM });
  protected readonly saving = signal(false);

  // Inline edit.
  protected readonly editingId = signal<string | null>(null);
  protected readonly editForm = signal<PersonForm>({ ...EMPTY_FORM });

  protected readonly busyId = signal<string | null>(null);
  protected readonly savedNote = signal(false);
  private savedTimer: ReturnType<typeof setTimeout> | null = null;

  protected readonly activeCount = computed(
    () => this.people().filter((p) => p.isActive).length
  );

  /** Manager candidates for the picker: everyone except the person being edited. */
  protected readonly managerOptions = computed(() => {
    const excludeId = this.editingId();
    return this.people().filter((p) => p.id !== excludeId);
  });

  constructor() {
    void this.registry.ensureLoaded();
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.error.set(null);
    this.api.people(true).subscribe({
      next: (people) => {
        this.people.set(people);
        this.loading.set(false);
      },
      error: (e) => {
        this.error.set(this.describe(e, 'load the people roster'));
        this.loading.set(false);
      }
    });
  }

  protected manager(id?: string | null): string {
    return id ? this.registry.personName(id) : '';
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

  protected patchCreate<K extends keyof PersonForm>(key: K, value: PersonForm[K]): void {
    this.createForm.set({ ...this.createForm(), [key]: value });
  }

  protected submitCreate(event: Event): void {
    event.preventDefault();
    const form = this.createForm();
    if (!form.displayName.trim() || this.saving()) return;
    this.saving.set(true);
    this.error.set(null);
    this.api.createPerson(this.toCreate(form)).subscribe({
      next: () => {
        this.saving.set(false);
        this.creating.set(false);
        this.flash();
        this.refresh();
      },
      error: (e) => {
        this.error.set(this.describe(e, 'add the person'));
        this.saving.set(false);
      }
    });
  }

  // ---- Edit ----
  protected startEdit(person: Person): void {
    this.editingId.set(person.id);
    this.creating.set(false);
    this.editForm.set({
      displayName: person.displayName,
      email: person.email ?? '',
      title: person.title ?? '',
      suggestedArea: person.suggestedArea ?? '',
      managerId: person.managerId ?? '',
      isActive: person.isActive
    });
  }

  protected cancelEdit(): void {
    this.editingId.set(null);
  }

  protected patchEdit<K extends keyof PersonForm>(key: K, value: PersonForm[K]): void {
    this.editForm.set({ ...this.editForm(), [key]: value });
  }

  protected submitEdit(event: Event, person: Person): void {
    event.preventDefault();
    const form = this.editForm();
    if (!form.displayName.trim() || this.saving()) return;
    this.saving.set(true);
    this.error.set(null);
    const body: UpdatePersonRequest = { ...this.toCreate(form), isActive: form.isActive };
    this.api.updatePerson(person.id, body).subscribe({
      next: () => {
        this.saving.set(false);
        this.editingId.set(null);
        this.flash();
        this.refresh();
      },
      error: (e) => {
        this.error.set(this.describe(e, 'update the person'));
        this.saving.set(false);
      }
    });
  }

  // ---- Delete ----
  protected remove(person: Person): void {
    if (this.busyId()) return;
    const confirmed = window.confirm(
      `Remove "${person.displayName}" from the roster? Records they own keep their reference, but they'll no longer appear in owner pickers.`
    );
    if (!confirmed) return;
    this.busyId.set(person.id);
    this.error.set(null);
    this.api.deletePerson(person.id).subscribe({
      next: () => {
        this.busyId.set(null);
        this.flash();
        this.refresh();
      },
      error: (e) => {
        this.error.set(this.describe(e, 'remove the person'));
        this.busyId.set(null);
      }
    });
  }

  private refresh(): void {
    this.load();
    void this.registry.reload();
  }

  private toCreate(form: PersonForm): CreatePersonRequest {
    return {
      displayName: form.displayName.trim(),
      email: form.email.trim() || null,
      title: form.title.trim() || null,
      suggestedArea: form.suggestedArea.trim() || null,
      managerId: form.managerId || null
    };
  }

  private describe(err: unknown, action: string): string {
    const status = (err as { status?: number })?.status;
    if (status === 403) return `You don't have permission to ${action}. Managing people requires an Admin role.`;
    if (status === 404) return 'That person no longer exists.';
    if (status === 400) return `Could not ${action}: please check the fields and try again.`;
    return `Could not ${action}. Please try again.`;
  }

  private flash(): void {
    this.savedNote.set(true);
    if (this.savedTimer) clearTimeout(this.savedTimer);
    this.savedTimer = setTimeout(() => this.savedNote.set(false), 1800);
  }
}
