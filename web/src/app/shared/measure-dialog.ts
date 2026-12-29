import { ChangeDetectionStrategy, Component, ElementRef, HostListener, computed, effect, inject, input, model, output, signal, untracked, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { ApiService } from '../core/api.service';
import { messageOf } from '../core/api-error';
import { REFERENCE_OBJECTS, area, areaCm2 } from '../core/format';
import { ImageService } from '../core/image.service';
import { Entry } from '../core/models';
import { ToastService } from '../core/toast.service';
import { IconComponent } from './icon';

type Pt = [number, number];
type Hit = { kind: 'ref' | 'poly'; i: number };

@Component({
  selector: 'app-measure-dialog',
  imports: [FormsModule, IconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './measure-dialog.html',
  styleUrl: './measure-dialog.css',
})
export class MeasureDialogComponent {
  readonly entry = input.required<Entry>();
  readonly open = model(false);
  readonly saved = output<Entry>();

  private readonly api = inject(ApiService);
  private readonly images = inject(ImageService);
  private readonly toast = inject(ToastService);
  private readonly dlg = viewChild.required<ElementRef<HTMLDialogElement>>('dlg');
  private readonly cv = viewChild.required<ElementRef<HTMLCanvasElement>>('cv');
  private readonly stage = viewChild.required<ElementRef<HTMLElement>>('stage');

  protected readonly step = signal<'ref' | 'outline'>('ref');
  protected readonly refPts = signal<Pt[]>([]);
  protected readonly poly = signal<Pt[]>([]);
  protected readonly refId = signal('us_quarter');
  protected readonly customMm = signal(24);
  protected readonly busy = signal(false);
  protected readonly autoBusy = signal(false);
  protected readonly info = signal<string | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly loading = signal(true);
  protected readonly objects = REFERENCE_OBJECTS;

  protected readonly refMm = computed(() => this.refId() === 'custom' ? this.customMm() : (REFERENCE_OBJECTS.find(r => r.id === this.refId())?.mm ?? 24.26));
  protected readonly refPx = computed(() => {
    const p = this.refPts(); return p.length === 2 ? Math.hypot(p[0][0] - p[1][0], p[0][1] - p[1][1]) : 0;
  });
  protected readonly live = computed(() => this.refPx() > 0 && this.poly().length >= 3 ? areaCm2(this.poly(), this.refPx(), this.refMm()) : null);
  protected readonly liveText = computed(() => { const v = this.live(); return v == null ? '' : area(Math.round(v * 100) / 100); });
  protected readonly canSave = computed(() => (this.live() ?? 0) > 0 && !this.busy());
  protected readonly hint = computed(() => {
    if (this.step() === 'ref') {
      const n = this.refPts().length;
      return n === 0 ? 'Tap one edge of the coin.' : n === 1 ? 'Now tap the opposite edge of the coin.' : 'Scale set. Drag the points to fine-tune, then continue.';
    }
    const n = this.poly().length;
    return n === 0 ? 'Tap around the wound edge, or use Auto-outline.' : n < 3 ? 'Keep tapping. You need at least 3 points.' : 'Drag points to adjust. Tap a line to add a point.';
  });

  private img: HTMLImageElement | null = null;
  private scale = 1;
  private drag: Hit | null = null;
  private seq = 0;

  constructor() {
    effect(() => {
      const isOpen = this.open();
      const el = this.dlg().nativeElement;
      if (isOpen && !el.open) { el.showModal(); untracked(() => void this.begin()); }
      else if (!isOpen && el.open) el.close();
    });
    effect(() => { this.refPts(); this.poly(); this.refMm(); this.draw(); });
  }

  @HostListener('window:resize') protected onResize() { if (this.open()) { this.layout(); this.draw(); } }

  private async begin() {
    const mySeq = ++this.seq;
    this.step.set('ref'); this.refPts.set([]); this.poly.set([]); this.info.set(null); this.error.set(null); this.loading.set(true);
    const url = await this.images.photo(this.entry().id);
    if (!url || mySeq !== this.seq) { this.loading.set(false); this.error.set("Couldn't load the photo."); return; }
    const im = new Image(); im.src = url;
    try { await im.decode(); } catch { this.error.set("Couldn't load the photo."); this.loading.set(false); return; }
    this.img = im; this.loading.set(false);
    requestAnimationFrame(() => { this.layout(); this.draw(); });
  }

  private layout() {
    const e = this.entry(); const c = this.cv().nativeElement; const box = this.stage().nativeElement;
    const ratio = e.height / e.width;
    const maxH = Math.max(280, Math.min(window.innerHeight * 0.64, 640));
    const w = Math.max(160, Math.min(box.clientWidth, maxH / ratio));
    const h = w * ratio;
    const dpr = Math.min(window.devicePixelRatio || 1, 2);
    c.style.width = `${w}px`; c.style.height = `${h}px`;
    c.width = Math.round(w * dpr); c.height = Math.round(h * dpr);
    this.scale = w / e.width;
  }

  private draw() {
    const c = this.cv()?.nativeElement; const im = this.img; if (!c || !im || !c.width) return;
    const e = this.entry(); const ctx = c.getContext('2d'); if (!ctx) return;
    const dpr = c.width / (e.width * this.scale); const s = this.scale; const k = 1 / s;   // k: image px per screen px
    ctx.setTransform(dpr * s, 0, 0, dpr * s, 0, 0);
    ctx.clearRect(0, 0, e.width, e.height);
    ctx.drawImage(im, 0, 0, e.width, e.height);

    const poly = this.poly(), ref = this.refPts();
    if (poly.length >= 2) {
      ctx.beginPath(); poly.forEach(([x, y], i) => i ? ctx.lineTo(x, y) : ctx.moveTo(x, y));
      if (poly.length >= 3) { ctx.closePath(); ctx.fillStyle = 'rgba(255,59,59,.20)'; ctx.fill(); }
      ctx.strokeStyle = '#FF3B3B'; ctx.lineWidth = 2.6 * k; ctx.lineJoin = 'round'; ctx.stroke();
    }
    if (ref.length === 2) {
      ctx.beginPath(); ctx.moveTo(...ref[0]); ctx.lineTo(...ref[1]);
      ctx.strokeStyle = '#FFA21A'; ctx.lineWidth = 3 * k; ctx.stroke();
      const mx = (ref[0][0] + ref[1][0]) / 2, my = (ref[0][1] + ref[1][1]) / 2;
      const text = `${this.refMm()} mm`;
      ctx.font = `700 ${13 * k}px system-ui, sans-serif`; ctx.textAlign = 'center'; ctx.lineWidth = 4 * k; ctx.strokeStyle = 'rgba(0,0,0,.65)'; ctx.fillStyle = '#fff';
      ctx.strokeText(text, mx, my - 12 * k); ctx.fillText(text, mx, my - 12 * k);
    }
    const dot = (p: Pt, color: string, r: number) => { ctx.beginPath(); ctx.arc(p[0], p[1], r * k, 0, Math.PI * 2); ctx.fillStyle = color; ctx.fill(); ctx.lineWidth = 2.4 * k; ctx.strokeStyle = '#fff'; ctx.stroke(); };
    poly.forEach((p, i) => dot(p, '#FF3B3B', i === 0 ? 8.5 : 6.5));
    ref.forEach(p => dot(p, '#FFA21A', 7.5));
  }

  // ---------- pointer interaction ----------
  private toImg(ev: PointerEvent): Pt {
    const r = this.cv().nativeElement.getBoundingClientRect(); const e = this.entry();
    return [Math.min(e.width, Math.max(0, (ev.clientX - r.left) / this.scale)), Math.min(e.height, Math.max(0, (ev.clientY - r.top) / this.scale))];
  }
  private hit(p: Pt): Hit | null {
    const tol = 18 / this.scale; let best: Hit | null = null; let bd = tol;
    this.poly().forEach((q, i) => { const d = Math.hypot(q[0] - p[0], q[1] - p[1]); if (d < bd) { bd = d; best = { kind: 'poly', i }; } });
    this.refPts().forEach((q, i) => { const d = Math.hypot(q[0] - p[0], q[1] - p[1]); if (d < bd) { bd = d; best = { kind: 'ref', i }; } });
    return best;
  }
  private nearestEdge(p: Pt): number | null {
    const pts = this.poly(); if (pts.length < 3) return null;
    const tol = 12 / this.scale; let best: number | null = null; let bd = tol;
    for (let i = 0; i < pts.length; i++) {
      const a = pts[i], b = pts[(i + 1) % pts.length];
      const dx = b[0] - a[0], dy = b[1] - a[1]; const l2 = dx * dx + dy * dy || 1;
      const t = Math.max(0, Math.min(1, ((p[0] - a[0]) * dx + (p[1] - a[1]) * dy) / l2));
      const d = Math.hypot(p[0] - (a[0] + t * dx), p[1] - (a[1] + t * dy));
      if (d < bd) { bd = d; best = i; }
    }
    return best;
  }

  protected onDown(ev: PointerEvent) {
    if (this.loading()) return;
    ev.preventDefault();
    (ev.target as HTMLElement).setPointerCapture(ev.pointerId);
    const p = this.toImg(ev);
    const h = this.hit(p);
    if (h) { this.drag = h; return; }
    this.error.set(null);
    if (this.step() === 'ref') {
      if (this.refPts().length < 2) this.refPts.update(a => [...a, p]);
    } else {
      const edge = this.nearestEdge(p);
      this.poly.update(a => edge === null ? [...a, p] : [...a.slice(0, edge + 1), p, ...a.slice(edge + 1)]);
    }
  }
  protected onMove(ev: PointerEvent) {
    const c = this.cv().nativeElement;
    if (!this.drag) { c.style.cursor = this.hit(this.toImg(ev)) ? 'grab' : 'crosshair'; return; }
    c.style.cursor = 'grabbing';
    const p = this.toImg(ev); const { kind, i } = this.drag;
    (kind === 'poly' ? this.poly : this.refPts).update(a => a.map((q, j) => (j === i ? p : q)));
  }
  protected onUp() { this.drag = null; }

  // ---------- actions ----------
  protected undo() {
    if (this.step() === 'ref') this.refPts.update(a => a.slice(0, -1)); else this.poly.update(a => a.slice(0, -1));
  }
  protected clear() { if (this.step() === 'ref') this.refPts.set([]); else this.poly.set([]); this.info.set(null); }
  protected goOutline() { if (this.refPts().length === 2) this.step.set('outline'); }
  protected goRef() { this.step.set('ref'); }

  protected async auto() {
    this.autoBusy.set(true); this.error.set(null); this.info.set(null);
    try {
      const r = await firstValueFrom(this.api.autoOutline(this.entry().id));
      this.info.set(r.message);
      if (r.available && r.polygon.length >= 3) this.poly.set(r.polygon.map(([x, y]) => [x, y] as Pt));
    } catch (e) { this.error.set(messageOf(e)); }
    finally { this.autoBusy.set(false); }
  }

  protected async save() {
    if (!this.canSave()) return;
    this.busy.set(true); this.error.set(null);
    try {
      const updated = await firstValueFrom(this.api.measure(this.entry().id, { referenceMm: this.refMm(), referencePixels: this.refPx(), polygon: this.poly() }));
      this.toast.ok(`Saved: ${area(updated.areaCm2)}`);
      this.saved.emit(updated);
      this.open.set(false);
    } catch (e) { this.error.set(messageOf(e)); }
    finally { this.busy.set(false); }
  }

  protected close() { this.open.set(false); }
  protected setRef(id: string) { this.refId.set(id); }
}
