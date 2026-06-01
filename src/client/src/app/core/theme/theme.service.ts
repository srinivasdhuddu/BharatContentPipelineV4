// UX.A.6 — Theme service: light / dark / system; persisted; WCAG-AA contrast.
import { Injectable, computed, effect, signal } from '@angular/core';

export type ThemeMode = 'light' | 'dark' | 'system';
const STORAGE_KEY = 'bharat.theme';

@Injectable({ providedIn: 'root' })
export class ThemeService {
  private readonly _mode = signal<ThemeMode>(this.loadInitial());
  readonly mode = this._mode.asReadonly();

  /** Effective theme after resolving 'system'. */
  readonly resolved = computed<'light' | 'dark'>(() => {
    const m = this._mode();
    if (m === 'system') return this.systemPrefersDark() ? 'dark' : 'light';
    return m;
  });

  constructor() {
    // Apply theme to <html data-theme=…> whenever it changes.
    effect(() => {
      if (typeof document === 'undefined') return;
      document.documentElement.setAttribute('data-theme', this.resolved());
    });
    // Listen to system changes when in 'system' mode.
    if (typeof window !== 'undefined' && window.matchMedia) {
      const mq = window.matchMedia('(prefers-color-scheme: dark)');
      mq.addEventListener('change', () => {
        if (this._mode() === 'system') this._mode.set('system'); // retrigger effect
      });
    }
  }

  set(mode: ThemeMode): void {
    this._mode.set(mode);
    try { localStorage.setItem(STORAGE_KEY, mode); } catch { /* SSR / private mode */ }
  }

  private loadInitial(): ThemeMode {
    try {
      const v = localStorage.getItem(STORAGE_KEY) as ThemeMode | null;
      if (v === 'light' || v === 'dark' || v === 'system') return v;
    } catch { /* ignore */ }
    return 'system';
  }

  private systemPrefersDark(): boolean {
    return typeof window !== 'undefined' && window.matchMedia
      ? window.matchMedia('(prefers-color-scheme: dark)').matches
      : true;
  }
}
