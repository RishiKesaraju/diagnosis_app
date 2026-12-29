import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { ApiService } from '../../core/api.service';
import { messageOf } from '../../core/api-error';
import { ConfirmService } from '../../core/confirm.service';
import { area, formatDate, formatDateTime, percent, prettyLabel, relativeTime, triageMeta, trendMeta } from '../../core/format';
import { CaseDetail } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { CompareComponent } from '../../shared/compare';
import { EntryImageComponent } from '../../shared/entry-image';
import { IconComponent } from '../../shared/icon';
import { ChartPoint, LineChartComponent } from '../../shared/line-chart';

@Component({
  selector: 'app-wound',
  imports: [RouterLink, IconComponent, EntryImageComponent, LineChartComponent, CompareComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './wound.html',
  styleUrl: './wound.css',
})
export class WoundPage {
  readonly id = input.required<string>();

  private readonly api = inject(ApiService);
  private readonly router = inject(Router);
  private readonly confirm = inject(ConfirmService);
  private readonly toast = inject(ToastService);

  protected readonly detail = signal<CaseDetail | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly pdfBusy = signal(false);

  protected readonly entries = computed(() => this.detail()?.entries ?? []);
  protected readonly timeline = computed(() => [...this.entries()].reverse());
  protected readonly first = computed(() => this.entries()[0] ?? null);
  protected readonly latest = computed(() => this.entries().at(-1) ?? null);
  protected readonly trendInfo = computed(() => trendMeta(this.detail()?.trend.trend));
  protected readonly latestTriage = computed(() => triageMeta(this.latest()?.triageLevel));

  protected readonly measured = computed(() => this.entries().filter(e => e.areaCm2 != null));
  protected readonly areaPoints = computed<ChartPoint[]>(() => this.measured().map(e => ({ t: Date.parse(e.createdAt), y: e.areaCm2! })));
  protected readonly painPoints = computed<ChartPoint[]>(() => this.entries().filter(e => e.painScore != null).map(e => ({ t: Date.parse(e.createdAt), y: e.painScore! })));
  protected readonly benchmark = computed(() => { const f = this.measured()[0]; return f && this.measured().length >= 2 ? f.areaCm2! / 2 : null; });
  protected readonly ratio = computed(() => { const l = this.latest(); return l ? `${l.width} / ${l.height}` : '4 / 3'; });
  protected readonly latestArea = computed(() => this.measured().at(-1)?.areaCm2 ?? null);
  protected readonly sinceFirst = computed(() => this.detail()?.trend.changeSinceFirstPct ?? null);

  protected readonly area = area;
  protected readonly pretty = prettyLabel;
  protected readonly pct = percent;
  protected readonly rel = relativeTime;
  protected readonly date = formatDate;
  protected readonly dateTime = formatDateTime;
  protected readonly triage = triageMeta;
  protected readonly rounded = Math.round;

  constructor() { effect(() => { const id = this.id(); untracked(() => void this.load(id)); }); }

  protected async load(id = this.id()) {
    this.error.set(null);
    try { this.detail.set(await firstValueFrom(this.api.case(id))); }
    catch (e) { this.error.set(messageOf(e)); }
  }

  protected async downloadPdf() {
    this.pdfBusy.set(true);
    try {
      const blob = await firstValueFrom(this.api.report(this.id()));
      const url = URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = url; a.download = `wound-report-${new Date().toISOString().slice(0, 10)}.pdf`;
      document.body.appendChild(a); a.click(); a.remove();
      setTimeout(() => URL.revokeObjectURL(url), 5000);
      this.toast.ok('Report downloaded.');
    } catch (e) { this.toast.error(messageOf(e)); }
    finally { this.pdfBusy.set(false); }
  }

  protected async remove() {
    const d = this.detail(); if (!d) return;
    const ok = await this.confirm.ask({
      title: `Delete "${d.title}"?`, danger: true, confirmText: 'Delete wound',
      message: `All ${d.entries.length} ${d.entries.length === 1 ? 'photo' : 'photos'}, measurements, notes and chat for this wound will be permanently deleted.`,
    });
    if (!ok) return;
    try { await firstValueFrom(this.api.deleteCase(d.id)); this.toast.ok('Wound deleted.'); await this.router.navigateByUrl('/'); }
    catch (e) { this.toast.error(messageOf(e)); }
  }
}
