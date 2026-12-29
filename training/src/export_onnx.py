"""Export the trained model to ONNX for the ASP.NET Core API.

Outputs (copy all three into src/WoundAI.Api/model/):
  artifacts/wound_classifier.onnx   -> input "input"; outputs "probabilities" (+ "cam" for efficientnet_b0)
  artifacts/model_meta.json          -> input size, mean/std, labels, temperature
Softmax and temperature calibration are baked in, so the API gets calibrated probabilities.
"cam" = class activation maps (which regions drove each class), used for the explainability overlay.
Run:  python src/export_onnx.py
"""
import numpy as np
import onnxruntime as ort
import torch
import torch.nn as nn

from common import ART_DIR, IMAGENET_MEAN, IMAGENET_STD, build_model, save_json


class Wrapped(nn.Module):
    def __init__(self, net, temperature, with_cam):
        super().__init__()
        self.net, self.t, self.with_cam = net, temperature, with_cam

    def forward(self, x):
        if self.with_cam:
            f = self.net.features(x)                                   # B, C, h, w
            logits = self.net.classifier(torch.flatten(self.net.avgpool(f), 1))
            w = self.net.classifier[1].weight                          # K, C  (efficientnet: Dropout, Linear)
            cam = torch.einsum("bchw,kc->bkhw", f, w)                  # exact CAM: GAP -> Linear
            return torch.softmax(logits / self.t, dim=1), cam
        return (torch.softmax(self.net(x) / self.t, dim=1),)


def main():
    ck = torch.load(ART_DIR / "model.pt", map_location="cpu")
    net = build_model(ck["arch"], len(ck["classes"]), pretrained=False)
    net.load_state_dict(ck["state_dict"])
    with_cam = ck["arch"] == "efficientnet_b0"   # CAM is exact only for GAP -> Linear heads
    model = Wrapped(net, ck["temperature"], with_cam).eval()

    size = ck["size"]
    dummy = torch.randn(1, 3, size, size)
    path = ART_DIR / "wound_classifier.onnx"
    out_names = ["probabilities", "cam"] if with_cam else ["probabilities"]
    kwargs = dict(input_names=["input"], output_names=out_names, opset_version=17,
                  dynamic_axes={"input": {0: "batch"}, **{n: {0: "batch"} for n in out_names}})
    try:
        torch.onnx.export(model, dummy, str(path), dynamo=False, **kwargs)
    except TypeError:  # older torch has no `dynamo` argument
        torch.onnx.export(model, dummy, str(path), **kwargs)

    # Parity check: ONNX Runtime must match PyTorch.
    sess = ort.InferenceSession(str(path), providers=["CPUExecutionProvider"])
    onnx_out = sess.run(None, {"input": dummy.numpy()})
    torch_out = [o.detach().numpy() for o in model(dummy)]
    for name, a, b in zip(out_names, onnx_out, torch_out):
        print(f"max abs diff torch vs onnx [{name}]:", float(np.abs(a - b).max()))

    save_json({"input_size": size, "mean": IMAGENET_MEAN, "std": IMAGENET_STD,
               "layout": "NCHW, RGB, float32, EXIF-rotate -> resize (no crop) -> /255 -> normalize",
               "labels": ck["classes"], "temperature": ck["temperature"], "has_cam": with_cam},
              ART_DIR / "model_meta.json")
    print("exported", path, "| CAM:", with_cam)


if __name__ == "__main__":
    main()
