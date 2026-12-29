using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace WoundAI.Api.Services;

public interface ISegmenter
{
    bool IsReady { get; }
    bool IsDemo { get; }
    string? LoadError { get; }
    /// <summary>Returns a wound mask at the model's resolution (Width x Height). The image was resized, not cropped, so scaling back is linear.</summary>
    (bool[] Mask, int Width, int Height) Segment(byte[] imageBytes);
}

public sealed class SegmenterMeta
{
    [JsonPropertyName("input_size")] public int InputSize { get; set; } = 320;
    [JsonPropertyName("mean")] public float[] Mean { get; set; } = [0.485f, 0.456f, 0.406f];
    [JsonPropertyName("std")] public float[] Std { get; set; } = [0.229f, 0.224f, 0.225f];
    [JsonPropertyName("threshold")] public float Threshold { get; set; } = 0.5f;
}

/// <summary>Wound segmentation exported by training/src/export_segmenter_onnx.py. Optional: the app works without it.</summary>
public sealed class OnnxSegmenter : ISegmenter, IDisposable
{
    private readonly InferenceSession? _session;
    private readonly SegmenterMeta? _meta;

    public bool IsReady => _session is not null && _meta is not null;
    public bool IsDemo => false;
    public string? LoadError { get; }

    public OnnxSegmenter(IConfiguration cfg, IHostEnvironment env, ILogger<OnnxSegmenter> log)
    {
        string Resolve(string? p, string fallback) { p ??= fallback; return Path.IsPathRooted(p) ? p : Path.Combine(env.ContentRootPath, p); }
        var modelPath = Resolve(cfg["Segmenter:Path"], "model/wound_segmenter.onnx");
        var metaPath = Resolve(cfg["Segmenter:MetaPath"], "model/segmenter_meta.json");
        try
        {
            if (!File.Exists(modelPath) || !File.Exists(metaPath))
                throw new FileNotFoundException($"Segmentation model not found at {modelPath}. Automatic outlining is disabled.");
            _meta = JsonSerializer.Deserialize<SegmenterMeta>(File.ReadAllText(metaPath)) ?? throw new InvalidDataException("Bad segmenter_meta.json");
            _session = new InferenceSession(modelPath);
            log.LogInformation("Segmentation model loaded");
        }
        catch (Exception ex)
        {
            LoadError = ex.Message;
            log.LogWarning("Segmenter not loaded: {Message}", ex.Message);
        }
    }

    public (bool[] Mask, int Width, int Height) Segment(byte[] imageBytes)
    {
        if (_session is null || _meta is null) throw new ModelUnavailableException(LoadError ?? "Segmenter not loaded.");
        int s = _meta.InputSize;

        using var img = Image.Load<Rgb24>(imageBytes);
        img.Mutate(x => x.AutoOrient().Resize(s, s, KnownResamplers.Triangle));

        var tensor = new DenseTensor<float>(new[] { 1, 3, s, s });
        img.ProcessPixelRows(acc =>
        {
            for (int y = 0; y < s; y++)
            {
                var row = acc.GetRowSpan(y);
                for (int x = 0; x < s; x++)
                {
                    tensor[0, 0, y, x] = (row[x].R / 255f - _meta.Mean[0]) / _meta.Std[0];
                    tensor[0, 1, y, x] = (row[x].G / 255f - _meta.Mean[1]) / _meta.Std[1];
                    tensor[0, 2, y, x] = (row[x].B / 255f - _meta.Mean[2]) / _meta.Std[2];
                }
            }
        });

        using var results = _session.Run(new[] { NamedOnnxValue.CreateFromTensor("input", tensor) });
        var probs = results.First().AsEnumerable<float>().ToArray();   // 1 x 1 x s x s, already sigmoid
        var mask = new bool[s * s];
        for (int i = 0; i < mask.Length && i < probs.Length; i++) mask[i] = probs[i] >= _meta.Threshold;
        return (mask, s, s);
    }

    public void Dispose() => _session?.Dispose();
}

/// <summary>DEVELOPMENT ONLY. Draws a fake oval so the outline and measuring flow can be tried without a trained model.</summary>
public sealed class DemoSegmenter : ISegmenter
{
    public bool IsReady => true;
    public bool IsDemo => true;
    public string? LoadError => null;

    public (bool[] Mask, int Width, int Height) Segment(byte[] imageBytes)
    {
        const int s = 128;
        var h = SHA256.HashData(imageBytes);
        double cx = s * (0.42 + h[0] % 16 / 100.0), cy = s * (0.42 + h[1] % 16 / 100.0);
        double rx = s * (0.16 + h[2] % 10 / 100.0), ry = s * (0.12 + h[3] % 10 / 100.0);
        var mask = new bool[s * s];
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                double dx = (x - cx) / rx, dy = (y - cy) / ry;
                mask[y * s + x] = dx * dx + dy * dy <= 1.0;
            }
        return (mask, s, s);
    }
}
