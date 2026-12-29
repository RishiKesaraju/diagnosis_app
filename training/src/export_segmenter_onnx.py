"""Export the trained segmenter to ONNX for the ASP.NET Core API.
Copy artifacts/wound_segmenter.onnx and artifacts/segmenter_meta.json into src/WoundAI.Api/model/.
Run: python src/export_segmenter_onnx.py
"""
import numpy as np
import onnxruntime as ort
import torch
import torch.nn as nn

from common import ART_DIR, IMAGENET_MEAN, IMAGENET_STD, save_json
from train_segmentation import build_model


class Wrapped(nn.Module):
    def __init__(self, net):
        super().__init__()
        self.net = net

    def forward(self, x):
        return torch.sigmoid(self.net(x)["out"])          # 1 x 1 x H x W probabilities


def main():
    ck = torch.load(ART_DIR / "segmenter.pt", map_location="cpu")
    net = build_model()
    net.load_state_dict(ck["state_dict"])
    model = Wrapped(net).eval()

    s = ck["size"]
    dummy = torch.randn(1, 3, s, s)
    path = ART_DIR / "wound_segmenter.onnx"
    kwargs = dict(input_names=["input"], output_names=["mask"], opset_version=17,
                  dynamic_axes={"input": {0: "batch"}, "mask": {0: "batch"}})
    try:
        torch.onnx.export(model, dummy, str(path), dynamo=False, **kwargs)
    except TypeError:
        torch.onnx.export(model, dummy, str(path), **kwargs)

    sess = ort.InferenceSession(str(path), providers=["CPUExecutionProvider"])
    a = sess.run(None, {"input": dummy.numpy()})[0]
    b = model(dummy).detach().numpy()
    print("max abs diff torch vs onnx:", float(np.abs(a - b).max()))

    save_json({"input_size": s, "mean": IMAGENET_MEAN, "std": IMAGENET_STD, "threshold": ck["threshold"]},
              ART_DIR / "segmenter_meta.json")
    print("exported", path)


if __name__ == "__main__":
    main()
