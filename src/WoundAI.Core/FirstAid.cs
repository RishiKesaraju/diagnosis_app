namespace WoundAI.Core;

public sealed record FirstAidStep(string Title, string Detail, int? TimerSeconds = null);

/// <summary>Conservative, widely published first-aid basics. Not a substitute for professional care.</summary>
public static class FirstAidGuide
{
    public static IReadOnlyList<FirstAidStep> For(string? label, TriageLevel level)
    {
        var steps = new List<FirstAidStep>();
        if (level == TriageLevel.Emergency)
            steps.Add(new("Call emergency services", "Call 911 (or your local emergency number) now. Stay with the person and follow the steps below while you wait."));

        steps.AddRange(label switch
        {
            "Abrasions" => new FirstAidStep[]
            {
                new("Wash your hands", "Use soap and water before touching the wound."),
                new("Rinse the scrape", "Rinse under cool running water for several minutes. Gently wash the skin around it with mild soap.", 180),
                new("Remove loose dirt", "Lift out loose debris with clean tweezers. If dirt is deeply embedded, have it checked."),
                new("Protect it", "Apply a thin layer of petroleum jelly or antibiotic ointment, then cover with a non-stick dressing."),
                new("Change daily", "Change the dressing daily or when wet or dirty. Watch for redness, warmth, pus or fever."),
            },
            "Burns" => new FirstAidStep[]
            {
                new("Stop the burning", "Move away from the heat source. Remove rings, watches and tight clothing near the burn before it swells (unless stuck to the skin)."),
                new("Cool the burn", "Hold under cool (not ice-cold) running water for 20 minutes.", 1200),
                new("Don't use home remedies", "No ice, butter, oil or toothpaste. Don't pop blisters."),
                new("Cover loosely", "Cover with a clean non-stick dressing or clean plastic wrap, loosely."),
                new("Pain relief", "Over-the-counter pain relief can help. Follow the package label."),
            },
            "Cut" => new FirstAidStep[]
            {
                new("Wash your hands", "Use soap and water if you can."),
                new("Press firmly", "Press a clean cloth directly on the cut. Don't lift it to check. Raise the area above heart level if possible.", 600),
                new("Keep pressing if it soaks through", "Add more cloth on top rather than removing the first. If bleeding continues after 10 minutes, get emergency help."),
                new("Rinse and cover", "Once bleeding stops, rinse gently with clean running water, then apply ointment and a bandage."),
                new("Watch for infection", "Redness spreading, warmth, pus or fever mean it should be checked."),
            },
            "Laceration" => new FirstAidStep[]
            {
                new("Press firmly", "Press a clean cloth directly on the wound and raise it above heart level if possible.", 600),
                new("Don't close it yourself", "Don't pinch it shut or use household glue. Cover with a clean dressing."),
                new("Get it assessed", "Deep, gaping or dirty lacerations, and any on the face or over a joint, often need stitches, ideally within a few hours."),
            },
            "Stab_wound" => new FirstAidStep[]
            {
                new("Don't remove the object", "If something is still in the wound, leave it in place."),
                new("Control bleeding", "Press firmly around the wound with clean cloths. Pad around an embedded object so it doesn't move."),
                new("Keep the person still", "Lay them down and keep them warm. Don't give food or drink."),
            },
            "Ingrown_nails" => new FirstAidStep[]
            {
                new("Warm soak", "Soak the foot or hand in warm water for 15 to 20 minutes, up to 3 times a day.", 900),
                new("Dry well", "Dry thoroughly. Wear open, comfortable shoes and avoid pressure on the toe."),
                new("Don't cut a notch", "Don't dig at the nail or cut a V shape. Trim straight across once it's healed."),
                new("When to get help", "Pus, spreading redness, or having diabetes means it should be checked by a clinician."),
            },
            _ => new FirstAidStep[]
            {
                new("Wash your hands", "Use soap and water if you can."),
                new("Control bleeding", "Press a clean cloth firmly on the wound for 10 minutes.", 600),
                new("Rinse and cover", "Once bleeding stops, rinse with clean running water and cover with a clean dressing."),
                new("Get advice if unsure", "If you're worried at any point, contact a clinician."),
            },
        });
        return steps;
    }
}
