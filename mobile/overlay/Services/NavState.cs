using WoundAI.Mobile.Models;

namespace WoundAI.Mobile.Services;

/// <summary>Tiny shared state so pages can hand data to each other without query strings.</summary>
public sealed class NavState
{
    public Guid CaseId { get; set; }
    public Guid? PreselectCaseId { get; set; }
    public EntryDto? Entry { get; set; }
}
