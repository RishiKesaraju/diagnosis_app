namespace WoundAI.Api.Data;

public class User
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string? DisplayName { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<WoundCase> Cases { get; set; } = new();
}

public class WoundCase
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public User? User { get; set; }
    public string Title { get; set; } = "";
    public string? BodyLocation { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<WoundEntry> Entries { get; set; } = new();
    public List<ChatMessage> Messages { get; set; } = new();
}

public class WoundEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CaseId { get; set; }
    public WoundCase? Case { get; set; }
    public string ImageFile { get; set; } = "";          // relative path inside Storage:Path
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string? Label { get; set; }
    public float Confidence { get; set; }
    public bool IsConfident { get; set; }
    public bool LikelyNotAWound { get; set; }
    public int TriageLevel { get; set; }
    public string TriageHeadline { get; set; } = "";
    public bool NeedsRetake { get; set; }
    public string ReasonsJson { get; set; } = "[]";
    public string TopKJson { get; set; } = "[]";
    public string? QualityJson { get; set; }
    public string SymptomsJson { get; set; } = "{}";
    public double? AreaCm2 { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public bool HasHeatmap { get; set; }
    public int? PainScore { get; set; }          // 0-10, user reported
    public string? Note { get; set; }
    public bool DressingChanged { get; set; }
}

public class ChatMessage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CaseId { get; set; }
    public WoundCase? Case { get; set; }
    public string Role { get; set; } = "user";           // "user" | "assistant"
    public string Content { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>User feedback on a prediction. Used for the review queue / active learning.</summary>
public class Feedback
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid EntryId { get; set; }
    public WoundEntry? Entry { get; set; }
    public Guid UserId { get; set; }
    public string? CorrectLabel { get; set; }
    public bool? WasHelpful { get; set; }
    public bool ConsentToTrain { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
