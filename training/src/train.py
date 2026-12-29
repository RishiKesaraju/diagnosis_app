"""Two-phase transfer learning + honest evaluation + temperature calibration.

Run:  python src/train.py --arch efficientnet_b0
"""
import argparse
import time

import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
import numpy as np
import torch
import torch.nn as nn
from sklearn.metrics import classification_report, confusion_matrix, f1_score
from torch.utils.data import DataLoader

from common import (ART_DIR, IMG_SIZE, WoundDataset, build_model, eval_tf,
                    freeze_backbone, load_splits, pick_device, save_json, train_tf)


def run_epoch(model, loader, device, criterion, optimizer=None):
    train = optimizer is not None
    model.train(train)
    losses, preds, targets = [], [], []
    with torch.set_grad_enabled(train):
        for x, y in loader:
            x, y = x.to(device), y.to(device)
            logits = model(x)
            loss = criterion(logits, y)
            if train:
                optimizer.zero_grad()
                loss.backward()
                optimizer.step()
            losses.append(loss.item() * len(y))
            preds += logits.argmax(1).tolist()
            targets += y.tolist()
    n = len(targets)
    return sum(losses) / n, f1_score(targets, preds, average="macro"), float(np.mean(np.array(preds) == np.array(targets)))


def fit_phase(name, model, loaders, device, criterion, epochs, lr, state, patience=6):
    params = [p for p in model.parameters() if p.requires_grad]
    opt = torch.optim.AdamW(params, lr=lr, weight_decay=1e-4)
    sched = torch.optim.lr_scheduler.CosineAnnealingLR(opt, T_max=epochs)
    bad = 0
    for ep in range(1, epochs + 1):
        t0 = time.time()
        tl, tf1, _ = run_epoch(model, loaders["train"], device, criterion, opt)
        vl, vf1, vacc = run_epoch(model, loaders["val"], device, criterion)
        sched.step()
        print(f"[{name}] ep {ep:02d}/{epochs} train loss {tl:.3f} f1 {tf1:.3f} | "
              f"val loss {vl:.3f} f1 {vf1:.3f} acc {vacc:.3f} | {time.time()-t0:.0f}s")
        if vf1 > state["best_f1"]:
            state.update(best_f1=vf1, best=({k: v.detach().cpu().clone() for k, v in model.state_dict().items()}))
            bad = 0
        else:
            bad += 1
            if bad >= patience:
                print(f"[{name}] early stop")
                break


@torch.no_grad()
def collect_logits(model, loader, device):
    model.eval()
    out, ys = [], []
    for x, y in loader:
        out.append(model(x.to(device)).cpu())
        ys += y.tolist()
    return torch.cat(out), torch.tensor(ys)


def fit_temperature(logits, y):
    """Single-parameter calibration on the VAL set (never the test set)."""
    log_t = torch.zeros(1, requires_grad=True)
    opt = torch.optim.LBFGS([log_t], lr=0.1, max_iter=100)
    nll = nn.CrossEntropyLoss()

    def closure():
        opt.zero_grad()
        loss = nll(logits / log_t.exp(), y)
        loss.backward()
        return loss
    opt.step(closure)
    return float(log_t.exp())


def ece(probs, y, bins=10):
    conf, pred = probs.max(1)
    correct = (pred == y).float()
    edges = torch.linspace(0, 1, bins + 1)
    e = 0.0
    for lo, hi in zip(edges[:-1], edges[1:]):
        m = (conf > lo) & (conf <= hi)
        if m.any():
            e += m.float().mean() * abs(correct[m].mean() - conf[m].mean())
    return float(e)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--arch", default="efficientnet_b0",
                    choices=["efficientnet_b0", "mobilenet_v3_large", "convnext_tiny"])
    ap.add_argument("--size", type=int, default=IMG_SIZE)
    ap.add_argument("--head-epochs", type=int, default=8)
    ap.add_argument("--ft-epochs", type=int, default=25)
    ap.add_argument("--batch", type=int, default=32)
    args = ap.parse_args()

    torch.manual_seed(42)
    ART_DIR.mkdir(exist_ok=True)
    device = pick_device()
    df, classes, c2i = load_splits()
    print("device:", device, "| classes:", classes)

    sets = {s: df[df["split"] == s] for s in ("train", "val", "test")}
    ds = {"train": WoundDataset(sets["train"], c2i, train_tf(args.size)),
          "val": WoundDataset(sets["val"], c2i, eval_tf(args.size)),
          "test": WoundDataset(sets["test"], c2i, eval_tf(args.size))}
    loaders = {k: DataLoader(v, batch_size=args.batch, shuffle=(k == "train"), num_workers=2)
               for k, v in ds.items()}

    counts = np.bincount(ds["train"].targets, minlength=len(classes))
    weights = torch.tensor(counts.sum() / (len(classes) * counts), dtype=torch.float32).to(device)
    criterion = nn.CrossEntropyLoss(weight=weights, label_smoothing=0.1)

    model = build_model(args.arch, len(classes)).to(device)
    state = {"best_f1": -1, "best": None}

    freeze_backbone(model, True)
    fit_phase("head", model, loaders, device, criterion, args.head_epochs, 1e-3, state)
    model.load_state_dict(state["best"])
    freeze_backbone(model, False)
    fit_phase("finetune", model, loaders, device, criterion, args.ft_epochs, 1e-4, state)
    model.load_state_dict(state["best"])
    model.to(device)

    # Calibrate on val, report on the untouched test set.
    v_logits, v_y = collect_logits(model, loaders["val"], device)
    temp = fit_temperature(v_logits, v_y)
    t_logits, t_y = collect_logits(model, loaders["test"], device)
    probs_raw, probs_cal = t_logits.softmax(1), (t_logits / temp).softmax(1)
    pred = probs_cal.argmax(1).numpy()

    report = classification_report(t_y.numpy(), pred, target_names=classes, output_dict=True, zero_division=0)
    print(classification_report(t_y.numpy(), pred, target_names=classes, zero_division=0))
    cm = confusion_matrix(t_y.numpy(), pred)

    fig, ax = plt.subplots(figsize=(7, 6))
    ax.imshow(cm, cmap="Blues")
    ax.set_xticks(range(len(classes)), classes, rotation=45, ha="right")
    ax.set_yticks(range(len(classes)), classes)
    for i in range(len(classes)):
        for j in range(len(classes)):
            ax.text(j, i, cm[i, j], ha="center", va="center")
    ax.set_xlabel("Predicted"); ax.set_ylabel("True"); ax.set_title("Test confusion matrix")
    fig.tight_layout(); fig.savefig(ART_DIR / "confusion_matrix.png", dpi=150)

    torch.save({"arch": args.arch, "state_dict": model.cpu().state_dict(), "classes": classes,
                "size": args.size, "temperature": temp}, ART_DIR / "model.pt")
    save_json(classes, ART_DIR / "labels.json")
    save_json({"arch": args.arch, "test_n": int(len(t_y)),
               "test_accuracy": float((pred == t_y.numpy()).mean()),
               "test_macro_f1": float(f1_score(t_y.numpy(), pred, average="macro")),
               "temperature": temp, "ece_before": ece(probs_raw, t_y), "ece_after": ece(probs_cal, t_y),
               "per_class": report}, ART_DIR / "metrics.json")
    print(f"\nSaved to {ART_DIR}. Test acc {float((pred == t_y.numpy()).mean()):.3f}, temperature {temp:.2f}")


if __name__ == "__main__":
    main()
