namespace WoundAI.Mobile.Models;

public record AuthResponse(string Token, string Email, string? DisplayName);

public record CaseSummary(Guid Id, string Title, string? BodyLocation, DateTime CreatedAt, int EntryCount,
    string? LatestLabel, string? LatestTriage, DateTime? LatestAt, string Trend,
    string? NextCheckText = null, bool CheckDue = false)
{
    public string Subtitle => $"{EntryCount} check{(EntryCount == 1 ? "" : "s")} · {Pretty.Label(LatestLabel) ?? "no analysis yet"}";
    public string Badge => LatestTriage switch { "Emergency" => "🔴 Emergency", "SeeDoctor" => "🟠 See a doctor", "HomeCare" => "🟢 Home care", _ => "" };
    public string TrendText => Trend switch { "Improving" => "📉 Improving", "Worsening" => "📈 Growing", "Stalled" => "⏸ Not healing", "Stable" => "➖ Stable", _ => "" };
    public Color BadgeColor => LatestTriage switch { "Emergency" => Color.FromArgb("#C62828"), "SeeDoctor" => Color.FromArgb("#E65100"), _ => Color.FromArgb("#2E7D32") };
    public Color NextCheckColor => CheckDue ? Color.FromArgb("#E65100") : Color.FromArgb("#7A8A93");
    public bool NeedsAttention => LatestTriage is "Emergency" or "SeeDoctor" || Trend is "Worsening" or "Stalled";
}

public record ClassScoreDto(string Label, float Probability)
{
    public string Name => Pretty.Label(Label) ?? "";
    public string Percent => $"{Probability:P0}";
    public double Fraction => Math.Clamp(Probability, 0f, 1f);
}
public record QualityDto(double Sharpness, double Brightness, bool IsAcceptable, List<string> Tips);
public record FirstAidStepDto(string Title, string Detail, int? TimerSeconds);

public record EntryDto(Guid Id, Guid CaseId, DateTime CreatedAt, string? Label, float Confidence, bool IsConfident,
    bool LikelyNotAWound, string TriageLevel, string TriageHeadline, List<string> Reasons, bool NeedsRetake,
    List<ClassScoreDto> TopK, double? AreaCm2, int Width, int Height, bool HasHeatmap, QualityDto? Quality,
    List<FirstAidStepDto> FirstAid, int? PainScore = null, string? Note = null, bool DressingChanged = false)
{
    public string TimelineTitle => $"{CreatedAt.ToLocalTime():MMM d, h:mm tt}";
    public string TimelineSubtitle => $"{(IsConfident ? Pretty.Label(Label) : "Unsure")} · {TriageHeadline}" + (AreaCm2 is double a ? $" · {a:0.##} cm²" : "");
    public string DiaryText => string.Join("  ·  ", new[]
    {
        PainScore is int p ? $"Pain {p}/10" : null,
        DressingChanged ? "Dressing changed" : null,
        string.IsNullOrWhiteSpace(Note) ? null : Note,
    }.Where(x => x is not null));
    public bool HasDiary => DiaryText.Length > 0;
}

public record TrendDto(string Trend, string Message, double? ChangeSinceFirstPct, double? ChangeSincePreviousPct, int DaysTracked);
public record CaseDetail(Guid Id, string Title, string? BodyLocation, DateTime CreatedAt, List<EntryDto> Entries, TrendDto Trend, List<string>? Alerts = null);
public record AutoOutlineDto(bool Available, bool Demo, string? Message, List<double[]> Polygon, int AreaPixels);

public record ChatMessageDto(string Role, string Content, DateTime CreatedAt)
{
    public bool IsUser => Role == "user";
    public LayoutOptions Align => IsUser ? LayoutOptions.End : LayoutOptions.Start;
    public Color Bubble => IsUser ? Color.FromArgb("#CFE3FF") : Color.FromArgb("#ECECEC");
}
public record ChatReply(string Reply);

public static class Pretty
{
    public static string? Label(string? l) => l?.Replace('_', ' ');
}
