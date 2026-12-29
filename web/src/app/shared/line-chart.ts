import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

export interface ChartPoint { t: number; y: number; }

/** Picks a tidy axis: a "nice" step (1, 2, 2.5, 5 x 10^n) giving at most 6 intervals that cover v. */
export function niceScale(v: number): { top: number; step: number } {
  if (!isFinite(v) || v <= 0) return { top: 1, step: 0.25 };
  const e0 = Math.floor(Math.log10(v)) - 1;
  for (let e = e0; e <= e0 + 3; e++) {
    for (const m of [1, 2, 2.5, 5]) {
      const step = m * 10 ** e;
      const n = Math.ceil(v / step - 1e-9);
      if (n <= 6) return { top: +(n * step).toFixed(10), step };
    }
  }
  return { top: v, step: v / 4 };
}

const fmtDate = (t: number) => new Intl.DateTimeFormat('en', { month: 'short', day: 'numeric' }).format(new Date(t));

@Component({
  selector: 'app-line-chart',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <svg [attr.viewBox]="'0 0 ' + W + ' ' + H" role="img" [attr.aria-label]="ariaLabel()" preserveAspectRatio="xMidYMid meet">
      <defs>
        <linearGradient [attr.id]="gid" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0" [attr.stop-color]="color()" stop-opacity=".1" /><stop offset="1" [attr.stop-color]="color()" stop-opacity="0" />
        </linearGradient>
      </defs>
      @for (g of yTicks(); track g.v) {
        <line [attr.x1]="PAD.l" [attr.x2]="W - PAD.r" [attr.y1]="g.y" [attr.y2]="g.y" class="grid" />
        <text [attr.x]="PAD.l - 10" [attr.y]="g.y + 4" text-anchor="end" class="tick">{{ g.label }}</text>
      }
      @for (g of xTicks(); track g.t) {
        <text [attr.x]="g.x" [attr.y]="H - 10" text-anchor="middle" class="tick">{{ g.label }}</text>
      }
      @if (targetY(); as ty) {
        <line [attr.x1]="PAD.l" [attr.x2]="W - PAD.r" [attr.y1]="ty" [attr.y2]="ty" class="target" />
        <text [attr.x]="W - PAD.r" [attr.y]="ty - 7" text-anchor="end" class="target-label">{{ targetLabel() }}</text>
      }
      @if (pts().length > 1) {
        <path [attr.d]="areaPath()" [attr.fill]="'url(#' + gid + ')'" />
        <path [attr.d]="linePath()" fill="none" [attr.stroke]="color()" stroke-width="3" stroke-linejoin="round" stroke-linecap="round" />
      }
      @for (p of pts(); track p.t) {
        <circle [attr.cx]="p.x" [attr.cy]="p.y" r="5.5" class="dot" [attr.stroke]="color()"><title>{{ p.tip }}</title></circle>
      }
    </svg>
    <table class="sr-only">
      <caption>{{ ariaLabel() }}</caption>
      <thead><tr><th>Date</th><th>{{ label() }}</th></tr></thead>
      <tbody>@for (p of pts(); track p.t) { <tr><td>{{ p.date }}</td><td>{{ p.text }}</td></tr> }</tbody>
    </table>`,
  styles: `
    :host { display: block; }
    svg { width: 100%; height: auto; overflow: visible; }
    .grid { stroke: var(--border); stroke-width: 1; stroke-dasharray: 2 4; }
    .tick { fill: var(--muted); font: 400 11px var(--font-mono); }
    .dot { fill: var(--surface); stroke-width: 3; }
    .target { stroke: var(--ok); stroke-width: 1.8; stroke-dasharray: 6 6; opacity: .85; }
    .target-label { fill: var(--ok-text); font: 500 11px var(--font-mono); }`,
})
export class LineChartComponent {
  readonly points = input.required<ChartPoint[]>();
  readonly unit = input('cm²');
  readonly label = input('Area');
  readonly decimals = input(1);
  readonly color = input('var(--primary)');
  readonly target = input<number | null>(null);
  readonly targetLabel = input('');
  readonly yMax = input<number | null>(null);

  protected readonly W = 640; protected readonly H = 250;
  protected readonly PAD = { l: 48, r: 16, t: 16, b: 34 };
  protected readonly gid = 'g' + Math.random().toString(36).slice(2, 8);

  private readonly sorted = computed(() => [...this.points()].sort((a, b) => a.t - b.t));
  private readonly domain = computed(() => {
    const s = this.sorted();
    let lo = s[0]?.t ?? Date.now(), hi = s.at(-1)?.t ?? lo;
    if (hi - lo < 36e5) { lo -= 12 * 36e5; hi += 12 * 36e5; }
    const sc = niceScale(this.yMax() ?? Math.max(...s.map(p => p.y), this.target() ?? 0, 0.01) * 1.08);
    return { lo, hi, top: sc.top, step: sc.step };
  });

  private x = (t: number) => { const d = this.domain(); return this.PAD.l + ((t - d.lo) / (d.hi - d.lo)) * (this.W - this.PAD.l - this.PAD.r); };
  private y = (v: number) => { const d = this.domain(); return this.H - this.PAD.b - (v / d.top) * (this.H - this.PAD.t - this.PAD.b); };
  private fmt = (v: number) => v.toFixed(this.decimals());

  protected readonly pts = computed(() => this.sorted().map(p => ({
    t: p.t, x: this.x(p.t), y: this.y(p.y), date: fmtDate(p.t), text: `${this.fmt(p.y)} ${this.unit()}`,
    tip: `${fmtDate(p.t)}: ${this.fmt(p.y)} ${this.unit()}`,
  })));
  protected readonly linePath = computed(() => this.pts().map((p, i) => `${i ? 'L' : 'M'}${p.x.toFixed(1)},${p.y.toFixed(1)}`).join(' '));
  protected readonly areaPath = computed(() => {
    const p = this.pts(); if (!p.length) return '';
    const base = this.y(0);
    return `${this.linePath()} L${p.at(-1)!.x.toFixed(1)},${base} L${p[0].x.toFixed(1)},${base} Z`;
  });
  protected readonly yTicks = computed(() => {
    const { top, step } = this.domain();
    const n = Math.round(top / step);
    const dp = step >= 1 ? 0 : step >= 0.1 ? 1 : 2;
    return Array.from({ length: n + 1 }, (_, i) => { const v = i * step; return { v, y: this.y(v), label: v.toFixed(dp) }; });
  });
  protected readonly xTicks = computed(() => {
    const d = this.domain(); const n = Math.min(5, Math.max(2, this.sorted().length));
    return Array.from({ length: n }, (_, i) => { const t = d.lo + ((d.hi - d.lo) * i) / (n - 1); return { t, x: this.x(t), label: fmtDate(t) }; });
  });
  protected readonly targetY = computed(() => { const t = this.target(); return t == null ? null : this.y(t); });
  protected readonly ariaLabel = computed(() => `${this.label()} over time, ${this.sorted().length} measurements`);
}
