import { Injectable, computed, signal } from '@angular/core';

/** Response length preset, mapped to an output-token budget sent to the model. */
export type ResponseLength = 'concise' | 'balanced' | 'detailed';

/** User-tunable settings for the Insights AI assistant (persisted to this browser). */
export interface InsightsSettings {
  /** When false, the Insights "Ask" tab answers locally instead of calling the model. */
  aiEnabled: boolean;
  /** Sampling temperature 0–1 (lower = precise, higher = creative). */
  temperature: number;
  responseLength: ResponseLength;
}

const STORAGE_KEY = 'productos.settings';

const DEFAULTS: InsightsSettings = {
  aiEnabled: true,
  temperature: 0.2,
  responseLength: 'balanced'
};

/** Output-token budget per preset — matches the server-side clamp range (128–4000). */
const TOKENS: Record<ResponseLength, number> = {
  concise: 400,
  balanced: 800,
  detailed: 1500
};

/**
 * Holds the Insights assistant settings the user controls from the Settings surface. These flow
 * through to `POST /api/assistant/ask` as optional overrides; the server clamps and, when unset,
 * uses its own defaults. Model endpoint/deployment/key are deliberately NOT here — they are server
 * secrets and must never be editable from the browser.
 */
@Injectable({ providedIn: 'root' })
export class SettingsService {
  private readonly _settings = signal<InsightsSettings>(this.load());

  readonly settings = this._settings.asReadonly();
  readonly aiEnabled = computed(() => this._settings().aiEnabled);
  readonly temperature = computed(() => this._settings().temperature);
  readonly responseLength = computed(() => this._settings().responseLength);
  /** Token budget derived from the chosen length preset. */
  readonly maxOutputTokens = computed(() => TOKENS[this._settings().responseLength]);

  setAiEnabled(on: boolean): void {
    this.patch({ aiEnabled: on });
  }

  setTemperature(value: number): void {
    const clamped = Math.min(1, Math.max(0, Number.isFinite(value) ? value : DEFAULTS.temperature));
    this.patch({ temperature: Math.round(clamped * 10) / 10 });
  }

  setResponseLength(value: ResponseLength): void {
    this.patch({ responseLength: value });
  }

  reset(): void {
    this._settings.set({ ...DEFAULTS });
    this.persist();
  }

  private patch(partial: Partial<InsightsSettings>): void {
    this._settings.set({ ...this._settings(), ...partial });
    this.persist();
  }

  private persist(): void {
    try {
      localStorage.setItem(STORAGE_KEY, JSON.stringify(this._settings()));
    } catch {
      /* storage unavailable — non-fatal */
    }
  }

  private load(): InsightsSettings {
    try {
      const raw = localStorage.getItem(STORAGE_KEY);
      if (raw) {
        const parsed = JSON.parse(raw) as Partial<InsightsSettings>;
        return {
          aiEnabled: typeof parsed.aiEnabled === 'boolean' ? parsed.aiEnabled : DEFAULTS.aiEnabled,
          temperature:
            typeof parsed.temperature === 'number'
              ? Math.min(1, Math.max(0, parsed.temperature))
              : DEFAULTS.temperature,
          responseLength:
            parsed.responseLength === 'concise' ||
            parsed.responseLength === 'balanced' ||
            parsed.responseLength === 'detailed'
              ? parsed.responseLength
              : DEFAULTS.responseLength
        };
      }
    } catch {
      /* ignore malformed storage */
    }
    return { ...DEFAULTS };
  }
}
