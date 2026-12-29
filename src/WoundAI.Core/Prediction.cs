namespace WoundAI.Core;

public sealed record ClassScore(string Label, float Probability);

public sealed record Prediction(
    string Label, float Confidence, IReadOnlyList<ClassScore> TopK,
    bool IsConfident, bool IsAmbiguous, bool LikelyNotAWound, float NormalizedEntropy);

/// <summary>
/// Turns raw probabilities into a decision. The OOD check is a heuristic (flat distribution).
/// A proper "not a wound" class is better once you have that data.
/// </summary>
public static class PredictionInterpreter
{
    public static Prediction Interpret(float[] probs, IReadOnlyList<string> labels,
        float minConfidence = 0.60f, float minMargin = 0.15f, float maxEntropy = 0.85f, int topK = 3)
    {
        if (probs.Length == 0 || probs.Length != labels.Count)
            throw new ArgumentException("probs and labels must be the same non-zero length");

        var ranked = probs.Select((p, i) => new ClassScore(labels[i], p))
                          .OrderByDescending(c => c.Probability).ToList();
        var top = ranked[0];
        float margin = ranked.Count > 1 ? top.Probability - ranked[1].Probability : 1f;

        double h = 0;
        foreach (var p in probs) if (p > 0) h -= p * Math.Log(p);
        float normEntropy = probs.Length > 1 ? (float)(h / Math.Log(probs.Length)) : 0f;

        bool ambiguous = margin < minMargin;
        bool notWound = normEntropy > maxEntropy;
        bool confident = top.Probability >= minConfidence && !ambiguous && !notWound;
        return new Prediction(top.Label, top.Probability, ranked.Take(topK).ToList(),
                              confident, ambiguous, notWound, normEntropy);
    }
}
