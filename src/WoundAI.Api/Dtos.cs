namespace WoundAI.Api;

public sealed record RegisterRequest(string? Email, string? Password, string? DisplayName);
public sealed record LoginRequest(string? Email, string? Password);
public sealed record AuthResponse(string Token, string Email, string? DisplayName);
public sealed record CreateCaseRequest(string? Title, string? BodyLocation);

public sealed record ClassScoreDto(string Label, float Probability);
public sealed record QualityDto(double Sharpness, double Brightness, bool IsAcceptable, IReadOnlyList<string> Tips);
public sealed record FirstAidStepDto(string Title, string Detail, int? TimerSeconds);

public sealed record EntryDto(
    Guid Id, Guid CaseId, DateTime CreatedAt, string? Label, float Confidence, bool IsConfident, bool LikelyNotAWound,
    string TriageLevel, string TriageHeadline, IReadOnlyList<string> Reasons, bool NeedsRetake,
    IReadOnlyList<ClassScoreDto> TopK, double? AreaCm2, int Width, int Height, bool HasHeatmap,
    QualityDto? Quality, IReadOnlyList<FirstAidStepDto> FirstAid,
    int? PainScore, string? Note, bool DressingChanged);

public sealed record TrendDto(string Trend, string Message, double? ChangeSinceFirstPct, double? ChangeSincePreviousPct, int DaysTracked);

public sealed record CaseSummaryDto(Guid Id, string Title, string? BodyLocation, DateTime CreatedAt, int EntryCount,
    string? LatestLabel, string? LatestTriage, DateTime? LatestAt, string Trend,
    string? NextCheckText, bool CheckDue, Guid? LatestEntryId = null, IReadOnlyList<double>? AreaHistory = null);

public sealed record CaseDetailDto(Guid Id, string Title, string? BodyLocation, DateTime CreatedAt,
    IReadOnlyList<EntryDto> Entries, TrendDto Trend, IReadOnlyList<string> Alerts);

/// <summary>Result of the anonymous, nothing-stored /api/analyze endpoint.</summary>
public sealed record AnalysisDto(
    string? Label, float Confidence, bool IsConfident, bool LikelyNotAWound,
    string TriageLevel, string TriageHeadline, IReadOnlyList<string> Reasons, bool NeedsRetake,
    IReadOnlyList<ClassScoreDto> TopK, QualityDto Quality, IReadOnlyList<FirstAidStepDto> FirstAid, string? HeatmapPngBase64);

public sealed record MeasureRequest(string? ReferenceObject, double? ReferenceMm, double ReferencePixels, double[][]? Polygon);
public sealed record ChatRequest(string? Message);
public sealed record ChatMessageDto(string Role, string Content, DateTime CreatedAt);
public sealed record ChatReplyDto(string Reply);
public sealed record FeedbackRequest(string? CorrectLabel, bool? WasHelpful, bool ConsentToTrain);

public sealed record DiaryRequest(int? Pain, string? Note, bool? DressingChanged);
public sealed record AutoOutlineDto(bool Available, bool Demo, string? Message, IReadOnlyList<double[]> Polygon, int AreaPixels);
