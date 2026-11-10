import { Injectable, computed, signal } from '@angular/core';

/** Theme preference. `system` follows the OS `prefers-color-scheme`. */
export type ThemeMode = 'light' | 'dark' | 'system';

const STORAGE_KEY = 'productos.theme';
const LEGACY_KEY = 'productos.dark';

/**
 * Owns the app's theme. Kept in one place so the top-bar toggle and the Settings surface stay in
 * sync, and so the resolved dark/light state can be applied to the document exactly once.
 *
 * `system` resolves against `window.matchMedia`, which is guarded because jsdom (unit tests) and
 * other headless renderers don't implement it — there we fall back to light.
 */
@Injectable({ providedIn: 'root' })
export class ThemeService {
  private readonly _mode = signal<ThemeMode>(this.load());
  private readonly _systemDark = signal(this.prefersDark());

  /** The user's chosen mode (light/dark/system). */
  readonly mode = this._mode.asReadonly();

  /** The resolved appearance after applying `system`. Drives the top-bar sun/moon icon. */
  readonly isDark = computed(() =>
    this._mode() === 'system' ? this._systemDark() : this._mode() === 'dark'
  );

  constructor() {
    const mql = this.mediaQuery();
    // Keep `system` mode live if the OS theme changes while the app is open.
    mql?.addEventListener?.('change', (e) => {
      this._systemDark.set(e.matches);
      if (this._mode() === 'system') this.apply();
    });
    this.apply();
  }

  setMode(mode: ThemeMode): void {
    this._mode.set(mode);
    try {
      localStorage.setItem(STORAGE_KEY, mode);
    } catch {
      /* storage unavailable — non-fatal */
    }
    this.apply();
  }

  /** Top-bar convenience: flip to the explicit opposite of the current appearance. */
  toggle(): void {
    this.setMode(this.isDark() ? 'light' : 'dark');
  }

  private apply(): void {
    try {
      document.documentElement.classList.toggle('app-dark', this.isDark());
    } catch {
      /* no DOM — non-fatal */
    }
  }

  private prefersDark(): boolean {
    return this.mediaQuery()?.matches ?? false;
  }

  private mediaQuery(): MediaQueryList | null {
    if (typeof window === 'undefined' || typeof window.matchMedia !== 'function') return null;
    try {
      return window.matchMedia('(prefers-color-scheme: dark)');
    } catch {
      return null;
    }
  }

  private load(): ThemeMode {
    try {
      const raw = localStorage.getItem(STORAGE_KEY);
      if (raw === 'light' || raw === 'dark' || raw === 'system') return raw;
      // Migrate the old boolean toggle: explicit choices are preserved; never-set falls to system.
      const legacy = localStorage.getItem(LEGACY_KEY);
      if (legacy === '1') return 'dark';
      if (legacy === '0') return 'light';
    } catch {
      /* ignore malformed storage */
    }
    return 'system';
  }
}
