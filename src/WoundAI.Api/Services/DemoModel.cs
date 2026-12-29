using System.Security.Cryptography;
using Microsoft.ML.OnnxRuntime.Tensors;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace WoundAI.Api.Services;

/// <summary>
/// DEVELOPMENT ONLY. Produces fake but stable predictions (same photo => same result) so the whole app can be
/// tried before a model is trained. It never runs in Production and only runs when no real model is installed.
/// Nothing it outputs has any medical meaning.
/// </summary>
public sealed class DemoModel : IWoundModel
{
    private static readonly string[] Classes = ["Abrasions", "Burns", "Cut", "Ingrown_nails", "Laceration", "Stab_wound"];

    public bool IsReady => true;
    public bool IsDemo => true;
    public string? LoadError => null;
    public IReadOnlyList<string> Labels => Classes;

    public (float[] Probs, byte[]? Heatmap) Predict(byte[] imageBytes, bool wantHeatmap)
    {
        var h = SHA256.HashData(imageBytes);
        int top = h[8] % Classes.Length;

        var logits = new float[Classes.Length];
        for (int i = 0; i < logits.Length; i++) logits[i] = h[i] / 255f * 2f;
        logits[top] += 3.2f;

        float max = logits.Max();
        var exp = logits.Select(l => MathF.Exp(l - max)).ToArray();
        float sum = exp.Sum();
        var probs = exp.Select(e => e / sum).ToArray();

        byte[]? heat = null;
        if (wantHeatmap)
        {
            using var img = Image.Load<Rgb24>(imageBytes);
            var cam = new DenseTensor<float>(new[] { 1, Classes.Length, 8, 8 });
            float cx = 2 + h[9] % 4, cy = 2 + h[10] % 4;
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 8; x++)
                    cam[0, top, y, x] = MathF.Exp(-((x - cx) * (x - cx) + (y - cy) * (y - cy)) / 6f);
            heat = HeatmapRenderer.Render(img, cam, top);
        }
        return (probs, heat);
    }
}
