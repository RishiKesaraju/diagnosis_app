import { Injectable, effect, signal } from '@angular/core';

export type ThemeMode = 'system' | 'light' | 'dark';

@Injectable({ providedIn: 'root' })
export class ThemeService {
  readonly mode = signal<ThemeMode>(this.stored());
  /** What is actually showing right now. */
  readonly effective = signal<'light' | 'dark'>('light');
  private readonly mq = typeof matchMedia === 'function' ? matchMedia('(prefers-color-scheme: dark)') : null;

  constructor() {
    this.mq?.addEventListener('change', () => this.apply());
    effect(() => { this.mode(); this.apply(); });
  }

  private stored(): ThemeMode {
    try { const v = localStorage.getItem('wai.theme'); return v === 'light' || v === 'dark' ? v : 'system'; } catch { return 'system'; }
  }

  private apply() {
    const m = this.mode();
    const root = document.documentElement;
    if (m === 'system') root.removeAttribute('data-theme'); else root.setAttribute('data-theme', m);
    this.effective.set(m === 'system' ? (this.mq?.matches ? 'dark' : 'light') : m);
  }

  set(mode: ThemeMode) {
    this.mode.set(mode);
    try { mode === 'system' ? localStorage.removeItem('wai.theme') : localStorage.setItem('wai.theme', mode); } catch { /* ignore */ }
  }

  toggle() { this.set(this.effective() === 'dark' ? 'light' : 'dark'); }
}
