namespace WoundAI.Core;

public enum TriageLevel { HomeCare = 0, SeeDoctor = 1, Emergency = 2 }

/// <summary>Answers the user gives next to the photo. All default to false.</summary>
public sealed record Symptoms
{
    public bool BleedingNotStopping { get; init; }       // after ~10 min of firm pressure
    public bool DeepOrGaping { get; init; }
    public bool EmbeddedObject { get; init; }
    public bool NumbnessOrCannotMove { get; init; }
    public bool SpreadingRedness { get; init; }
    public bool PusOrSwelling { get; init; }
    public bool Fever { get; init; }
    public bool DirtyOrBite { get; init; }
    public bool TetanusOverFiveYearsOrUnknown { get; init; }
    public bool LargeBurn { get; init; }                 // bigger than the person's palm
    public bool BurnOnSensitiveArea { get; init; }       // face, hands, feet, groin, over a joint
    public bool BurnBlistersOrWhite { get; init; }
    public bool HasDiabetesOrWeakImmunity { get; init; }
}

public sealed record TriageResult(TriageLevel Level, IReadOnlyList<string> Reasons, string Headline, bool NeedsRetake);

/// <summary>
/// Deterministic safety rules. These intentionally do NOT depend on the LLM, and the model's label
/// can only ever raise the level, never lower it.
/// </summary>
public static class TriageService
{
    public static TriageResult Evaluate(string? label, bool imageConfident, Symptoms s)
    {
        var found = new List<(TriageLevel Level, string Why)>();
        void Add(TriageLevel l, string why) => found.Add((l, why));
        string? lab = imageConfident ? label : null;

        // ---- Emergency ----
        if (s.BleedingNotStopping) Add(TriageLevel.Emergency, "Bleeding that doesn't stop after 10 minutes of firm pressure needs emergency care.");
        if (s.EmbeddedObject) Add(TriageLevel.Emergency, "An object stuck in a wound must be left in place and treated by emergency services.");
        if (s.NumbnessOrCannotMove) Add(TriageLevel.Emergency, "Numbness or trouble moving the area can mean nerve or tendon damage.");
        if (lab == "Stab_wound") Add(TriageLevel.Emergency, "Stab wounds can injure deeper structures even when they look small.");
        if (s.LargeBurn) Add(TriageLevel.Emergency, "A burn larger than the palm of the person's hand needs urgent care.");
        if (s.BurnOnSensitiveArea) Add(TriageLevel.Emergency, "Burns on the face, hands, feet, groin or over a joint need urgent care.");
        if (s.SpreadingRedness && s.Fever) Add(TriageLevel.Emergency, "Spreading redness with fever can be a sign of a spreading infection.");

        // ---- See a doctor ----
        if (s.DeepOrGaping) Add(TriageLevel.SeeDoctor, "Deep or gaping wounds often need stitches, ideally within a few hours.");
        if (lab == "Laceration") Add(TriageLevel.SeeDoctor, "Lacerations often need to be closed. Have it checked.");
        if (s.SpreadingRedness || s.PusOrSwelling || s.Fever) Add(TriageLevel.SeeDoctor, "Spreading redness, pus, swelling or fever are signs of infection.");
        if (s.DirtyOrBite) Add(TriageLevel.SeeDoctor, "Dirty wounds and bites carry a higher infection risk.");
        if (s.TetanusOverFiveYearsOrUnknown && (s.DirtyOrBite || lab is "Laceration" or "Stab_wound"))
            Add(TriageLevel.SeeDoctor, "A tetanus booster may be needed.");
        if (s.BurnBlistersOrWhite) Add(TriageLevel.SeeDoctor, "Blistering, white or charred burns need medical assessment.");
        if (s.HasDiabetesOrWeakImmunity && (lab == "Ingrown_nails" || s.SpreadingRedness || s.PusOrSwelling))
            Add(TriageLevel.SeeDoctor, "With diabetes or a weakened immune system, nail problems and infected wounds should be checked by a clinician.");

        var level = found.Count == 0 ? TriageLevel.HomeCare : found.Max(f => f.Level);
        var reasons = found.OrderByDescending(f => f.Level).Select(f => f.Why).Distinct().ToList();

        bool needsRetake = !imageConfident;
        if (needsRetake)
            reasons.Add("The photo analysis wasn't confident, so this advice is based only on your answers. Retake the photo in good light.");

        var headline = level switch
        {
            TriageLevel.Emergency => "Get emergency care now",
            TriageLevel.SeeDoctor => "Have this checked by a clinician",
            _ => needsRetake ? "Unsure. Retake the photo, and see a doctor if you're worried"
                             : "Likely manageable at home. Keep monitoring it",
        };
        return new TriageResult(level, reasons, headline, needsRetake);
    }
}
