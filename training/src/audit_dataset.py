"""Audit a classification dataset BEFORE training: class balance, image quality, and a rough SKIN-TONE mix.

Why: published wound-AI systems report performance across skin tones, and datasets collected mostly from light-skinned
patients under-perform on darker skin. This script gives a rough picture of your own data.

How it estimates tone: the Individual Typology Angle (ITA = atan2(L*-50, b*) in degrees) on skin-coloured pixels from
the image border (away from the wound). Buckets follow Chardon et al. (very light > 55, light 41-55, intermediate 28-41,
tan 10-28, brown -30-10, dark < -30). It is only a ROUGH proxy: lighting and white balance shift it. Use it to spot
glaring gaps, not to label people.

Run:  python src/audit_dataset.py                (reads data/<Class>/*.jpg)
      python src/audit_dataset.py --data path
"""
import argparse
import csv
from collections import Counter, defaultdict
from pathlib import Path

import numpy as np
from PIL import Image, ImageOps

EXTS = {".jpg", ".jpeg", ".png", ".bmp", ".webp"}
BUCKETS = ["very_light", "light", "intermediate", "tan", "brown", "dark", "unknown"]


def rgb_to_lab(rgb: np.ndarray) -> np.ndarray:
    c = rgb.astype(np.float64) / 255.0
    c = np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)
    m = np.array([[0.4124564, 0.3575761, 0.1804375], [0.2126729, 0.7151522, 0.0721750], [0.0193339, 0.1191920, 0.9503041]])
    xyz = (c @ m.T) / np.array([0.95047, 1.0, 1.08883])
    f = np.where(xyz > 216 / 24389, np.cbrt(xyz), (24389 / 27 * xyz + 16) / 116)
    return np.stack([116 * f[:, 1] - 16, 500 * (f[:, 0] - f[:, 1]), 200 * (f[:, 1] - f[:, 2])], axis=1)


def skin_mask(rgb: np.ndarray) -> np.ndarray:
    r, g, b = rgb[:, 0].astype(float), rgb[:, 1].astype(float), rgb[:, 2].astype(float)
    cb = 128 - 0.168736 * r - 0.331264 * g + 0.5 * b
    cr = 128 + 0.5 * r - 0.418688 * g - 0.081312 * b
    return (cb >= 77) & (cb <= 127) & (cr >= 133) & (cr <= 173)


def bucket_from_ita(ita: float) -> str:
    if ita > 55: return "very_light"
    if ita > 41: return "light"
    if ita > 28: return "intermediate"
    if ita > 10: return "tan"
    if ita > -30: return "brown"
    return "dark"


def analyze(path: Path):
    img = ImageOps.exif_transpose(Image.open(path)).convert("RGB")
    img.thumbnail((128, 128))
    a = np.asarray(img)
    h, w, _ = a.shape
    yy, xx = np.mgrid[0:h, 0:w]
    border = ~((yy > h * 0.3) & (yy < h * 0.7) & (xx > w * 0.3) & (xx < w * 0.7))   # ignore the centre, where the wound usually is
    px = a[border]
    mean_l = float(rgb_to_lab(a.reshape(-1, 3))[:, 0].mean())
    sk = px[skin_mask(px)]
    if len(sk) < 0.05 * len(px):
        return "unknown", None, mean_l
    lab = rgb_to_lab(sk)
    ita = float(np.degrees(np.arctan2(np.median(lab[:, 0]) - 50, np.median(lab[:, 2]))))
    return bucket_from_ita(ita), ita, mean_l


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--data", default=str(Path(__file__).resolve().parent.parent / "data"))
    ap.add_argument("--out", default=str(Path(__file__).resolve().parent.parent / "artifacts" / "dataset_audit.csv"))
    args = ap.parse_args()
    root = Path(args.data)

    rows, per_class, tone_by_class, flags = [], Counter(), defaultdict(Counter), Counter()
    for cls in sorted(p for p in root.iterdir() if p.is_dir()):
        for f in sorted(cls.rglob("*")):
            if f.suffix.lower() not in EXTS: continue
            try:
                tone, ita, mean_l = analyze(f)
            except Exception as e:
                print("skip", f, e); continue
            per_class[cls.name] += 1; tone_by_class[cls.name][tone] += 1
            if mean_l < 25: flags["very_dark_photos"] += 1
            if mean_l > 88: flags["overexposed_photos"] += 1
            rows.append((str(f.relative_to(root)), cls.name, tone, "" if ita is None else f"{ita:.1f}", f"{mean_l:.1f}"))

    total = sum(per_class.values())
    if total == 0: raise SystemExit(f"No images found under {root}")

    Path(args.out).parent.mkdir(exist_ok=True)
    with open(args.out, "w", newline="") as fh:
        csv.writer(fh).writerows([("path", "class", "tone_bucket", "ita_deg", "mean_L")] + rows)

    print(f"\n{total} images\n")
    print(f"{'class':<16}{'n':>5} " + " ".join(f"{b:>12}" for b in BUCKETS))
    for cls, n in per_class.items():
        print(f"{cls:<16}{n:>5} " + " ".join(f"{tone_by_class[cls][b]:>12}" for b in BUCKETS))
    overall = Counter(t for c in tone_by_class.values() for t in c.elements())
    print(f"{'ALL':<16}{total:>5} " + " ".join(f"{overall[b]:>12}" for b in BUCKETS))

    print("\nWARNINGS")
    known = total - overall["unknown"]
    darker = overall["brown"] + overall["dark"]
    if known and darker / known < 0.15:
        print(f"- Only {100*darker/known:.0f}% of images with a readable skin tone are brown/dark. Expect weaker accuracy on darker skin; collect more before relying on this model.")
    if overall["unknown"] / total > 0.4:
        print(f"- Tone couldn't be read for {100*overall['unknown']/total:.0f}% of images (little visible skin, odd lighting, or filters).")
    for cls, n in per_class.items():
        if n < 100: print(f"- Class '{cls}' has only {n} images; its test accuracy will be noisy.")
    for k, v in flags.items(): print(f"- {v} {k.replace('_', ' ')}")
    print(f"\nPer-image results: {args.out}")


if __name__ == "__main__":
    main()
