import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet, Router } from '@angular/router';
import { RegistryStore } from './core/registry.store';
import { AppRole, IdentityService } from './core/identity.service';
import { ThemeService } from './core/theme.service';
import { WorkspaceStore } from './core/workspace.store';

const ROLES: AppRole[] = ['Admin', 'Editor', 'Contributor', 'Viewer'];

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  templateUrl: './app.html',
  styleUrl: './app.scss'
})
export class App {
  private readonly registry = inject(RegistryStore);
  private readonly identity = inject(IdentityService);
  private readonly theme = inject(ThemeService);
  private readonly router = inject(Router);
  private readonly workspaceStore = inject(WorkspaceStore);

  protected readonly roles = ROLES;
  protected readonly role = this.identity.role;
  protected readonly layers = this.registry.groupedByLayer;
  protected readonly loaded = this.registry.loaded;
  protected readonly registryFailed = this.registry.failed;

  protected readonly workspaces = this.workspaceStore.workspaces;
  protected readonly activeWorkspaceId = this.workspaceStore.activeWorkspaceId;
  protected readonly activeWorkspace = this.workspaceStore.active;

  protected readonly isDark = this.theme.isDark;
  protected readonly searchTerm = signal('');
  protected readonly navOpen = signal(false);

  protected readonly primaryNav = computed(() => [
    { label: 'Dashboard', path: '/dashboard', icon: 'pi-th-large' },
    { label: 'Gaps & Ownership', path: '/gaps', icon: 'pi-flag' },
    { label: 'Insights', path: '/assistant', icon: 'pi-sparkles' },
    { label: 'OKRs', path: '/okrs', icon: 'pi-bullseye' },
    { label: 'People', path: '/people', icon: 'pi-users' },
    { label: 'Workspaces', path: '/workspaces', icon: 'pi-folder' },
    { label: 'Search', path: '/search', icon: 'pi-search' },
    { label: 'Import', path: '/import', icon: 'pi-upload' }
  ]);

  constructor() {
    void this.registry.ensureLoaded().catch(() => undefined);
    void this.workspaceStore.ensureLoaded();
  }

  protected onRoleChange(value: string): void {
    this.identity.setRole(value as AppRole);
  }

  /**
   * Switch the active workspace. A full reload is the simplest correct way to re-scope every
   * already-rendered view — scoped data is fetched per-component on init and only new requests carry
   * the changed `X-Workspace-Id` header. Switching workspaces is infrequent, so the cost is fine.
   */
  protected onWorkspaceChange(value: string): void {
    this.workspaceStore.setActive(value || null);
    window.location.reload();
  }

  protected toggleTheme(): void {
    this.theme.toggle();
  }

  protected toggleNav(): void {
    this.navOpen.update((v) => !v);
  }

  protected closeNav(): void {
    this.navOpen.set(false);
  }

  protected submitSearch(event: Event): void {
    event.preventDefault();
    const q = this.searchTerm().trim();
    if (q) {
      void this.router.navigate(['/search'], { queryParams: { q } });
    }
  }
}
