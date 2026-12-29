import { ChangeDetectionStrategy, Component, ElementRef, effect, input, model, viewChild } from '@angular/core';
import { IconComponent } from './icon';

/** Accessible modal built on the native <dialog>: focus trap, Esc to close, click outside to close. */
@Component({
  selector: 'app-modal',
  imports: [IconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <dialog #d (close)="open.set(false)" (cancel)="open.set(false)" (click)="backdrop($event)" [attr.aria-label]="title()">
      <div class="dialog-panel" [style.width]="width()">
        <header>
          <h3>{{ title() }}</h3>
          <button type="button" class="btn btn-ghost btn-icon btn-sm" (click)="open.set(false)" aria-label="Close"><app-icon name="x" [size]="19" /></button>
        </header>
        <ng-content />
      </div>
    </dialog>`,
  styles: `
    dialog { margin: auto; }
    .dialog-panel { max-width: calc(100vw - 24px); display: flex; flex-direction: column; gap: 16px; }
    header { display: flex; align-items: center; justify-content: space-between; gap: 12px; }`,
})
export class ModalComponent {
  readonly open = model(false);
  readonly title = input('');
  readonly width = input('520px');
  private readonly d = viewChild.required<ElementRef<HTMLDialogElement>>('d');

  constructor() {
    effect(() => {
      const el = this.d().nativeElement;
      if (this.open() && !el.open) el.showModal();
      else if (!this.open() && el.open) el.close();
    });
  }
  protected backdrop(e: MouseEvent) { if (e.target === this.d().nativeElement) this.open.set(false); }
}
