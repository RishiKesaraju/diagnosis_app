import { ChangeDetectionStrategy, Component, ElementRef, effect, inject, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ConfirmService } from '../core/confirm.service';
import { IconComponent } from './icon';

@Component({
  selector: 'app-confirm-host',
  imports: [FormsModule, IconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <dialog #dlg (cancel)="$event.preventDefault(); svc.settle(false)" (click)="onBackdrop($event)">
      @if (svc.current(); as c) {
        <div class="dialog-panel" role="alertdialog" [attr.aria-labelledby]="'cf-t'" aria-describedby="cf-m">
          <div class="ico" [class.danger]="c.danger"><app-icon [name]="c.danger ? 'alert' : 'info'" [size]="22" /></div>
          <h3 id="cf-t">{{ c.title }}</h3>
          <p id="cf-m" class="muted">{{ c.message }}</p>
          @if (c.requireText) {
            <div class="field">
              <label class="label" for="cf-in">Type <strong>{{ c.requireText }}</strong> to confirm</label>
              <input id="cf-in" class="input" autocomplete="off" [ngModel]="typed()" (ngModelChange)="typed.set($event)" />
            </div>
          }
          <div class="actions">
            <button type="button" class="btn btn-secondary" (click)="svc.settle(false)">{{ c.cancelText ?? 'Cancel' }}</button>
            <button type="button" class="btn" [class.btn-danger]="c.danger" [class.btn-primary]="!c.danger"
                    [disabled]="!!c.requireText && typed() !== c.requireText" (click)="svc.settle(true)">{{ c.confirmText ?? 'Confirm' }}</button>
          </div>
        </div>
      }
    </dialog>`,
  styles: `
    .dialog-panel { display: flex; flex-direction: column; gap: 12px; width: min(440px, calc(100vw - 32px)); }
    .ico { width: 46px; height: 46px; border-radius: 14px; display: grid; place-items: center; background: var(--primary-soft); color: var(--primary-text); }
    .ico.danger { background: var(--danger-soft); color: var(--danger-text); }
    .actions { display: flex; justify-content: flex-end; gap: 10px; margin-top: 8px; flex-wrap: wrap; }
    dialog { margin: auto; }`,
})
export class ConfirmHostComponent {
  protected readonly svc = inject(ConfirmService);
  protected readonly typed = signal('');
  private readonly dlg = viewChild.required<ElementRef<HTMLDialogElement>>('dlg');

  constructor() {
    effect(() => {
      const el = this.dlg().nativeElement;
      if (this.svc.current()) { this.typed.set(''); if (!el.open) el.showModal(); }
      else if (el.open) el.close();
    });
  }
  protected onBackdrop(e: MouseEvent) { if (e.target === this.dlg().nativeElement) this.svc.settle(false); }
}
