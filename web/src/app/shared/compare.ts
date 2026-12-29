import { ChangeDetectionStrategy, Component, input, signal } from '@angular/core';
import { EntryImageComponent } from './entry-image';
import { IconComponent } from './icon';

/** Drag the handle (or use the arrow keys on the slider) to reveal the first photo over the latest one. */
@Component({
  selector: 'app-compare',
  imports: [EntryImageComponent, IconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="cmp" [style.aspect-ratio]="ratio()">
      <app-entry-image class="layer" [entryId]="afterId()" fit="contain" alt="Latest photo" />
      <div class="layer clip" [style.clip-path]="'inset(0 ' + (100 - pos()) + '% 0 0)'">
        <app-entry-image class="layer" [entryId]="beforeId()" fit="contain" alt="First photo" />
      </div>
      <div class="handle" [style.left.%]="pos()" aria-hidden="true"><span class="knob"><app-icon name="chevron-left" [size]="14" [stroke]="2.6" /><app-icon name="chevron-right" [size]="14" [stroke]="2.6" /></span></div>
      <span class="tag l">{{ beforeLabel() }}</span>
      <span class="tag r">{{ afterLabel() }}</span>
      <input type="range" min="0" max="100" step="1" [value]="pos()" (input)="pos.set(+$any($event.target).value)" aria-label="Compare the first photo with the latest photo" />
    </div>`,
  styles: `
    :host { display: block; }
    .cmp { position: relative; width: 100%; max-height: 460px; overflow: hidden; border-radius: 8px; background: var(--surface-3); user-select: none; touch-action: pan-y; }
    .layer { position: absolute; inset: 0; width: 100%; height: 100%; }
    .clip { overflow: hidden; }
    .handle { position: absolute; top: 0; bottom: 0; width: 3px; margin-left: -1.5px; background: #fff; box-shadow: 0 0 0 1px rgba(0,0,0,.18), 0 2px 10px rgba(0,0,0,.35); pointer-events: none; }
    .knob { position: absolute; top: 50%; left: 50%; transform: translate(-50%, -50%); display: flex; align-items: center; justify-content: center; width: 44px; height: 44px; border-radius: 50%;
      background: #FCFBF8; color: #1C1A16; box-shadow: 0 4px 14px rgba(0,0,0,.35); }
    .tag { position: absolute; top: 12px; padding: 5px 10px; border-radius: 999px; background: rgba(28,26,22,.78); color: #F5F2EB; font: 500 11px var(--font-mono); letter-spacing: .04em; pointer-events: none; }
    .l { left: 12px; } .r { right: 12px; }
    input { position: absolute; inset: 0; width: 100%; height: 100%; margin: 0; opacity: 0; cursor: ew-resize; }
    input:focus-visible + * , .cmp:has(input:focus-visible) { box-shadow: var(--ring); }`,
})
export class CompareComponent {
  readonly beforeId = input.required<string>();
  readonly afterId = input.required<string>();
  readonly beforeLabel = input('First');
  readonly afterLabel = input('Latest');
  readonly ratio = input('4 / 3');
  protected readonly pos = signal(50);
}
