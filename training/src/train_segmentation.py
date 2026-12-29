"""Train a wound SEGMENTATION model (DeepLabV3 + MobileNetV3), which gives the API an automatic wound outline
and therefore an automatic area measurement.

Why segmentation: published wound-assessment systems are built around it (outline -> area -> tracked over time).
Public datasets with expert masks exist (e.g. FUSeg, Medetec). They are chronic wounds (mostly foot ulcers),
so expect to fine-tune on your own labelled photos of cuts/burns/abrasions. Check each dataset's licence, and
note that FUSeg and AZH contain many identical images, so never validate on a set that overlaps your training set.

Layout: any two folders with matching file stems, e.g.  images/0001.png  <->  masks/0001.png
Masks: any pixel > 0 is wound (works for {0,1} and {0,255} masks).

Run:
  python src/train_segmentation.py --images data_seg/train/images --masks data_seg/train/labels \
      --test-images data_med/images --test-masks data_med/labels      # second pair = EXTERNAL test set (recommended)
"""
import argparse
import random
import time
from pathlib import Path

import imagehash
import numpy as np
import torch
import torch.nn as nn
import torch.nn.functional as F
import torchvision.transforms.functional as TF
from PIL import Image, ImageOps
from torch.utils.data import DataLoader, Dataset
from torchvision import transforms as T
from torchvision.models import segmentation as seg

from common import ART_DIR, IMAGENET_MEAN, IMAGENET_STD, pick_device, save_json
from seg_metrics import summarize

EXTS = {".jpg", ".jpeg", ".png", ".bmp", ".webp"}


def pair_files(img_dir: Path, mask_dir: Path):
    masks = {p.stem: p for p in mask_dir.iterdir() if p.suffix.lower() in EXTS}
    pairs = [(p, masks[p.stem]) for p in sorted(img_dir.iterdir()) if p.suffix.lower() in EXTS and p.stem in masks]
    if not pairs:
        raise SystemExit(f"No image/mask pairs found in {img_dir} and {mask_dir} (file stems must match).")
    return pairs


def drop_near_duplicates(pairs, dist=4):
    kept, hashes, dropped = [], [], 0
    for ip, mp in pairs:
        h = imagehash.phash(Image.open(ip).convert("RGB"))
        if any(h - k <= dist for k in hashes):
            dropped += 1
            continue
        hashes.append(h); kept.append((ip, mp))
    return kept, dropped


class SegDataset(Dataset):
    def __init__(self, pairs, size, train):
        self.pairs, self.size, self.train = pairs, size, train
        self.jitter = T.ColorJitter(0.3, 0.3, 0.25, 0.02)

    def __len__(self):
        return len(self.pairs)

    def __getitem__(self, i):
        ip, mp = self.pairs[i]
        img = ImageOps.exif_transpose(Image.open(ip)).convert("RGB")
        mask = ImageOps.exif_transpose(Image.open(mp)).convert("L")
        img = img.resize((self.size, self.size), Image.BILINEAR)
        mask = mask.resize((self.size, self.size), Image.NEAREST)
        if self.train:
            if random.random() < 0.5: img, mask = TF.hflip(img), TF.hflip(mask)
            if random.random() < 0.5: img, mask = TF.vflip(img), TF.vflip(mask)
            angle = random.uniform(-25, 25)
            img = TF.rotate(img, angle, interpolation=T.InterpolationMode.BILINEAR)
            mask = TF.rotate(mask, angle, interpolation=T.InterpolationMode.NEAREST)
            img = self.jitter(img)
        x = TF.normalize(TF.to_tensor(img), IMAGENET_MEAN, IMAGENET_STD)
        y = (torch.from_numpy(np.array(mask)) > 0).float().unsqueeze(0)
        return x, y


def build_model():
    m = seg.deeplabv3_mobilenet_v3_large(weights="DEFAULT")
    m.classifier[4] = nn.Conv2d(256, 1, 1)      # 1 channel: wound / not wound
    m.aux_classifier = None
    return m


def dice_loss(logits, y, eps=1.0):
    p = torch.sigmoid(logits)
    inter = (p * y).sum((1, 2, 3))
    return 1 - ((2 * inter + eps) / (p.sum((1, 2, 3)) + y.sum((1, 2, 3)) + eps)).mean()


@torch.no_grad()
def predict_probs(model, loader, device):
    model.eval()
    probs, gts, xs = [], [], []
    for x, y in loader:
        p = torch.sigmoid(model(x.to(device))["out"]).cpu()
        probs.append(p.numpy()[:, 0]); gts.append(y.numpy()[:, 0]); xs.append(x.numpy())
    return np.concatenate(probs), np.concatenate(gts), np.concatenate(xs)


def best_threshold(probs, gts):
    best_t, best_d = 0.5, -1
    for t in np.arange(0.3, 0.75, 0.05):
        d = summarize(probs > t, gts > 0.5)["dice_mean"]
        if d > best_d: best_t, best_d = float(t), d
    return best_t, best_d


def save_samples(xs, probs, gts, thr, out_dir, n=8):
    out_dir.mkdir(parents=True, exist_ok=True)
    mean, std = np.array(IMAGENET_MEAN)[:, None, None], np.array(IMAGENET_STD)[:, None, None]
    for i in range(min(n, len(xs))):
        img = np.clip((xs[i] * std + mean).transpose(1, 2, 0) * 255, 0, 255).astype(np.uint8)
        gt = np.repeat((gts[i] > 0.5)[..., None] * 255, 3, 2).astype(np.uint8)
        pr = np.repeat((probs[i] > thr)[..., None] * 255, 3, 2).astype(np.uint8)
        Image.fromarray(np.concatenate([img, gt, pr], axis=1)).save(out_dir / f"sample_{i:02d}.png")   # image | truth | prediction


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--images", required=True); ap.add_argument("--masks", required=True)
    ap.add_argument("--test-images"); ap.add_argument("--test-masks")
    ap.add_argument("--size", type=int, default=320)
    ap.add_argument("--epochs", type=int, default=40)
    ap.add_argument("--batch", type=int, default=8)
    ap.add_argument("--lr", type=float, default=2e-4)
    ap.add_argument("--patience", type=int, default=8)
    args = ap.parse_args()

    random.seed(42); torch.manual_seed(42)
    ART_DIR.mkdir(exist_ok=True)
    device = pick_device()

    pairs, dropped = drop_near_duplicates(pair_files(Path(args.images), Path(args.masks)))
    random.shuffle(pairs)
    n_val = max(1, int(0.12 * len(pairs)))
    n_test = 0 if args.test_images else max(1, int(0.12 * len(pairs)))
    val, test_int, train = pairs[:n_val], pairs[n_val:n_val + n_test], pairs[n_val + n_test:]
    print(f"device {device} | near-duplicates dropped {dropped} | train {len(train)} val {len(val)} internal-test {len(test_int)}")

    mk = lambda ps, tr: DataLoader(SegDataset(ps, args.size, tr), batch_size=args.batch, shuffle=tr, num_workers=2)
    train_dl, val_dl = mk(train, True), mk(val, False)

    model = build_model().to(device)
    opt = torch.optim.AdamW(model.parameters(), lr=args.lr, weight_decay=1e-4)
    sched = torch.optim.lr_scheduler.CosineAnnealingLR(opt, T_max=args.epochs)
    bce = nn.BCEWithLogitsLoss()

    best, best_state, bad = -1.0, None, 0
    for ep in range(1, args.epochs + 1):
        model.train(); t0 = time.time(); losses = []
        for x, y in train_dl:
            x, y = x.to(device), y.to(device)
            logits = model(x)["out"]
            loss = bce(logits, y) + dice_loss(logits, y)
            opt.zero_grad(); loss.backward(); opt.step(); losses.append(loss.item())
        sched.step()
        vp, vg, _ = predict_probs(model, val_dl, device)
        vd = summarize(vp > 0.5, vg > 0.5)["dice_mean"]
        print(f"ep {ep:02d}/{args.epochs} loss {np.mean(losses):.3f} | val dice {vd:.3f} | {time.time()-t0:.0f}s")
        if vd > best:
            best, bad = vd, 0
            best_state = {k: v.detach().cpu().clone() for k, v in model.state_dict().items()}
        else:
            bad += 1
            if bad >= args.patience:
                print("early stop"); break

    model.load_state_dict(best_state); model.to(device)
    vp, vg, _ = predict_probs(model, val_dl, device)
    thr, _ = best_threshold(vp, vg)                      # threshold chosen on VAL only

    report = {"threshold": thr, "size": args.size, "near_duplicates_dropped": dropped, "val": summarize(vp > thr, vg > 0.5)}
    if test_int:
        tp, tg, tx = predict_probs(model, mk(test_int, False), device)
        report["internal_test"] = summarize(tp > thr, tg > 0.5)
        save_samples(tx, tp, tg, thr, ART_DIR / "seg_samples")
    if args.test_images:
        ext = pair_files(Path(args.test_images), Path(args.test_masks))
        ep_, eg, ex = predict_probs(model, mk(ext, False), device)
        report["external_test"] = summarize(ep_ > thr, eg > 0.5)       # the number to trust: a different source
        save_samples(ex, ep_, eg, thr, ART_DIR / "seg_samples_external")

    torch.save({"state_dict": model.cpu().state_dict(), "size": args.size, "threshold": thr}, ART_DIR / "segmenter.pt")
    save_json(report, ART_DIR / "segmentation_metrics.json")
    print(report)
    print("Look at artifacts/seg_samples*/ by eye before trusting any number.")


if __name__ == "__main__":
    main()
