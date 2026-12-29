import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

/** Tiny trend line for a list row: size measurements, oldest to newest. The last point is highlighted. */
@Component({
  selector: 'app-sparkline',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { style: 'display:block;line-height:0' },
  template: `
    <svg viewBox="0 0 96 30" width="96" height="30" aria-hidden="true">
      @if (points().length > 1) {
        <polyline [attr.points]="line()" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linejoin="round" stroke-linecap="round" />
        <circle [attr.cx]="last().x" [attr.cy]="last().y" r="2.8" style="fill: var(--accent)" />
      } @else {
        <line x1="2" x2="94" y1="15" y2="15" stroke="currentColor" stroke-width="1" stroke-dasharray="3 5" opacity=".35" />
      }
    </svg>`,
})
export class SparklineComponent {
  readonly values = input<number[] | undefined>([]);
  protected readonly points = computed(() => {
    const v = this.values() ?? [];
    if (v.length < 2) return [];
    const max = Math.max(...v), min = Math.min(...v), span = max - min || 1;
    return v.map((n, i) => ({ x: 3 + (i / (v.length - 1)) * 90, y: max === min ? 15 : 4 + (1 - (n - min) / span) * 22 }));
  });
  protected readonly line = computed(() => this.points().map(p => `${p.x.toFixed(1)},${p.y.toFixed(1)}`).join(' '));
  protected readonly last = computed(() => this.points().at(-1) ?? { x: 0, y: 0 });
}
