using WoundAI.Core;

namespace WoundAI.Api.Services;

public sealed record AnalysisResult(
    ImageQuality Quality, Prediction Prediction, TriageResult Triage,
    IReadOnlyList<FirstAidStep> FirstAid, byte[]? Heatmap);

public sealed class AnalysisService(IWoundModel model, ImageQualityService quality)
{
    public bool ModelReady => model.IsReady;

    public AnalysisResult Analyze(byte[] preparedJpeg, Symptoms symptoms, bool wantHeatmap)
    {
        var q = quality.Analyze(preparedJpeg);
        var (probs, heat) = model.Predict(preparedJpeg, wantHeatmap);
        var pred = PredictionInterpreter.Interpret(probs, model.Labels);

        // A blurry/dark photo can't be trusted even if the model sounds sure.
        bool confident = pred.IsConfident && q.IsAcceptable;
        var triage = TriageService.Evaluate(pred.Label, confident, symptoms);
        var steps = FirstAidGuide.For(confident ? pred.Label : null, triage.Level);
        return new AnalysisResult(q, pred with { IsConfident = confident }, triage, steps, heat);
    }
}
