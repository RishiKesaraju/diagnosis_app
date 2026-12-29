import { HttpEventType } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, HostListener, computed, effect, inject, input, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { ApiService } from '../../core/api.service';
import { messageOf } from '../../core/api-error';
import { BODY_LOCATIONS, SYMPTOM_GROUPS } from '../../core/format';
import { ImageService, PreparedImage } from '../../core/image.service';
import { CaseSummary, Entry, SymptomKey } from '../../core/models';
import { IconComponent } from '../../shared/icon';

type Stage = 'idle' | 'preparing' | 'uploading' | 'analyzing';

@Component({
  selector: 'app-check',
  imports: [FormsModule, RouterLink, IconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './check.html',
  styleUrl: './check.css',
})
export class CheckPage {
  private readonly api = inject(ApiService);
  private readonly images = inject(ImageService);
  private readonly router = inject(Router);

  /** `?case=<id>` pre-selects an existing wound. */
  readonly caseId = input<string | undefined>(undefined, { alias: 'case' });

  protected readonly fileInput = viewChild.required<ElementRef<HTMLInputElement>>('fileInput');
  protected readonly camInput = viewChild.required<ElementRef<HTMLInputElement>>('camInput');

  protected readonly cases = signal<CaseSummary[] | null>(null);
  protected readonly selected = signal<string>('new');
  protected readonly title = signal('');
  protected readonly location = signal('');
  protected readonly photo = signal<PreparedImage | null>(null);
  protected readonly dragging = signal(false);
  protected readonly stage = signal<Stage>('idle');
  protected readonly pct = signal(0);
  protected readonly error = signal<string | null>(null);

  protected readonly trackPain = signal(false);
  protected readonly pain = signal(3);
  protected readonly dressing = signal(false);
  protected readonly note = signal('');
  protected readonly symptoms = signal<Partial<Record<SymptomKey, boolean>>>({});

  protected readonly groups = SYMPTOM_GROUPS;
  protected readonly locations = BODY_LOCATIONS;
  protected readonly touch = typeof matchMedia === 'function' && matchMedia('(pointer: coarse)').matches;
  protected readonly busy = computed(() => this.stage() !== 'idle');
  protected readonly isNew = computed(() => this.selected() === 'new');
  protected readonly selectedCount = computed(() => Object.values(this.symptoms()).filter(Boolean).length);
  protected readonly painFace = computed(() => { const p = this.pain(); return p <= 2 ? 'Mild' : p <= 5 ? 'Moderate' : p <= 7 ? 'Strong' : 'Severe'; });

  constructor() {
    inject(DestroyRef).onDestroy(() => this.revoke());
    void firstValueFrom(this.api.cases()).then(c => this.cases.set(c)).catch(e => { this.cases.set([]); this.error.set(messageOf(e)); });
    effect(() => {
      const id = this.caseId(); const list = this.cases();
      if (id && list?.some(c => c.id === id)) this.selected.set(id);
    });
  }

  private revoke() { const p = this.photo(); if (p) URL.revokeObjectURL(p.previewUrl); }

  protected async onFile(file: File | null | undefined) {
    if (!file) return;
    if (!file.type.startsWith('image/') && !/\.(heic|heif|jpe?g|png|webp)$/i.test(file.name)) { this.error.set('Please choose an image file.'); return; }
    this.error.set(null); this.stage.set('preparing');
    try { const p = await this.images.prepare(file); this.revoke(); this.photo.set(p); }
    catch (e) { this.error.set(e instanceof Error ? e.message : 'Could not read that photo.'); }
    finally { this.stage.set('idle'); }
  }
  protected onPick(ev: Event) { const el = ev.target as HTMLInputElement; void this.onFile(el.files?.[0]); el.value = ''; }
  protected onDrop(ev: DragEvent) { ev.preventDefault(); this.dragging.set(false); void this.onFile(ev.dataTransfer?.files?.[0]); }
  protected onDragOver(ev: DragEvent) { ev.preventDefault(); this.dragging.set(true); }

  @HostListener('window:paste', ['$event'])
  protected onPaste(ev: ClipboardEvent) {
    const f = Array.from(ev.clipboardData?.files ?? []).find(x => x.type.startsWith('image/'));
    if (f) void this.onFile(f);
  }

  protected removePhoto() { this.revoke(); this.photo.set(null); }
  protected setSymptom(k: SymptomKey, on: boolean) { this.symptoms.update(s => ({ ...s, [k]: on })); }
  protected isOn(k: SymptomKey) { return !!this.symptoms()[k]; }
  protected sym(k: string) { return this.isOn(k as SymptomKey); }

  protected async analyze() {
    const photo = this.photo();
    if (!photo) { this.error.set('Add a photo first.'); window.scrollTo({ top: 0, behavior: 'smooth' }); return; }
    this.error.set(null); this.pct.set(0); this.stage.set('uploading');
    try {
      let caseId = this.selected();
      if (caseId === 'new') {
        const t = this.title().trim() || `Wound ${new Intl.DateTimeFormat('en', { month: 'short', day: 'numeric' }).format(new Date())}`;
        caseId = (await firstValueFrom(this.api.createCase(t.slice(0, 80), this.location() || null))).id;
      }
      const form = new FormData();
      form.append('image', photo.blob, 'photo.jpg');
      form.append('symptoms', JSON.stringify(Object.fromEntries(Object.entries(this.symptoms()).filter(([, v]) => v))));
      if (this.trackPain()) form.append('pain', String(this.pain()));
      if (this.note().trim()) form.append('note', this.note().trim().slice(0, 300));
      form.append('dressingChanged', String(this.dressing()));

      const entry = await new Promise<Entry>((resolve, reject) => {
        this.api.addEntry(caseId, form).subscribe({
          next: ev => {
            if (ev.type === HttpEventType.UploadProgress && ev.total) {
              this.pct.set(Math.round((ev.loaded / ev.total) * 100));
              if (ev.loaded >= ev.total) this.stage.set('analyzing');
            } else if (ev.type === HttpEventType.Response && ev.body) resolve(ev.body);
          },
          error: reject,
        });
      });
      await this.router.navigate(['/wound', caseId, 'entry', entry.id], { state: { entry } });
    } catch (e) {
      this.error.set(messageOf(e));
      window.scrollTo({ top: 0, behavior: 'smooth' });
    } finally {
      this.stage.set('idle');
    }
  }
}
