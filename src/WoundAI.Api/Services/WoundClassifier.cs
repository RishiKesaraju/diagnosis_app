using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace WoundAI.Api.Services;

public sealed class ModelUnavailableException(string message) : Exception(message);

public sealed class ModelMeta
{
    [JsonPropertyName("input_size")] public int InputSize { get; set; } = 256;
    [JsonPropertyName("mean")] public float[] Mean { get; set; } = [0.485f, 0.456f, 0.406f];
    [JsonPropertyName("std")] public float[] Std { get; set; } = [0.229f, 0.224f, 0.225f];
    [JsonPropertyName("labels")] public List<string> Labels { get; set; } = new();
    [JsonPropertyName("temperature")] public float Temperature { get; set; } = 1f;
}

/// <summary>
/// Loads the ONNX model exported by export_onnx.py. The app still boots without it (analyze returns 503),
/// so you can develop the rest of the stack first.
/// </summary>
public sealed class WoundClassifier : IWoundModel, IDisposable
{
    private readonly InferenceSession? _session;
    private readonly ModelMeta? _meta;
    private readonly bool _hasCam;

    public string? LoadError { get; }
    public bool IsDemo => false;
    public bool IsReady => _session is not null && _meta is not null;
    public IReadOnlyList<string> Labels => _meta?.Labels ?? (IReadOnlyList<string>)Array.Empty<string>();

    public WoundClassifier(IConfiguration cfg, IHostEnvironment env, ILogger<WoundClassifier> log)
    {
        string Resolve(string? p, string fallback) { p ??= fallback; return Path.IsPathRooted(p) ? p : Path.Combine(env.ContentRootPath, p); }
        var modelPath = Resolve(cfg["Model:Path"], "model/wound_classifier.onnx");
        var metaPath = Resolve(cfg["Model:MetaPath"], "model/model_meta.json");
        try
        {
            if (!File.Exists(modelPath)) throw new FileNotFoundException($"Model not found at {modelPath}. Run export_onnx.py and copy the files into the API's model/ folder.");
            if (!File.Exists(metaPath)) throw new FileNotFoundException($"Model metadata not found at {metaPath}.");
            _meta = JsonSerializer.Deserialize<ModelMeta>(File.ReadAllText(metaPath)) ?? throw new InvalidDataException("Bad model_meta.json");
            _session = new InferenceSession(modelPath);
            _hasCam = _session.OutputMetadata.ContainsKey("cam");
            if (_session.OutputMetadata["probabilities"].Dimensions[^1] is int k && k > 0 && k != _meta.Labels.Count)
                throw new InvalidDataException($"Model has {k} outputs but metadata lists {_meta.Labels.Count} labels.");
            log.LogInformation("Model loaded ({Labels} classes, CAM: {Cam})", _meta.Labels.Count, _hasCam);
        }
        catch (Exception ex)
        {
            LoadError = ex.Message;
            log.LogError(ex, "Model failed to load. Analyze endpoints will return 503.");
        }
    }

    public (float[] Probs, byte[]? Heatmap) Predict(byte[] imageBytes, bool wantHeatmap)
    {
        if (_session is null || _meta is null) throw new ModelUnavailableException(LoadError ?? "Model not loaded.");
        int s = _meta.InputSize;

        using var original = Image.Load<Rgb24>(imageBytes);
        original.Mutate(x => x.AutoOrient());
        using var resized = original.Clone(x => x.Resize(s, s, KnownResamplers.Triangle));

        var tensor = new DenseTensor<float>(new[] { 1, 3, s, s });
        resized.ProcessPixelRows(acc =>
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
        var probs = results.First(r => r.Name == "probabilities").AsEnumerable<float>().ToArray();

        byte[]? heat = null;
        if (wantHeatmap && _hasCam)
        {
            var cam = results.First(r => r.Name == "cam").AsTensor<float>();
            int top = Array.IndexOf(probs, probs.Max());
            heat = HeatmapRenderer.Render(original, cam, top);
        }
        return (probs, heat);
    }

    public void Dispose() => _session?.Dispose();
}
