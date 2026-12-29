"""Pure-numpy segmentation metrics (no torch), so they can be unit-tested anywhere."""
import numpy as np


def dice(pred: np.ndarray, gt: np.ndarray, eps: float = 1e-7) -> float:
    pred, gt = pred.astype(bool), gt.astype(bool)
    inter = np.logical_and(pred, gt).sum()
    return float((2 * inter + eps) / (pred.sum() + gt.sum() + eps))


def iou(pred: np.ndarray, gt: np.ndarray, eps: float = 1e-7) -> float:
    pred, gt = pred.astype(bool), gt.astype(bool)
    inter = np.logical_and(pred, gt).sum()
    union = np.logical_or(pred, gt).sum()
    return float((inter + eps) / (union + eps))


def area_error_pct(pred: np.ndarray, gt: np.ndarray) -> float:
    """Relative error of the predicted wound AREA vs ground truth. This is what matters for measurement."""
    g = float(gt.astype(bool).sum())
    if g == 0:
        return float("nan")
    return abs(float(pred.astype(bool).sum()) - g) / g * 100.0


def summarize(preds, gts) -> dict:
    d = [dice(p, g) for p, g in zip(preds, gts)]
    i = [iou(p, g) for p, g in zip(preds, gts)]
    a = [x for x in (area_error_pct(p, g) for p, g in zip(preds, gts)) if not np.isnan(x)]
    return {
        "n": len(d),
        "dice_mean": float(np.mean(d)), "iou_mean": float(np.mean(i)),
        "area_error_median_pct": float(np.median(a)) if a else None,
        "area_error_p90_pct": float(np.percentile(a, 90)) if a else None,
    }
