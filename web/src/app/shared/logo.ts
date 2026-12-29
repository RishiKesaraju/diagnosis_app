import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/** A suture across an incision: four cross-stitches over a single line. */
@Component({
  selector: 'app-logo',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { style: 'display:inline-flex;line-height:0' },
  template: `<svg [attr.width]="size()" [attr.height]="size()" viewBox="0 0 32 32" aria-hidden="true">
    <rect width="32" height="32" rx="7" style="fill: var(--ink)"/>
    <g style="stroke: var(--primary-contrast)" stroke-width="1.9" stroke-linecap="round" fill="none">
      <path d="M6.5 16h19"/><path d="M9.5 11.2l2.2 9.6M14.7 11.2l2.2 9.6M19.9 11.2l2.2 9.6"/>
    </g></svg>`,
})
export class LogoComponent { readonly size = input(32); }
