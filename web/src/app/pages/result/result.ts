import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { ApiService } from '../../core/api.service';
import { messageOf } from '../../core/api-error';
import { ConfirmService } from '../../core/confirm.service';
import { FEEDBACK_LABELS, area, formatDateTime, percent, prettyLabel, triageMeta } from '../../core/format';
import { HealthService } from '../../core/health.service';
import { ImageService } from '../../core/image.service';
import { CaseDetail, Entry } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { EntryImageComponent } from '../../shared/entry-image';
import { FirstAidComponent } from '../../shared/first-aid';
import { IconComponent } from '../../shared/icon';
import { MeasureDialogComponent } from '../../shared/measure-dialog';
import { ModalComponent } from '../../shared/modal';

@Component({
  selector: 'app-result',
  imports: [FormsModule, RouterLink, IconComponent, EntryImageComponent, FirstAidComponent, MeasureDialogComponent, ModalComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './result.html',
  styleUrl: './result.css',
})
export class ResultPage {
  readonly id = input.required<string>();
  readonly entryId = input.required<string>();

  private readonly api = inject(ApiService);
  private readonly router = inject(Router);
  private readonly confirm = inject(ConfirmService);
  private readonly toast = inject(ToastService);
  private readonly images = inject(ImageService);
  private readonly healthSvc = inject(HealthService);

  /** The entry we just created arrives through navigation state, so the page can paint instantly. */
  private readonly seed = signal<Entry | null>(((this.router.getCurrentNavigation()?.extras.state ?? {}) as { entry?: Entry }).entry ?? null);
  protected readonly detail = signal<CaseDetail | null>(null);
  protected readonly loadError = signal<string | null>(null);

  protected readonly entry = computed<Entry | null>(() =>
    this.detail()?.entries.find(e => e.id === this.entryId()) ?? (this.seed()?.id === this.entryId() ? this.seed() : null));
  protected readonly meta = computed(() => triageMeta(this.entry()?.triageLevel));
  protected readonly demo = computed(() => this.healthSvc.health()?.demo ?? false);
  protected readonly previousArea = computed(() => {
    const d = this.detail(), e = this.entry(); if (!d || !e) return null;
    const earlier = d.entries.filter(x => x.areaCm2 != null && x.createdAt < e.createdAt);
    return earlier.length ? earlier[earlier.length - 1].areaCm2 : null;
  });
  protected readonly areaChange = computed(() => {
    const a = this.entry()?.areaCm2, p = this.previousArea();
    return a != null && p ? Math.round(((a - p) / p) * 100) : null;
  });
  protected readonly aiTitle = computed(() => {
    const e = this.entry(); if (!e) return '';
    return e.isConfident ? `Looks like ${prettyLabel(e.label)}` : e.likelyNotAWound ? 'This may not be a wound photo' : 'Not sure what this is';
  });
  protected readonly aiSub = computed(() => {
    const e = this.entry(); if (!e) return '';
    return e.isConfident ? `${percent(e.confidence)} confident. Check it against what you see.` : 'Retake the photo in good light, closer to the wound.';
  });

  protected readonly view = signal<'photo' | 'heat'>('photo');
  protected readonly measureOpen = signal(false);
  protected readonly lightboxOpen = signal(false);
  protected readonly feedbackOpen = signal(false);
  protected readonly diaryOpen = signal(false);
  protected readonly busy = signal(false);

  protected readonly feedbackLabel = signal<string | null>(null);
  protected readonly feedbackConsent = signal(false);
  protected readonly dTrack = signal(false);
  protected readonly dPain = signal(3);
  protected readonly dDressing = signal(false);
  protected readonly dNote = signal('');

  protected readonly feedbackLabels = FEEDBACK_LABELS;
  protected readonly pretty = prettyLabel;
  protected readonly pct = percent;
  protected readonly fmt = formatDateTime;
  protected readonly areaText = area;
  protected readonly mapsUrl = 'https://www.google.com/maps/search/urgent+care+near+me';

  constructor() {
    void this.healthSvc.load();
    effect(() => { const id = this.id(); untracked(() => void this.load(id)); });
    effect(() => { this.entryId(); untracked(() => this.view.set('photo')); });
  }

  private async load(id: string) {
    this.loadError.set(null);
    try { this.detail.set(await firstValueFrom(this.api.case(id))); }
    catch (e) { this.loadError.set(messageOf(e)); }
  }

  private replace(u: Entry) {
    this.detail.update(d => d && { ...d, entries: d.entries.map(e => (e.id === u.id ? u : e)) });
    if (this.seed()?.id === u.id) this.seed.set(u);
    void this.load(this.id());   // trend and alerts may have changed
  }

  protected onMeasured(u: Entry) { this.replace(u); }

  protected openFeedback() { this.feedbackLabel.set(null); this.feedbackConsent.set(false); this.feedbackOpen.set(true); }
  protected async sendFeedback() {
    const e = this.entry(); if (!e || !this.feedbackLabel()) return;
    this.busy.set(true);
    try {
      await firstValueFrom(this.api.feedback(e.id, { correctLabel: this.feedbackLabel(), consentToTrain: this.feedbackConsent() }));
      this.feedbackOpen.set(false);
      this.toast.ok('Thanks. Your feedback was recorded.');
    } catch (err) { this.toast.error(messageOf(err)); }
    finally { this.busy.set(false); }
  }

  protected openDiary() {
    const e = this.entry(); if (!e) return;
    this.dTrack.set(e.painScore != null); this.dPain.set(e.painScore ?? 3); this.dDressing.set(e.dressingChanged); this.dNote.set(e.note ?? '');
    this.diaryOpen.set(true);
  }
  protected async saveDiary() {
    const e = this.entry(); if (!e) return;
    this.busy.set(true);
    try {
      const u = await firstValueFrom(this.api.diary(e.id, { pain: this.dTrack() ? this.dPain() : null, note: this.dNote().trim(), dressingChanged: this.dDressing() }));
      this.replace(u); this.diaryOpen.set(false); this.toast.ok('Diary updated.');
    } catch (err) { this.toast.error(messageOf(err)); }
    finally { this.busy.set(false); }
  }

  protected async remove() {
    const e = this.entry(); if (!e) return;
    const ok = await this.confirm.ask({ title: 'Delete this check?', message: 'The photo and its analysis will be permanently deleted. Other checks for this wound stay.', confirmText: 'Delete check', danger: true });
    if (!ok) return;
    try {
      await firstValueFrom(this.api.deleteEntry(e.id));
      this.images.forget(e.id);
      this.toast.ok('Check deleted.');
      await this.router.navigate(['/wound', this.id()]);
    } catch (err) { this.toast.error(messageOf(err)); }
  }
}
