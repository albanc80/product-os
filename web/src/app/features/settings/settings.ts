import { Component, computed, effect, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Api } from '../../core/api.service';
import { AppRole, IdentityService } from '../../core/identity.service';
import { ResponseLength, SettingsService } from '../../core/settings.service';
import { ThemeMode, ThemeService } from '../../core/theme.service';
import { AssistantConfig, AssistantConfigUpdate, AssistantConnectionTest, AssistantModelCatalog, AssistantStatus } from '../../core/models';

const ROLES: AppRole[] = ['Admin', 'Editor', 'Contributor', 'Viewer'];

const LENGTHS: { value: ResponseLength; label: string; hint: string }[] = [
  { value: 'concise', label: 'Concise', hint: 'Short and to the point.' },
  { value: 'balanced', label: 'Balanced', hint: 'A measured answer with the key context.' },
  { value: 'detailed', label: 'Detailed', hint: 'Thorough, with more supporting detail.' }
];

const THEMES: { value: ThemeMode; label: string; icon: string }[] = [
  { value: 'light', label: 'Light', icon: 'pi-sun' },
  { value: 'dark', label: 'Dark', icon: 'pi-moon' },
  { value: 'system', label: 'System', icon: 'pi-desktop' }
];

/**
 * Settings surface (top-bar gear). Backed by shared services so changes are functional, not
 * decorative:
 *   • Insights AI  — enable/disable, answer style (temperature), response length. These flow to the
 *                    grounded ask endpoint as overrides.
 *   • Profile      — display name + acting role (dev identity; production comes from Entra/Okta).
 *   • Appearance   — light / dark / system theme.
 *   • Assistant connection (Admin only) — active provider, model and credentials in the local API settings.
 * The first three persist to this browser; the connection panel persists to the server .env.
 */
@Component({
  selector: 'app-settings',
  imports: [RouterLink],
  templateUrl: './settings.html',
  styleUrl: './settings.scss'
})
export class Settings {
  private readonly api = inject(Api);
  private readonly identity = inject(IdentityService);
  private readonly settings = inject(SettingsService);
  private readonly theme = inject(ThemeService);

  protected readonly roles = ROLES;
  protected readonly lengths = LENGTHS;
  protected readonly themes = THEMES;

  // Assistant wiring status (read-only — endpoint/deployment/key are server secrets).
  protected readonly status = signal<AssistantStatus | null>(null);

  // Insights settings.
  protected readonly aiEnabled = this.settings.aiEnabled;
  protected readonly temperature = this.settings.temperature;
  protected readonly responseLength = this.settings.responseLength;

  protected readonly temperatureLabel = computed(() => {
    const t = this.temperature();
    if (t <= 0.3) return 'Precise';
    if (t <= 0.7) return 'Balanced';
    return 'Creative';
  });

  protected readonly lengthHint = computed(
    () => LENGTHS.find((l) => l.value === this.responseLength())?.hint ?? ''
  );

  // Profile.
  protected readonly identityInfo = this.identity.identity;
  protected readonly role = this.identity.role;
  protected readonly displayName = signal(this.identity.identity().user);

  // Appearance.
  protected readonly themeMode = this.theme.mode;

  // ---- Assistant connection (Admin only) ----
  protected readonly isAdmin = this.identity.isAdmin;
  protected readonly config = signal<AssistantConfig | null>(null);
  protected readonly cfgProvider = signal('none');
  protected readonly provider = computed(() => this.config()?.providers.find(p => p.id === this.cfgProvider()));
  protected readonly cfgSavedKey = computed(() => {
    const current = this.config();
    return current?.apiKeySet && current.provider === this.cfgProvider() &&
      (!this.provider()?.editableEndpoint || (current.endpoint ?? '') === this.cfgEndpoint().trim());
  });
  protected readonly cfgEndpoint = signal('');
  protected readonly cfgDeployment = signal('');
  protected readonly cfgApiKey = signal('');
  protected readonly cfgTemperature = signal(0.2);
  protected readonly cfgMaxTokens = signal(800);
  protected readonly cfgLoading = signal(false);
  protected readonly cfgSaving = signal(false);
  protected readonly cfgTesting = signal(false);
  protected readonly cfgDiscovering = signal(false);
  protected readonly cfgBusy = computed(() =>
    this.cfgLoading() || this.cfgSaving() || this.cfgTesting() || this.cfgDiscovering()
  );
  protected readonly cfgCatalog = signal<AssistantModelCatalog | null>(null);
  protected readonly cfgModelFilter = signal('');
  protected readonly cfgVisibleModels = computed(() => {
    const filter = this.cfgModelFilter().trim().toLowerCase();
    return (this.cfgCatalog()?.models ?? []).filter(model =>
      model.id.toLowerCase().includes(filter) || model.name?.toLowerCase().includes(filter)
    );
  });
  protected readonly cfgTest = signal<AssistantConnectionTest | null>(null);
  protected readonly cfgError = signal<string | null>(null);
  protected readonly cfgSaved = signal(false);
  private cfgSavedTimer: ReturnType<typeof setTimeout> | null = null;
  private configRequested = false;

  // Transient "Saved" acknowledgement.
  protected readonly savedNote = signal(false);
  private savedTimer: ReturnType<typeof setTimeout> | null = null;

  constructor() {
    this.refreshStatus();

    effect(() => {
      if (this.isAdmin() && !this.configRequested) {
        this.configRequested = true;
        this.loadConfig();
      }
    });
  }

  private refreshStatus(): void {
    this.api.assistantStatus().subscribe({
      next: (s) => this.status.set(s),
      error: () =>
        this.status.set({
          configured: false,
          provider: 'unknown',
          model: null,
          message: 'Assistant status is unavailable.'
        })
    });

  }

  protected setAiEnabled(on: boolean): void {
    this.settings.setAiEnabled(on);
    this.flash();
  }

  protected setTemperature(value: string): void {
    this.settings.setTemperature(Number(value));
  }

  protected setResponseLength(value: string): void {
    this.settings.setResponseLength(value as ResponseLength);
    this.flash();
  }

  protected resetInsights(): void {
    this.settings.reset();
    this.flash();
  }

  protected saveName(): void {
    const name = this.displayName().trim();
    if (!name || name === this.identityInfo().user) return;
    this.identity.setUser(name);
    this.displayName.set(this.identityInfo().user);
    this.flash();
  }

  protected setRole(value: string): void {
    this.identity.setRole(value as AppRole);
    this.flash();
  }

  protected setTheme(value: ThemeMode): void {
    this.theme.setMode(value);
    this.flash();
  }

  // ---- Assistant connection ----
  protected loadConfig(): void {
    this.cfgLoading.set(true);
    this.cfgError.set(null);
    this.api.assistantConfig().subscribe({
      next: (c) => {
        this.applyConfig(c);
        this.cfgLoading.set(false);
      },
      error: (e) => {
        this.cfgError.set(this.describeError(e, 'load'));
        this.cfgLoading.set(false);
      }
    });
  }

  protected saveConfig(): void {
    this.persist(this.connectionDraft());
  }

  protected clearApiKey(): void {
    this.persist({ clearApiKey: true });
  }

  protected setCfgProvider(id: string): void {
    const current = this.config();
    this.cfgProvider.set(id);
    this.cfgEndpoint.set((current?.provider === id ? current.endpoint : this.provider()?.defaultEndpoint) ?? '');
    this.cfgDeployment.set(current?.provider === id ? (current.deployment ?? '') : '');
    this.cfgApiKey.set('');
    this.resetCatalog();
    this.clearConnectionFeedback();
  }

  protected resetCatalog(): void {
    this.cfgCatalog.set(null);
    this.cfgModelFilter.set('');
  }

  protected discoverModels(): void {
    if (this.cfgBusy()) return;
    this.clearConnectionFeedback();
    this.resetCatalog();
    this.cfgDiscovering.set(true);
    this.api.assistantModels(this.connectionDraft()).subscribe({
      next: (catalog) => {
        this.cfgCatalog.set(catalog);
        this.cfgDiscovering.set(false);
      },
      error: (e) => {
        this.cfgError.set(this.describeError(e, 'discover'));
        this.cfgDiscovering.set(false);
      }
    });
  }

  protected selectModel(id: string): void {
    if (!id) return;
    this.cfgDeployment.set(id);
    this.clearConnectionFeedback();
  }

  protected clearConnectionFeedback(): void {
    this.cfgTest.set(null);
    this.cfgError.set(null);
    this.cfgSaved.set(false);
  }

  protected testConfig(): void {
    if (this.cfgBusy()) return;
    this.clearConnectionFeedback();
    this.cfgTesting.set(true);
    this.api.testAssistantConnection(this.connectionDraft()).subscribe({
      next: (result) => {
        this.cfgTest.set(result);
        this.cfgTesting.set(false);
      },
      error: (e) => {
        this.cfgError.set(this.describeError(e, 'test'));
        this.cfgTesting.set(false);
      }
    });
  }

  private connectionDraft(): AssistantConfigUpdate {
    return {
      provider: this.cfgProvider(),
      endpoint: this.cfgEndpoint().trim(),
      deployment: this.cfgDeployment().trim(),
      apiKey: this.cfgApiKey().trim() || undefined,
      temperature: this.cfgTemperature(),
      maxOutputTokens: this.cfgMaxTokens()
    };
  }

  private persist(update: AssistantConfigUpdate): void {
    if (this.cfgBusy() || this.config()?.managedExternally) return;
    this.cfgSaving.set(true);
    this.clearConnectionFeedback();
    this.api.saveAssistantConfig(update).subscribe({
      next: (c) => {
        this.applyConfig(c);
        this.cfgSaving.set(false);
        this.flashConfig();
        this.refreshStatus();
      },
      error: (e) => {
        this.cfgError.set(this.describeError(e, 'save'));
        this.cfgSaving.set(false);
      }
    });
  }

  protected setCfgTemperature(value: string): void {
    this.cfgTemperature.set(Number(value));
  }

  protected setCfgMaxTokens(value: string): void {
    const n = Number(value);
    if (!Number.isNaN(n)) this.cfgMaxTokens.set(n);
  }

  private applyConfig(c: AssistantConfig): void {
    this.resetCatalog();
    this.config.set(c);
    this.cfgProvider.set(c.provider);
    this.cfgEndpoint.set(c.endpoint ?? '');
    this.cfgDeployment.set(c.deployment ?? '');
    this.cfgApiKey.set('');
    this.cfgTemperature.set(c.temperature);
    this.cfgMaxTokens.set(c.maxOutputTokens);
  }

  private describeError(err: unknown, action: 'load' | 'save' | 'test' | 'discover'): string {
    const status = (err as { status?: number })?.status;
    if (status === 403) return 'This requires the Admin role.';
    if (action === 'test') return 'Could not run the connection test.';
    if (status === 400 || status === 502) {
      const detail = (err as { error?: { detail?: string; title?: string } })?.error;
      return detail?.detail ?? detail?.title ?? 'The connection settings were rejected.';
    }
    if (action === 'discover') return 'Could not list models. Retry or enter the model ID manually.';
    return action === 'save'
      ? 'Could not save the connection settings.'
      : 'Could not load the connection settings.';
  }

  private flashConfig(): void {
    this.cfgSaved.set(true);
    if (this.cfgSavedTimer) clearTimeout(this.cfgSavedTimer);
    this.cfgSavedTimer = setTimeout(() => this.cfgSaved.set(false), 2600);
  }

  private flash(): void {
    this.savedNote.set(true);
    if (this.savedTimer) clearTimeout(this.savedTimer);
    this.savedTimer = setTimeout(() => this.savedNote.set(false), 1800);
  }
}
