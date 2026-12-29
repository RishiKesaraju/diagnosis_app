# Wound AI — training pipeline (VS Code)

Replaces the Colab notebook. Outputs an ONNX model for the .NET API.

## Setup
```bash
python -m venv .venv
.venv\Scripts\activate          # macOS/Linux: source .venv/bin/activate
pip install -r requirements.txt
```

## Data
Download your Drive folder `Wound_dataset` into `data/` so it looks like:
```
data/Abrasions/*.jpg
data/Burns/*.jpg
data/Cut/*.jpg
data/Ingrown_nails/*.jpg
data/Laceration/*.jpg
data/Stab_wound/*.jpg
```
(Use the ORIGINAL folders, not `Wound_Dataset_PreprocessedImages`.)

## Run
```bash
python src/prepare_data.py     # dedupe + fixed train/val/test split -> splits.csv
python src/train.py            # trains, calibrates, reports on held-out test set
python src/export_onnx.py      # -> artifacts/wound_classifier.onnx + model_meta.json
# then copy both into ../src/WoundAI.Api/model/
```
Try `--arch convnext_tiny` or `mobilenet_v3_large` and compare `artifacts/metrics.json`.

## Rules
- Never commit API keys or `data/`. Keys go in environment variables.
- Quote only numbers from `metrics.json` (test split), never validation accuracy.

## Audit your data first (2 minutes)
```bash
python src/audit_dataset.py        # class balance, photo quality, rough skin-tone mix -> artifacts/dataset_audit.csv
```
Published wound-AI work reports results across skin tones. This gives you a rough picture of your own data (it's a proxy from photo
pixels, so lighting affects it). If brown/dark skin is a tiny share, don't trust the model on those users yet.

## Train the wound outliner (segmentation)
This is what gives the app an automatic outline and area. Public mask datasets (FUSeg, Medetec, ...) are chronic wounds, mostly foot
ulcers. **Check each licence**, and expect to fine-tune on your own labelled photos of cuts, burns and abrasions (label them with a
free tool such as CVAT or Label Studio). FUSeg and AZH share many identical images, so never validate on a set that overlaps your
training data. Use a different source as the external test.

```bash
python src/train_segmentation.py \
  --images data_seg/train/images --masks data_seg/train/labels \
  --test-images data_med/images  --test-masks data_med/labels     # a DIFFERENT source = the number to trust
python src/export_segmenter_onnx.py
# copy artifacts/wound_segmenter.onnx + artifacts/segmenter_meta.json into ../src/WoundAI.Api/model/
```
Look at `artifacts/seg_samples*/` (image | truth | prediction) by eye before trusting any metric.
`segmentation_metrics.json` includes the median **area error**, which is the number that matters for measurement.
