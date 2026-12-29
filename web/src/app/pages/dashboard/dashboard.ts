import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { ApiService } from '../../core/api.service';
import { messageOf } from '../../core/api-error';
import { AuthService } from '../../core/auth.service';
import { area, greeting, relativeTime, triageMeta, trendMeta } from '../../core/format';
import { CaseSummary } from '../../core/models';
import { EntryImageComponent } from '../../shared/entry-image';
import { SparklineComponent } from '../../shared/sparkline';

type Filter = 'all' | 'attention' | 'due';

const needsAttention = (c: CaseSummary) =>
  c.latestTriage === 'Emergency' || c.latestTriage === 'SeeDoctor' || c.trend === 'Worsening' || c.trend === 'Stalled';
const isDue = (c: CaseSummary) => c.checkDue && c.latestTriage !== 'Emergency';

@Component({
  selector: 'app-dashboard',
  imports: [RouterLink, EntryImageComponent, SparklineComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './dashboard.html',
  styleUrl: './dashboard.css',
})
export class DashboardPage {
  private readonly api = inject(ApiService);
  private readonly auth = inject(AuthService);

  protected readonly cases = signal<CaseSummary[] | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly filter = signal<Filter>('all');

  protected readonly today = new Intl.DateTimeFormat('en', { weekday: 'long', month: 'long', day: 'numeric' }).format(new Date());
  protected readonly hello = computed(() => `${greeting()}${this.auth.firstName() ? ', ' + this.auth.firstName() : ''}.`);
  protected readonly attention = computed(() => (this.cases() ?? []).filter(needsAttention));
  protected readonly due = computed(() => (this.cases() ?? []).filter(isDue));
  protected readonly visible = computed(() => {
    const all = this.cases() ?? [];
    const f = this.filter();
    const list = f === 'attention' ? all.filter(needsAttention) : f === 'due' ? all.filter(isDue) : all;
    const score = (c: CaseSummary) => (needsAttention(c) ? 2 : 0) + (isDue(c) ? 1 : 0);
    return [...list].sort((a, b) =>
      score(b) - score(a) || new Date(b.latestAt ?? b.createdAt).getTime() - new Date(a.latestAt ?? a.createdAt).getTime());
  });

  protected readonly triage = triageMeta;
  protected readonly trend = trendMeta;
  protected readonly rel = relativeTime;
  protected readonly areaText = area;
  protected readonly lastArea = (c: CaseSummary) => c.areaHistory?.at(-1) ?? null;

  protected readonly focus = computed(() => this.visible()[0] ?? null);
  protected readonly others = computed(() => this.visible().slice(1));

  constructor() { void this.load(); }

  protected async load() {
    this.error.set(null);
    try { this.cases.set(await firstValueFrom(this.api.cases())); }
    catch (e) { this.error.set(messageOf(e)); this.cases.set([]); }
  }
}
