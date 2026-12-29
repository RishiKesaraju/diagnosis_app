namespace WoundAI.Core;

/// <summary>Heuristic cautions from the symptom diary. These are prompts to seek advice, not diagnoses.</summary>
public static class DiaryAlerts
{
    public static IReadOnlyList<string> Evaluate(IEnumerable<(DateTime AtUtc, int? Pain)> entries)
    {
        var pts = entries.Where(e => e.Pain.HasValue).OrderBy(e => e.AtUtc).Select(e => e.Pain!.Value).ToList();
        var alerts = new List<string>();
        if (pts.Count == 0) return alerts;

        int last = pts[^1];
        if (last >= 8)
            alerts.Add("You reported severe pain (8 or more out of 10). Please get medical advice.");
        else if (pts.Count >= 2 && last - pts[^2] >= 2 && last >= 5)
            alerts.Add("Your pain is going up. Increasing pain can be a sign of infection or another problem, so consider contacting a clinician.");
        return alerts;
    }
}

public sealed record CheckInAdvice(DateTime DueAtUtc, bool IsDue, string Message);

/// <summary>When to take the next photo. The intervals are simple reminders, not clinical orders.</summary>
public static class CheckInSchedule
{
    public static CheckInAdvice Next(DateTime lastCheckUtc, TriageLevel level, HealingTrend trend, DateTime nowUtc)
    {
        if (level == TriageLevel.Emergency)
            return new(nowUtc, true, "Get emergency care first");

        double hours = level == TriageLevel.SeeDoctor || trend is HealingTrend.Worsening or HealingTrend.Stalled ? 24 : 48;
        var due = lastCheckUtc.AddHours(hours);
        var delta = due - nowUtc;

        if (delta <= TimeSpan.Zero)
        {
            int overdueDays = (int)Math.Floor(-delta.TotalDays);
            return new(due, true, overdueDays >= 1 ? $"Check overdue by {overdueDays} day{(overdueDays == 1 ? "" : "s")}" : "Check due now");
        }
        string when = delta.TotalHours < 20 ? $"in {Math.Max(1, (int)Math.Round(delta.TotalHours))} h"
                    : delta.TotalHours < 36 ? "tomorrow"
                    : $"in {(int)Math.Round(delta.TotalDays)} days";
        return new(due, false, $"Next check {when}");
    }
}
