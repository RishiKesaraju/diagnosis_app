namespace WoundAI.Core;

public static class AreaCalculator
{
    public static readonly IReadOnlyDictionary<string, double> ReferenceObjectsMm = new Dictionary<string, double>
    {
        ["us_quarter"] = 24.26, ["us_penny"] = 19.05, ["us_nickel"] = 21.21, ["us_dime"] = 17.91,
        ["eur_1"] = 23.25, ["credit_card_width"] = 85.6,
    };

    public static double PolygonAreaPx(IReadOnlyList<(double X, double Y)> pts)
    {
        if (pts.Count < 3) throw new ArgumentException("Need at least 3 points");
        double sum = 0;
        for (int i = 0; i < pts.Count; i++)
        {
            var (x1, y1) = pts[i];
            var (x2, y2) = pts[(i + 1) % pts.Count];
            sum += x1 * y2 - x2 * y1;
        }
        return Math.Abs(sum) / 2.0;
    }

    /// <summary>Area in cm². Only accurate if the reference lies in the same plane as the wound and the camera is square-on.</summary>
    public static double AreaCm2(IReadOnlyList<(double X, double Y)> polygonPx, double referencePixels, double referenceMm)
    {
        if (referencePixels <= 0 || referenceMm <= 0) throw new ArgumentException("Reference must be positive");
        double pxPerMm = referencePixels / referenceMm;
        double mm2 = PolygonAreaPx(polygonPx) / (pxPerMm * pxPerMm);
        return Math.Round(mm2 / 100.0, 2);
    }
}

public enum HealingTrend { Insufficient, Improving, Stable, Worsening, Stalled }

public sealed record TrendResult(HealingTrend Trend, string Message, double? ChangeSinceFirstPct, double? ChangeSincePreviousPct, int DaysTracked);

public static class TrendAnalyzer
{
    /// <summary>
    /// Rules, in priority order:
    ///  1. Growth since the previous measurement (&gt;15%, a noise guard for measurement error) => Worsening.
    ///  2. Four-week milestone: studies of chronic ulcers use ~50% area reduction by week 4 as the benchmark.
    ///     Below it => Stalled (get it reviewed). At/above it => Improving. This benchmark comes from chronic
    ///     (mostly neuropathic foot) ulcers; for minor injuries it is only a "have it looked at" nudge.
    ///  3. Two weeks in and no smaller than the first photo => Stalled.
    ///  4. Otherwise short-term shrink/stable.
    /// </summary>
    public static TrendResult Analyze(IEnumerable<(DateTime AtUtc, double AreaCm2)> points)
    {
        var p = points.OrderBy(x => x.AtUtc).ToList();
        if (p.Count < 2)
            return new(HealingTrend.Insufficient, "Add at least two measured photos to see a healing trend.", null, null, 0);

        var first = p[0]; var prev = p[^2]; var last = p[^1];
        int days = (int)Math.Round((last.AtUtc - first.AtUtc).TotalDays);
        static double Pct(double from, double to) => from <= 0 ? (to > 0 ? 100 : 0) : (to - from) / from * 100.0;
        double sinceFirst = Pct(first.AreaCm2, last.AreaCm2);
        double sincePrev = Pct(prev.AreaCm2, last.AreaCm2);

        if (sincePrev > 15)
            return new(HealingTrend.Worsening, "The wound area grew since the last measurement. If it keeps growing, or you see signs of infection, get it checked.", sinceFirst, sincePrev, days);

        if (days >= 28)
        {
            (DateTime AtUtc, double AreaCm2)? wk4 = p
                .Where(x => (x.AtUtc - first.AtUtc).TotalDays is >= 21 and <= 35)
                .Select(x => ((DateTime AtUtc, double AreaCm2)?)x)
                .OrderBy(x => Math.Abs((x!.Value.AtUtc - first.AtUtc).TotalDays - 28))
                .FirstOrDefault();
            var at4 = wk4 ?? last;
            double par = -Pct(first.AreaCm2, at4.AreaCm2);   // percent area reduction, positive = smaller
            if (par < 50)
                return new(HealingTrend.Stalled,
                    $"After about four weeks the wound is {Math.Max(par, 0):0}% smaller than at the start. Studies of chronic ulcers use roughly 50% by week 4 as a benchmark, and wounds below it are less likely to heal on schedule. Have it reviewed by a clinician.",
                    sinceFirst, sincePrev, days);
            return new(HealingTrend.Improving,
                $"The wound is {par:0}% smaller than at the start, which meets the common four-week benchmark (about 50%). Keep monitoring it.",
                sinceFirst, sincePrev, days);
        }

        if (days >= 14 && last.AreaCm2 >= first.AreaCm2)
            return new(HealingTrend.Stalled, "Two weeks in, the wound is no smaller than at the start. If it isn't shrinking, have it checked.", sinceFirst, sincePrev, days);

        if (sincePrev < -10 || (sinceFirst < -20 && sincePrev <= 5))
            return new(HealingTrend.Improving, "The wound is getting smaller. That's a good sign.", sinceFirst, sincePrev, days);
        return new(HealingTrend.Stable, "No major change in size so far.", sinceFirst, sincePrev, days);
    }
}
