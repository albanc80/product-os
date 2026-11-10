import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { Api } from '../../core/api.service';
import { RegistryStore } from '../../core/registry.store';
import { SettingsService } from '../../core/settings.service';
import { AssistantAnswer, AssistantStatus, LintFinding, LintSeverity } from '../../core/models';

type Tab = 'ask' | 'lint';

interface RegisterOption {
  slug: string;
  name: string;
}

/**
 * Insights (spec §5) — the grounded, human-in-the-loop AI surface. Two read-only
 * capabilities that degrade gracefully:
 *   • Ask the Product OS  — grounded Q&A over the corpus (needs a configured model).
 *   • Consistency check   — offline rule-based linter (works with zero AI wired).
 * Nothing here writes to the DB; every suggestion is advisory per the governance model.
 */
@Component({
  selector: 'app-assistant',
  imports: [FormsModule, RouterLink, TableModule, TagModule],
  templateUrl: './assistant.html'
})
export class Assistant {
  private readonly api = inject(Api);
  private readonly registry = inject(RegistryStore);
  private readonly settings = inject(SettingsService);

  protected readonly tab = signal<Tab>('ask');

  // Whether AI answers are enabled in Settings (offline consistency check always runs).
  protected readonly aiEnabled = this.settings.aiEnabled;

  // --- Assistant status (drives graceful-degradation banner) ---
  protected readonly status = signal<AssistantStatus | null>(null);

  // --- Ask tab ---
  protected readonly question = signal('');
  protected readonly asking = signal(false);
  protected readonly askError = signal<string | null>(null);
  protected readonly answer = signal<AssistantAnswer | null>(null);

  // --- Consistency tab ---
  protected readonly lintLoading = signal(false);
  protected readonly lintError = signal<string | null>(null);
  protected readonly findings = signal<LintFinding[]>([]);
  private lintLoaded = false;

  protected readonly severityFilter = signal<'' | LintSeverity>('');
  protected readonly registerFilter = signal('');

  protected readonly errors = computed(
    () => this.findings().filter((f) => f.severity === 'Error').length
  );
  protected readonly warnings = computed(
    () => this.findings().filter((f) => f.severity === 'Warning').length
  );

  protected readonly registers = computed<RegisterOption[]>(() => {
    const map = new Map<string, string>();
    for (const f of this.findings()) map.set(f.registerSlug, f.registerName);
    return [...map.entries()]
      .map(([slug, name]) => ({ slug, name }))
      .sort((a, b) => a.name.localeCompare(b.name));
  });

  protected readonly filtered = computed(() => {
    const sev = this.severityFilter();
    const reg = this.registerFilter();
    return this.findings().filter(
      (f) => (!sev || f.severity === sev) && (!reg || f.registerSlug === reg)
    );
  });

  constructor() {
    void this.registry.ensureLoaded();
    this.api.assistantStatus().subscribe({
      next: (s) => this.status.set(s),
      // A missing status endpoint shouldn't break the page; treat as "not configured".
      error: () =>
        this.status.set({
          configured: false,
          provider: 'unknown',
          model: null,
          message: 'Assistant status is unavailable.'
        })
    });
  }

  protected selectTab(tab: Tab): void {
    this.tab.set(tab);
    if (tab === 'lint' && !this.lintLoaded) this.loadLint();
  }

  protected ask(): void {
    const q = this.question().trim();
    if (!q || this.asking()) return;
    this.askError.set(null);

    // Respect the Settings toggle: when AI answers are off, don't call the model — explain and
    // point to Settings. The offline consistency check remains available on the other tab.
    if (!this.aiEnabled()) {
      this.answer.set({
        answer:
          'AI answers are turned off in Settings. Enable “AI answers in Insights” to ask the ' +
          'Product OS, or use the Consistency check, which runs offline.',
        citations: [],
        grounded: false
      });
      return;
    }

    this.asking.set(true);
    this.answer.set(null);
    this.api
      .assistantAsk(q, {
        temperature: this.settings.temperature(),
        maxOutputTokens: this.settings.maxOutputTokens()
      })
      .subscribe({
        next: (a) => {
          this.answer.set(a);
          this.asking.set(false);
        },
        error: () => {
          this.askError.set('The assistant could not answer. Is the API running?');
          this.asking.set(false);
        }
      });
  }

  protected loadLint(): void {
    this.lintLoading.set(true);
    this.lintError.set(null);
    this.api.assistantLint().subscribe({
      next: (f) => {
        this.findings.set(f);
        this.lintLoaded = true;
        this.lintLoading.set(false);
      },
      error: () => {
        this.lintError.set('Could not run the consistency check. Is the API running?');
        this.lintLoading.set(false);
      }
    });
  }

  protected severityTag(severity: LintSeverity): 'danger' | 'warn' | 'info' {
    if (severity === 'Error') return 'danger';
    if (severity === 'Warning') return 'warn';
    return 'info';
  }

  protected setSeverity(value: string): void {
    this.severityFilter.set(value as '' | LintSeverity);
  }

  protected setRegister(value: string): void {
    this.registerFilter.set(value);
  }

  protected clear(): void {
    this.severityFilter.set('');
    this.registerFilter.set('');
  }
}
