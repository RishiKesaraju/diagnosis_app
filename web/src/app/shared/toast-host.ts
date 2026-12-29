import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { ToastService } from '../core/toast.service';
import { IconComponent } from './icon';

@Component({
  selector: 'app-toast-host',
  imports: [IconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="host" aria-live="polite" aria-atomic="false">
      @for (t of toasts.toasts(); track t.id) {
        <div class="toast" [class]="'toast ' + t.kind" role="status">
          <app-icon [name]="t.kind === 'ok' ? 'check-circle' : t.kind === 'error' ? 'alert' : 'info'" [size]="18" />
          <span>{{ t.text }}</span>
          <button type="button" class="x" (click)="toasts.dismiss(t.id)" aria-label="Dismiss"><app-icon name="x" [size]="15" /></button>
        </div>
      }
    </div>`,
  styles: `
    .host { position: fixed; z-index: 1000; left: 50%; transform: translateX(-50%); bottom: calc(var(--tab-h) + 18px + env(safe-area-inset-bottom));
      display: flex; flex-direction: column; gap: 8px; width: min(480px, calc(100vw - 24px)); pointer-events: none; }
    @media (min-width: 641px) { .host { bottom: 24px; } }
    .toast { pointer-events: auto; display: flex; align-items: center; gap: 10px; padding: 12px 12px 12px 14px; border-radius: 8px;
      background: #1C1A16; color: #F5F2EB; box-shadow: var(--shadow-lg); font-size: 14px; animation: pop .22s both; border: 1px solid rgba(255,255,255,.08); }
    .toast span { flex: 1; }
    .toast.ok app-icon { color: #7FDC87; } .toast.error app-icon { color: #FF9D9D; } .toast.info app-icon { color: #8FD3FF; }
    .x { background: none; border: 0; color: inherit; opacity: .6; cursor: pointer; padding: 4px; border-radius: 8px; display: grid; }
    .x:hover { opacity: 1; background: rgba(255,255,255,.1); }`,
})
export class ToastHostComponent { protected readonly toasts = inject(ToastService); }
