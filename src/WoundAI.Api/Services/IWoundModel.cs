namespace WoundAI.Api.Services;

/// <summary>What the rest of the API needs from a classifier: the real ONNX model, or the dev-only demo stand-in.</summary>
public interface IWoundModel
{
    bool IsReady { get; }
    bool IsDemo { get; }
    string? LoadError { get; }
    IReadOnlyList<string> Labels { get; }
    (float[] Probs, byte[]? Heatmap) Predict(byte[] imageBytes, bool wantHeatmap);
}
