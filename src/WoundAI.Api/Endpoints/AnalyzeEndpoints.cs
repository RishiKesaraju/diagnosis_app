using System.Text.Json;
using WoundAI.Api.Services;
using WoundAI.Core;

namespace WoundAI.Api.Endpoints;

public static class AnalyzeEndpoints
{
    public const long MaxUploadBytes = 10 * 1024 * 1024;

    public static Symptoms ParseSymptoms(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new Symptoms();
        try { return JsonSerializer.Deserialize<Symptoms>(json, Mapper.Json) ?? new Symptoms(); }
        catch (JsonException) { return new Symptoms(); }
    }

    public static async Task<byte[]?> ReadImageAsync(IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length == 0 || file.Length > MaxUploadBytes) return null;
        using var ms = new MemoryStream();
        await file.CopyToAsync(ms, ct);
        return ms.ToArray();
    }

    public static void MapAnalyze(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/health", (IWoundModel model, ISegmenter seg, ILlmClient llm, IHostEnvironment env) =>
            Results.Ok(new { status = "ok", modelReady = model.IsReady, demo = model.IsDemo, modelError = env.IsDevelopment() ? model.LoadError : null, labels = model.Labels,
                             segmenterReady = seg.IsReady, segmenterDemo = seg.IsDemo, llm = llm.Name }));

        // Quick check: nothing is stored, no account needed.
        app.MapPost("/api/analyze", async (HttpRequest req, AnalysisService analysis, ImageStore store, CancellationToken ct) =>
        {
            if (!req.HasFormContentType) return Results.BadRequest(new { error = "Send a multipart form with an 'image' file." });
            var form = await req.ReadFormAsync(ct);
            var raw = await ReadImageAsync(form.Files["image"], ct);
            if (raw is null) return Results.BadRequest(new { error = "Attach a photo (max 10 MB) as 'image'." });

            ImageStore.Prepared prep;
            try { prep = store.Prepare(raw); } catch (ArgumentException ex) { return Results.BadRequest(new { error = ex.Message }); }

            AnalysisResult r;
            try { r = analysis.Analyze(prep.Jpeg, ParseSymptoms(form["symptoms"]), form["heatmap"] == "true"); }
            catch (ModelUnavailableException ex) { return Results.Json(new { error = ex.Message }, statusCode: 503); }

            return Results.Ok(new AnalysisDto(
                r.Prediction.IsConfident ? r.Prediction.Label : null, r.Prediction.Confidence, r.Prediction.IsConfident,
                r.Prediction.LikelyNotAWound, r.Triage.Level.ToString(), r.Triage.Headline, r.Triage.Reasons, r.Triage.NeedsRetake,
                r.Prediction.TopK.Select(t => new ClassScoreDto(t.Label, t.Probability)).ToList(),
                new QualityDto(r.Quality.Sharpness, r.Quality.Brightness, r.Quality.IsAcceptable, r.Quality.Tips),
                r.FirstAid.Select(s => new FirstAidStepDto(s.Title, s.Detail, s.TimerSeconds)).ToList(),
                r.Heatmap is null ? null : Convert.ToBase64String(r.Heatmap)));
        }).RequireRateLimiting("analyze");
    }
}
