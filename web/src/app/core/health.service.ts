import { Injectable, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { ApiService } from './api.service';
import { Health } from './models';

@Injectable({ providedIn: 'root' })
export class HealthService {
  private readonly api = inject(ApiService);
  readonly health = signal<Health | null>(null);
  private started = false;

  /** Loads once. Failures are silent: the real calls will surface connection problems. */
  async load(force = false) {
    if (this.started && !force) return;
    this.started = true;
    try { this.health.set(await firstValueFrom(this.api.health())); } catch { this.started = false; }
  }
}
