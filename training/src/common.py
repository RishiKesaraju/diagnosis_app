"""Shared config, transforms, dataset and model builder."""
import json
from pathlib import Path

import pandas as pd
import torch
import torch.nn as nn
from PIL import Image, ImageOps
from torch.utils.data import Dataset
from torchvision import models, transforms as T

IMAGENET_MEAN = [0.485, 0.456, 0.406]
IMAGENET_STD = [0.229, 0.224, 0.225]
IMG_SIZE = 256
ROOT = Path(__file__).resolve().parent.parent
DATA_DIR = ROOT / "data"
ART_DIR = ROOT / "artifacts"


def train_tf(size=IMG_SIZE):
    return T.Compose([
        T.RandomResizedCrop(size, scale=(0.7, 1.0), ratio=(0.85, 1.18)),
        T.RandomHorizontalFlip(),
        T.RandomVerticalFlip(),
        T.RandomRotation(25),
        T.ColorJitter(brightness=0.3, contrast=0.3, saturation=0.2, hue=0.02),
        T.ToTensor(),
        T.Normalize(IMAGENET_MEAN, IMAGENET_STD),
    ])


def eval_tf(size=IMG_SIZE):
    # Plain resize (no crop) so the C# side can reproduce it exactly.
    return T.Compose([
        T.Resize((size, size), interpolation=T.InterpolationMode.BILINEAR),
        T.ToTensor(),
        T.Normalize(IMAGENET_MEAN, IMAGENET_STD),
    ])


class WoundDataset(Dataset):
    def __init__(self, df: pd.DataFrame, class_to_idx: dict, tf):
        self.paths = df["path"].tolist()
        self.targets = [class_to_idx[l] for l in df["label"]]
        self.tf = tf

    def __len__(self):
        return len(self.paths)

    def __getitem__(self, i):
        img = ImageOps.exif_transpose(Image.open(DATA_DIR / self.paths[i])).convert("RGB")  # phone photos carry rotation in EXIF
        return self.tf(img), self.targets[i]


def load_splits():
    df = pd.read_csv(ROOT / "splits.csv")
    classes = sorted(df["label"].unique())
    return df, classes, {c: i for i, c in enumerate(classes)}


def build_model(arch: str, num_classes: int, pretrained: bool = True) -> nn.Module:
    model = models.get_model(arch, weights="DEFAULT" if pretrained else None)
    # Replace the last Linear layer of the classifier head, whatever the arch.
    head = model.classifier
    for i in range(len(head) - 1, -1, -1):
        if isinstance(head[i], nn.Linear):
            head[i] = nn.Linear(head[i].in_features, num_classes)
            break
    return model


def freeze_backbone(model: nn.Module, frozen: bool):
    for p in model.features.parameters():
        p.requires_grad = not frozen


def save_json(obj, path):
    Path(path).write_text(json.dumps(obj, indent=2), encoding="utf-8")


def pick_device():
    if torch.cuda.is_available():
        return torch.device("cuda")
    if getattr(torch.backends, "mps", None) and torch.backends.mps.is_available():
        return torch.device("mps")
    return torch.device("cpu")
