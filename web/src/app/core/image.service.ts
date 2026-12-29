import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { ApiService } from './api.service';

export interface PreparedImage { blob: Blob; width: number; height: number; previewUrl: string; }

const MAX_SIDE = 1600;

@Injectable({ providedIn: 'root' })
export class ImageService {
  private readonly api = inject(ApiService);
  private readonly cache = new Map<string, Promise<string | null>>();

  /** Authenticated images can't be used as plain <img src>, so we fetch them as blobs and cache the object URL. */
  photo(entryId: string) { return this.load(`p:${entryId}`, () => firstValueFrom(this.api.entryImage(entryId))); }
  heatmap(entryId: string) { return this.load(`h:${entryId}`, () => firstValueFrom(this.api.entryHeatmap(entryId))); }

  private load(key: string, get: () => Promise<Blob>): Promise<string | null> {
    let p = this.cache.get(key);
    if (!p) {
      p = get().then(b => URL.createObjectURL(b)).catch(() => null);
      this.cache.set(key, p);
    }
    return p;
  }

  forget(entryId: string) {
    for (const k of [`p:${entryId}`, `h:${entryId}`]) {
      this.cache.get(k)?.then(u => u && URL.revokeObjectURL(u));
      this.cache.delete(k);
    }
  }

  clear() {
    for (const p of this.cache.values()) p.then(u => u && URL.revokeObjectURL(u));
    this.cache.clear();
  }

  /**
   * Downscales to at most 1600px and re-encodes as JPEG in the browser.
   * This makes uploads fast, strips location metadata before it leaves the device, and converts formats
   * such as HEIC where the browser can decode them.
   */
  async prepare(file: File): Promise<PreparedImage> {
    let bmp: ImageBitmap;
    try {
      bmp = await createImageBitmap(file, { imageOrientation: 'from-image' });
    } catch {
      throw new Error("This photo format isn't supported by your browser. Try a JPEG or PNG.");
    }
    const scale = Math.min(1, MAX_SIDE / Math.max(bmp.width, bmp.height));
    const w = Math.max(1, Math.round(bmp.width * scale)), h = Math.max(1, Math.round(bmp.height * scale));
    const canvas = document.createElement('canvas');
    canvas.width = w; canvas.height = h;
    const ctx = canvas.getContext('2d');
    if (!ctx) throw new Error('Could not process the photo in this browser.');
    ctx.drawImage(bmp, 0, 0, w, h);
    bmp.close();
    const blob = await new Promise<Blob | null>(r => canvas.toBlob(r, 'image/jpeg', 0.9));
    if (!blob) throw new Error('Could not process the photo in this browser.');
    return { blob, width: w, height: h, previewUrl: URL.createObjectURL(blob) };
  }
}
