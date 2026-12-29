using System.Text.Json;
using WoundAI.Api.Data;
using WoundAI.Core;

namespace WoundAI.Api.Services;

public static class Mapper
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static DateTime Utc(DateTime d) => DateTime.SpecifyKind(d, DateTimeKind.Utc);

    public static EntryDto ToDto(WoundEntry e)
    {
        var level = (TriageLevel)e.TriageLevel;
        var quality = e.QualityJson is null ? null : JsonSerializer.Deserialize<QualityDto>(e.QualityJson, Json);
        return new EntryDto(
            e.Id, e.CaseId, Utc(e.CreatedAt), e.Label, e.Confidence, e.IsConfident, e.LikelyNotAWound,
            level.ToString(), e.TriageHeadline,
            JsonSerializer.Deserialize<List<string>>(e.ReasonsJson, Json) ?? new(),
            e.NeedsRetake,
            JsonSerializer.Deserialize<List<ClassScoreDto>>(e.TopKJson, Json) ?? new(),
            e.AreaCm2, e.Width, e.Height, e.HasHeatmap, quality,
            FirstAidGuide.For(e.IsConfident ? e.Label : null, level).Select(s => new FirstAidStepDto(s.Title, s.Detail, s.TimerSeconds)).ToList(),
            e.PainScore, e.Note, e.DressingChanged);
    }

    public static TrendResult TrendFor(IEnumerable<WoundEntry> entries) =>
        TrendAnalyzer.Analyze(entries.Where(x => x.AreaCm2.HasValue).Select(x => (Utc(x.CreatedAt), x.AreaCm2!.Value)));

    public static TrendDto ToDto(TrendResult t) =>
        new(t.Trend.ToString(), t.Message, t.ChangeSinceFirstPct, t.ChangeSincePreviousPct, t.DaysTracked);

    public static CaseSummaryDto ToSummary(WoundCase c)
    {
        var latest = c.Entries.OrderByDescending(e => e.CreatedAt).FirstOrDefault();
        var trend = TrendFor(c.Entries);
        CheckInAdvice? next = latest is null ? null
            : CheckInSchedule.Next(Utc(latest.CreatedAt), (TriageLevel)latest.TriageLevel, trend.Trend, DateTime.UtcNow);
        return new CaseSummaryDto(c.Id, c.Title, c.BodyLocation, Utc(c.CreatedAt), c.Entries.Count,
            latest?.Label, latest is null ? null : ((TriageLevel)latest.TriageLevel).ToString(),
            latest is null ? null : Utc(latest.CreatedAt), trend.Trend.ToString(),
            next?.Message, next?.IsDue ?? false, latest?.Id,
            c.Entries.Where(e => e.AreaCm2.HasValue).OrderBy(e => e.CreatedAt).Select(e => e.AreaCm2!.Value).TakeLast(8).ToList());
    }

    public static CaseDetailDto ToDetail(WoundCase c) =>
        new(c.Id, c.Title, c.BodyLocation, Utc(c.CreatedAt),
            c.Entries.OrderBy(e => e.CreatedAt).Select(e => ToDto(e)).ToList(), ToDto(TrendFor(c.Entries)),
            DiaryAlerts.Evaluate(c.Entries.Select(e => (Utc(e.CreatedAt), e.PainScore))));

    public static CaseContext BuildContext(WoundCase c)
    {
        var latest = c.Entries.OrderByDescending(e => e.CreatedAt).FirstOrDefault();
        var trend = TrendFor(c.Entries);
        if (latest is null) return new CaseContext(null, null, null, Array.Empty<string>(), null, null, 0);
        return new CaseContext(
            latest.IsConfident ? latest.Label : null, latest.Confidence, (TriageLevel)latest.TriageLevel,
            JsonSerializer.Deserialize<List<string>>(latest.ReasonsJson, Json) ?? new(),
            trend.Trend == HealingTrend.Insufficient ? null : trend.Message,
            c.Entries.Where(e => e.AreaCm2.HasValue).OrderByDescending(e => e.CreatedAt).Select(e => e.AreaCm2).FirstOrDefault(),
            trend.DaysTracked, latest.PainScore);
    }
}
