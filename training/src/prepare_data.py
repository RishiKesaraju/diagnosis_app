"""Validate images, drop near-duplicates, and create ONE fixed train/val/test split.

Expected layout:  data/<ClassName>/*.jpg|png|...
Run:  python src/prepare_data.py

Why: the Colab notebook split AFTER copying files and never held out a test set.
Near-duplicate images landing in both train and val inflate accuracy.
"""
import imagehash
import pandas as pd
from PIL import Image
from sklearn.model_selection import train_test_split

from common import DATA_DIR, ROOT

EXTS = {".jpg", ".jpeg", ".png", ".bmp", ".webp"}
HASH_DIST = 4  # perceptual-hash Hamming distance <= this => duplicate


def main():
    rows, bad = [], 0
    for cls_dir in sorted(p for p in DATA_DIR.iterdir() if p.is_dir()):
        for f in sorted(cls_dir.rglob("*")):
            if f.suffix.lower() not in EXTS:
                continue
            try:
                with Image.open(f) as im:
                    im = im.convert("RGB")
                    h = imagehash.phash(im)
                rows.append((str(f.relative_to(DATA_DIR)), cls_dir.name, h))
            except Exception as e:
                bad += 1
                print(f"skip unreadable {f}: {e}")

    # Greedy near-duplicate removal (fine for a few thousand images).
    kept, hashes, dropped = [], [], 0
    for path, label, h in rows:
        if any(h - k <= HASH_DIST for k in hashes):
            dropped += 1
            continue
        hashes.append(h)
        kept.append((path, label))

    df = pd.DataFrame(kept, columns=["path", "label"])
    train, rest = train_test_split(df, test_size=0.30, stratify=df["label"], random_state=42)
    val, test = train_test_split(rest, test_size=0.50, stratify=rest["label"], random_state=42)
    train, val, test = train.assign(split="train"), val.assign(split="val"), test.assign(split="test")
    out = pd.concat([train, val, test]).reset_index(drop=True)
    out.to_csv(ROOT / "splits.csv", index=False)

    print(f"unreadable: {bad} | near-duplicates dropped: {dropped} | kept: {len(df)}")
    print(out.groupby(["split", "label"]).size().unstack(0).fillna(0).astype(int))


if __name__ == "__main__":
    main()
