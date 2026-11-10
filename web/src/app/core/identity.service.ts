import { Injectable, computed, signal } from '@angular/core';

/** Roles recognised by the API's dev-auth scheme (spec §2). */
export type AppRole = 'Admin' | 'Editor' | 'Contributor' | 'Viewer';

export interface DevIdentity {
  user: string;
  role: AppRole;
}

const STORAGE_KEY = 'productos.identity';
const DEFAULT_IDENTITY: DevIdentity = { user: 'dev@productos.local', role: 'Admin' };

/**
 * Holds the current (dev) identity used to populate the X-Dev-User / X-Dev-Roles headers.
 * This is a local-only profile.
 * the role switcher lets us exercise RBAC locally without a tenant.
 */
@Injectable({ providedIn: 'root' })
export class IdentityService {
  private readonly _identity = signal<DevIdentity>(this.load());

  readonly identity = this._identity.asReadonly();
  readonly role = computed(() => this._identity().role);

  readonly canWrite = computed(() => this._identity().role !== 'Viewer');
  readonly canDelete = computed(() =>
    this._identity().role === 'Admin' || this._identity().role === 'Editor'
  );
  readonly isAdmin = computed(() => this._identity().role === 'Admin');

  setRole(role: AppRole): void {
    this.update({ ...this._identity(), role });
  }

  setUser(user: string): void {
    this.update({ ...this._identity(), user: user.trim() || DEFAULT_IDENTITY.user });
  }

  private update(next: DevIdentity): void {
    this._identity.set(next);
    try {
      localStorage.setItem(STORAGE_KEY, JSON.stringify(next));
    } catch {
      /* storage unavailable — non-fatal */
    }
  }

  private load(): DevIdentity {
    try {
      const raw = localStorage.getItem(STORAGE_KEY);
      if (raw) {
        const parsed = JSON.parse(raw) as Partial<DevIdentity>;
        if (parsed.user && parsed.role) {
          return { user: parsed.user, role: parsed.role };
        }
      }
    } catch {
      /* ignore malformed storage */
    }
    return { ...DEFAULT_IDENTITY };
  }
}
