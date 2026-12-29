import { Injectable, signal } from '@angular/core';

export interface ConfirmOptions {
  title: string; message: string; confirmText?: string; cancelText?: string;
  danger?: boolean;
  /** The user must type this text exactly before the confirm button enables. */
  requireText?: string;
}
export interface ConfirmRequest extends ConfirmOptions { resolve: (ok: boolean) => void; }

@Injectable({ providedIn: 'root' })
export class ConfirmService {
  readonly current = signal<ConfirmRequest | null>(null);

  ask(opts: ConfirmOptions): Promise<boolean> {
    return new Promise(resolve => this.current.set({ ...opts, resolve }));
  }
  settle(ok: boolean) {
    const c = this.current();
    this.current.set(null);
    c?.resolve(ok);
  }
}
