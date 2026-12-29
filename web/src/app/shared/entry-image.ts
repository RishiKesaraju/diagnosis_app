import { ChangeDetectionStrategy, Component, effect, inject, input, signal } from '@angular/core';
import { ImageService } from '../core/image.service';
import { IconComponent } from './icon';

/** Shows an authenticated photo (or its AI heatmap) with a loading skeleton and a graceful fallback. */
@Component({
  selector: 'app-entry-image',
  imports: [IconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @switch (state()) {
      @case ('ready') { <img [src]="src()" [alt]="alt()" [style.object-fit]="fit()" draggable="false" /> }
      @case ('error') { <div class="ph"><app-icon name="image" [size]="26" /></div> }
      @default { <div class="skel fill"></div> }
    }`,
  styles: `
    :host { display: block; position: relative; overflow: hidden; background: var(--surface-2); }
    img { width: 100%; height: 100%; display: block; }
    .ph { position: absolute; inset: 0; display: grid; place-items: center; color: var(--muted); }
    .fill { position: absolute; inset: 0; border-radius: 0; }`,
})
export class EntryImageComponent {
  readonly entryId = input.required<string>();
  readonly kind = input<'photo' | 'heat'>('photo');
  readonly alt = input('');
  readonly fit = input<'cover' | 'contain'>('cover');

  private readonly images = inject(ImageService);
  protected readonly src = signal<string | null>(null);
  protected readonly state = signal<'loading' | 'ready' | 'error'>('loading');

  constructor() {
    effect(() => {
      const id = this.entryId(); const kind = this.kind();
      this.state.set('loading');
      const p = kind === 'heat' ? this.images.heatmap(id) : this.images.photo(id);
      void p.then(url => {
        if (id !== this.entryId() || kind !== this.kind()) return;   // a newer request replaced this one
        this.src.set(url);
        this.state.set(url ? 'ready' : 'error');
      });
    });
  }
}
