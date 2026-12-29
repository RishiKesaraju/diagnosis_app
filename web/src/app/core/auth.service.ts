import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { ApiService } from './api.service';
import { AuthResponse } from './models';

const K = { token: 'wai.token', email: 'wai.email', name: 'wai.name', consent: 'wai.consent.v1' };

function read(key: string): string | null { try { return localStorage.getItem(key); } catch { return null; } }
function write(key: string, v: string | null) {
  try { v === null ? localStorage.removeItem(key) : localStorage.setItem(key, v); } catch { /* private mode */ }
}

/** Reads the `exp` claim of a JWT (seconds). Returns null if unreadable. */
export function jwtExpiry(token: string): number | null {
  try {
    const part = token.split('.')[1];
    const json = atob(part.replace(/-/g, '+').replace(/_/g, '/').padEnd(Math.ceil(part.length / 4) * 4, '='));
    const exp = JSON.parse(json).exp;
    return typeof exp === 'number' ? exp : null;
  } catch { return null; }
}

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly api = inject(ApiService);
  private readonly router = inject(Router);

  readonly token = signal<string | null>(this.validStored());
  readonly email = signal<string | null>(read(K.email));
  readonly name = signal<string | null>(read(K.name));
  readonly consented = signal<boolean>(read(K.consent) === '1');
  readonly isLoggedIn = computed(() => !!this.token());
  readonly firstName = computed(() => (this.name() ?? '').trim().split(/\s+/)[0] || null);
  readonly initial = computed(() => ((this.name() || this.email() || '?').trim()[0] ?? '?').toUpperCase());

  private validStored(): string | null {
    const t = read(K.token);
    if (!t) return null;
    const exp = jwtExpiry(t);
    return exp !== null && exp * 1000 < Date.now() ? null : t;
  }

  private store(r: AuthResponse) {
    write(K.token, r.token); write(K.email, r.email); write(K.name, r.displayName);
    this.token.set(r.token); this.email.set(r.email); this.name.set(r.displayName);
  }

  async login(email: string, password: string) { this.store(await firstValueFrom(this.api.login(email, password))); }
  async register(email: string, password: string, name: string | null) {
    this.store(await firstValueFrom(this.api.register(email, password, name)));
  }

  acceptConsent() { write(K.consent, '1'); this.consented.set(true); }

  logout() {
    write(K.token, null); write(K.email, null); write(K.name, null);
    this.token.set(null); this.email.set(null); this.name.set(null);
  }

  async deleteAccount() {
    await firstValueFrom(this.api.deleteAccount());
    this.logout();
    await this.router.navigateByUrl('/login');
  }
}
