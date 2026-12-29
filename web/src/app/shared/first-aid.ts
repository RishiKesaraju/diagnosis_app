import { ChangeDetectionStrategy, Component, DestroyRef, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { FirstAidStep } from '../core/models';
import { ToastService } from '../core/toast.service';
import { IconComponent } from './icon';

const C = 2 * Math.PI * 52;

@Component({
  selector: 'app-first-aid',
  imports: [IconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './first-aid.html',
  styleUrl: './first-aid.css',
})
export class FirstAidComponent {
  readonly steps = input.required<FirstAidStep[]>();
  protected readonly index = signal(0);
  protected readonly remaining = signal(0);
  protected readonly running = signal(false);
  protected readonly showAll = signal(false);
  protected readonly speaking = signal(false);

  protected readonly step = computed(() => this.steps()[this.index()] ?? null);
  protected readonly isLast = computed(() => this.index() >= this.steps().length - 1);
  protected readonly total = computed(() => this.step()?.timerSeconds ?? 0);
  protected readonly dash = C;
  protected readonly offset = computed(() => (this.total() ? C * (1 - this.remaining() / this.total()) : C));
  protected readonly clock = computed(() => { const r = this.remaining(); return `${Math.floor(r / 60)}:${String(r % 60).padStart(2, '0')}`; });
  protected readonly finished = computed(() => this.total() > 0 && this.remaining() === 0 && !this.running());

  private timer: ReturnType<typeof setInterval> | null = null;
  private readonly toast = inject(ToastService);

  constructor() {
    inject(DestroyRef).onDestroy(() => { this.stop(); this.cancelSpeech(); });
    effect(() => { this.step(); untracked(() => { this.stop(); this.remaining.set(this.step()?.timerSeconds ?? 0); this.cancelSpeech(); }); });
  }

  protected go(i: number) { this.index.set(Math.max(0, Math.min(this.steps().length - 1, i))); }
  protected next() { if (!this.isLast()) this.go(this.index() + 1); }
  protected prev() { this.go(this.index() - 1); }

  protected toggleTimer() {
    if (this.running()) { this.stop(); return; }
    if (this.remaining() <= 0) this.remaining.set(this.total());
    this.running.set(true);
    this.timer = setInterval(() => {
      this.remaining.update(r => r - 1);
      if (this.remaining() <= 0) { this.stop(); this.remaining.set(0); this.done(); }
    }, 1000);
  }
  protected resetTimer() { this.stop(); this.remaining.set(this.total()); }

  private stop() { if (this.timer) clearInterval(this.timer); this.timer = null; this.running.set(false); }

  private done() {
    this.toast.ok('Timer finished.');
    try { navigator.vibrate?.([200, 100, 200]); } catch { /* unsupported */ }
    try {
      const ctx = new AudioContext();
      [0, 0.28, 0.56].forEach(d => {
        const o = ctx.createOscillator(), g = ctx.createGain();
        o.frequency.value = 880; g.gain.value = 0.08; o.connect(g); g.connect(ctx.destination);
        o.start(ctx.currentTime + d); o.stop(ctx.currentTime + d + 0.18);
      });
    } catch { /* audio blocked */ }
    this.speak('Timer finished.');
  }

  protected readAloud() {
    const s = this.step(); if (!s) return;
    if (this.speaking()) { this.cancelSpeech(); return; }
    this.speak(`${s.title}. ${s.detail}`);
  }
  private speak(text: string) {
    if (!('speechSynthesis' in window)) { this.toast.show('Read aloud is not supported in this browser.'); return; }
    speechSynthesis.cancel();
    const u = new SpeechSynthesisUtterance(text);
    u.rate = 0.95; u.onstart = () => this.speaking.set(true); u.onend = u.onerror = () => this.speaking.set(false);
    speechSynthesis.speak(u);
  }
  private cancelSpeech() { if ('speechSynthesis' in window) speechSynthesis.cancel(); this.speaking.set(false); }
}
