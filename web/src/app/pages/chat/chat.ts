import { ChangeDetectionStrategy, Component, ElementRef, HostListener, afterNextRender, computed, effect, inject, input, signal, untracked, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { ApiService } from '../../core/api.service';
import { messageOf } from '../../core/api-error';
import { formatDateTime, prettyLabel, triageMeta } from '../../core/format';
import { HealthService } from '../../core/health.service';
import { CaseDetail, ChatMessage } from '../../core/models';
import { IconComponent } from '../../shared/icon';

const SUGGESTIONS = [
  'Is this normal for how it looks?',
  'How should I clean and cover it?',
  'What signs mean I should see a doctor?',
  'How long will it take to heal?',
];

@Component({
  selector: 'app-chat',
  imports: [FormsModule, RouterLink, IconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './chat.html',
  styleUrl: './chat.css',
})
export class ChatPage {
  readonly id = input.required<string>();

  private readonly api = inject(ApiService);
  protected readonly healthSvc = inject(HealthService);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly scroller = viewChild<ElementRef<HTMLElement>>('scroller');
  private readonly box = viewChild<ElementRef<HTMLTextAreaElement>>('box');

  protected readonly detail = signal<CaseDetail | null>(null);
  protected readonly messages = signal<ChatMessage[]>([]);
  protected readonly draft = signal('');
  protected readonly sending = signal(false);
  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);

  protected readonly suggestions = SUGGESTIONS;
  protected readonly showSuggestions = computed(() => !this.loading() && this.messages().length === 0 && !this.sending());
  protected readonly offline = computed(() => this.healthSvc.health()?.llm === 'offline');
  protected readonly latest = computed(() => this.detail()?.entries.at(-1) ?? null);
  protected readonly triage = triageMeta;
  protected readonly pretty = prettyLabel;
  protected readonly time = formatDateTime;
  protected readonly canSend = computed(() => this.draft().trim().length > 0 && !this.sending());

  constructor() {
    void this.healthSvc.load();
    afterNextRender(() => this.fit());
    effect(() => { this.healthSvc.health(); queueMicrotask(() => this.fit()); });   // the demo banner changes the available height
    effect(() => { const id = this.id(); untracked(() => void this.load(id)); });
    effect(() => { this.messages(); this.sending(); queueMicrotask(() => this.toBottom()); });
  }

  private async load(id: string) {
    this.loading.set(true); this.error.set(null);
    try {
      const [d, m] = await Promise.all([firstValueFrom(this.api.case(id)), firstValueFrom(this.api.chat(id))]);
      this.detail.set(d); this.messages.set(m);
    } catch (e) { this.error.set(messageOf(e)); }
    finally { this.loading.set(false); }
  }

  /** Fills exactly the space between the header (and banner) and the bottom of the screen, so the composer stays in view. */
  @HostListener('window:resize') protected fit() {
    const el = this.host.nativeElement;
    const top = el.getBoundingClientRect().top + window.scrollY;
    el.style.display = 'block';
    el.style.height = `calc(100dvh - ${Math.max(0, top)}px${''})`;
  }

  private toBottom() { const el = this.scroller()?.nativeElement; if (el) el.scrollTo({ top: el.scrollHeight, behavior: 'smooth' }); }

  protected onKey(ev: KeyboardEvent) {
    if (ev.key === 'Enter' && !ev.shiftKey && !ev.isComposing) { ev.preventDefault(); void this.send(); }
  }
  protected grow() {
    const t = this.box()?.nativeElement; if (!t) return;
    t.style.height = 'auto'; t.style.height = `${Math.min(t.scrollHeight, 150)}px`;
  }

  protected async send(text = this.draft()) {
    const msg = text.trim();
    if (!msg || this.sending()) return;
    this.draft.set(''); this.error.set(null); queueMicrotask(() => this.grow());
    this.messages.update(m => [...m, { role: 'user', content: msg, createdAt: new Date().toISOString() }]);
    this.sending.set(true);
    try {
      const r = await firstValueFrom(this.api.sendChat(this.id(), msg));
      this.messages.update(m => [...m, { role: 'assistant', content: r.reply, createdAt: new Date().toISOString() }]);
    } catch (e) { this.error.set(messageOf(e)); }
    finally { this.sending.set(false); }
  }
}
