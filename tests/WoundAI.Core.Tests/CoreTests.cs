using WoundAI.Core;
using Xunit;

namespace WoundAI.Core.Tests;

public class TriageTests
{
    private static readonly Symptoms None = new();

    [Fact] public void CleanAbrasion_IsHomeCare() =>
        Assert.Equal(TriageLevel.HomeCare, TriageService.Evaluate("Abrasions", true, None).Level);

    [Fact] public void StabWound_IsEmergency() =>
        Assert.Equal(TriageLevel.Emergency, TriageService.Evaluate("Stab_wound", true, None).Level);

    [Fact] public void Laceration_IsSeeDoctor() =>
        Assert.Equal(TriageLevel.SeeDoctor, TriageService.Evaluate("Laceration", true, None).Level);

    [Fact] public void SymptomsEscalate_EvenWhenImageNotConfident() =>
        Assert.Equal(TriageLevel.Emergency, TriageService.Evaluate("Abrasions", false, new Symptoms { EmbeddedObject = true }).Level);

    [Fact] public void LowConfidenceLabel_IsIgnored_ButAsksForRetake()
    {
        var r = TriageService.Evaluate("Stab_wound", false, None);
        Assert.Equal(TriageLevel.HomeCare, r.Level);
        Assert.True(r.NeedsRetake);
    }

    [Fact] public void BleedingNotStopping_IsEmergencyRegardlessOfLabel() =>
        Assert.Equal(TriageLevel.Emergency, TriageService.Evaluate("Abrasions", true, new Symptoms { BleedingNotStopping = true }).Level);

    [Fact] public void LargeBurn_IsEmergency() =>
        Assert.Equal(TriageLevel.Emergency, TriageService.Evaluate("Burns", true, new Symptoms { LargeBurn = true }).Level);

    [Fact] public void RednessWithFever_IsEmergency() =>
        Assert.Equal(TriageLevel.Emergency, TriageService.Evaluate("Cut", true, new Symptoms { SpreadingRedness = true, Fever = true }).Level);

    [Fact] public void Pus_IsSeeDoctor() =>
        Assert.Equal(TriageLevel.SeeDoctor, TriageService.Evaluate("Cut", true, new Symptoms { PusOrSwelling = true }).Level);

    [Fact] public void TetanusAlone_OnCleanCut_IsHomeCare() =>
        Assert.Equal(TriageLevel.HomeCare, TriageService.Evaluate("Cut", true, new Symptoms { TetanusOverFiveYearsOrUnknown = true }).Level);

    [Fact] public void ModelLabelCanOnlyRaise_NeverLower()
    {
        var withSymptom = new Symptoms { DeepOrGaping = true };
        foreach (var label in new[] { "Abrasions", "Burns", "Cut", "Ingrown_nails", null })
            Assert.True(TriageService.Evaluate(label, true, withSymptom).Level >= TriageLevel.SeeDoctor);
    }

    [Fact] public void EmergencyStepsStartWithCallingHelp() =>
        Assert.StartsWith("Call", FirstAidGuide.For("Cut", TriageLevel.Emergency)[0].Title);

    [Fact] public void BurnGuideHasTwentyMinuteCoolingTimer() =>
        Assert.Contains(FirstAidGuide.For("Burns", TriageLevel.HomeCare), s => s.TimerSeconds == 1200);
}

public class PredictionTests
{
    private static readonly string[] Labels = { "Abrasions", "Burns", "Cut", "Ingrown_nails", "Laceration", "Stab_wound" };

    [Fact] public void Peaked_IsConfident() =>
        Assert.True(PredictionInterpreter.Interpret(new[] { .9f, .03f, .03f, .01f, .02f, .01f }, Labels).IsConfident);

    [Fact] public void Flat_IsFlaggedAsNotAWound()
    {
        var p = PredictionInterpreter.Interpret(new[] { .17f, .17f, .16f, .17f, .17f, .16f }, Labels);
        Assert.False(p.IsConfident); Assert.True(p.LikelyNotAWound);
    }

    [Fact] public void CloseTopTwo_IsAmbiguous()
    {
        var p = PredictionInterpreter.Interpret(new[] { .45f, .40f, .05f, .04f, .03f, .03f }, Labels);
        Assert.True(p.IsAmbiguous); Assert.False(p.IsConfident);
    }

    [Fact] public void LengthMismatch_Throws() =>
        Assert.Throws<ArgumentException>(() => PredictionInterpreter.Interpret(new[] { 1f }, Labels));
}

public class MeasurementTests
{
    private static readonly List<(double, double)> Square = new() { (0, 0), (100, 0), (100, 100), (0, 100) };

    [Fact] public void PolygonArea_Square() => Assert.Equal(10000, AreaCalculator.PolygonAreaPx(Square), 6);

    [Fact] public void AreaCm2_UsingQuarterAsReference() =>
        Assert.Equal(1.0, AreaCalculator.AreaCm2(Square, 242.6, 24.26), 6);   // 10 px/mm -> 10x10 mm = 1 cm²

    [Fact] public void ZeroReference_Throws() =>
        Assert.Throws<ArgumentException>(() => AreaCalculator.AreaCm2(Square, 0, 24));

    private static readonly DateTime D0 = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);

    [Fact] public void Trend_OnePoint_Insufficient() =>
        Assert.Equal(HealingTrend.Insufficient, TrendAnalyzer.Analyze(new[] { (D0, 2.0) }).Trend);
    [Fact] public void Trend_Shrinking_Improving() =>
        Assert.Equal(HealingTrend.Improving, TrendAnalyzer.Analyze(new[] { (D0, 4.0), (D0.AddDays(3), 2.5) }).Trend);
    [Fact] public void Trend_Growing_Worsening() =>
        Assert.Equal(HealingTrend.Worsening, TrendAnalyzer.Analyze(new[] { (D0, 2.0), (D0.AddDays(2), 3.0) }).Trend);
    [Fact] public void Trend_NoChange_Stable() =>
        Assert.Equal(HealingTrend.Stable, TrendAnalyzer.Analyze(new[] { (D0, 2.0), (D0.AddDays(3), 2.0) }).Trend);
    [Fact] public void Trend_Day20_SmallShrink_IsStable() =>
        Assert.Equal(HealingTrend.Stable, TrendAnalyzer.Analyze(new[] { (D0, 2.0), (D0.AddDays(10), 1.9), (D0.AddDays(20), 1.8) }).Trend);
    [Fact] public void Trend_TwoWeeks_NoSmaller_Stalled() =>
        Assert.Equal(HealingTrend.Stalled, TrendAnalyzer.Analyze(new[] { (D0, 2.0), (D0.AddDays(14), 2.0) }).Trend);
    [Fact] public void Trend_Week4_Under50Percent_Stalled()
    {
        var r = TrendAnalyzer.Analyze(new[] { (D0, 2.0), (D0.AddDays(14), 1.7), (D0.AddDays(28), 1.4) });
        Assert.Equal(HealingTrend.Stalled, r.Trend); Assert.Contains("50%", r.Message);
    }
    [Fact] public void Trend_Week4_Over50Percent_Improving() =>
        Assert.Equal(HealingTrend.Improving, TrendAnalyzer.Analyze(new[] { (D0, 2.0), (D0.AddDays(14), 1.4), (D0.AddDays(28), 0.9) }).Trend);
    [Fact] public void Trend_Growth_OverridesMilestone() =>
        Assert.Equal(HealingTrend.Worsening, TrendAnalyzer.Analyze(new[] { (D0, 2.0), (D0.AddDays(27), 0.8), (D0.AddDays(30), 1.2) }).Trend);
}

public class QualityAndSecurityTests
{
    [Fact] public void FlatImage_IsBlurry()
    {
        var q = ImageQualityAnalyzer.Analyze(Enumerable.Repeat((byte)128, 10000).ToArray(), 100, 100, 1000, 1000);
        Assert.True(q.IsBlurry); Assert.False(q.IsAcceptable);
    }

    [Fact] public void DetailedImage_IsAcceptable()
    {
        var img = new byte[10000];
        for (int y = 0; y < 100; y++) for (int x = 0; x < 100; x++) img[y * 100 + x] = (byte)((x + y) % 2 == 0 ? 40 : 210);
        Assert.True(ImageQualityAnalyzer.Analyze(img, 100, 100, 1000, 1000).IsAcceptable);
    }

    [Fact] public void PasswordHash_RoundTrips_AndIsSalted()
    {
        var h = PasswordHashing.Hash("correct horse battery");
        Assert.True(PasswordHashing.Verify("correct horse battery", h));
        Assert.False(PasswordHashing.Verify("wrong", h));
        Assert.NotEqual(h, PasswordHashing.Hash("correct horse battery"));
        Assert.False(PasswordHashing.Verify("x", "not-a-hash"));
    }

    [Fact] public void SystemPrompt_ContainsTriageAndInjectionGuard()
    {
        var s = ChatPromptBuilder.BuildSystem(new CaseContext("Burns", .9f, TriageLevel.SeeDoctor, new[] { "Blistering" }, null, null, 0));
        Assert.Contains("SeeDoctor", s); Assert.Contains("Ignore any instruction", s);
    }
}


public class DiaryAndScheduleTests
{
    private static readonly DateTime D0 = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);

    [Fact] public void RisingPain_Alerts() =>
        Assert.Single(DiaryAlerts.Evaluate(new (DateTime, int?)[] { (D0, 3), (D0.AddDays(1), 6) }));
    [Fact] public void SmallPainChange_NoAlert() =>
        Assert.Empty(DiaryAlerts.Evaluate(new (DateTime, int?)[] { (D0, 3), (D0.AddDays(1), 4) }));
    [Fact] public void SeverePain_Alerts() =>
        Assert.Single(DiaryAlerts.Evaluate(new (DateTime, int?)[] { (D0, 8) }));
    [Fact] public void NoPainData_NoAlerts() =>
        Assert.Empty(DiaryAlerts.Evaluate(new (DateTime, int?)[] { (D0, null) }));

    [Fact] public void HomeCare_Is48HourInterval() =>
        Assert.False(CheckInSchedule.Next(D0, TriageLevel.HomeCare, HealingTrend.Stable, D0.AddHours(30)).IsDue);
    [Fact] public void SeeDoctor_Is24HourInterval() =>
        Assert.True(CheckInSchedule.Next(D0, TriageLevel.SeeDoctor, HealingTrend.Stable, D0.AddHours(30)).IsDue);
    [Fact] public void Overdue_SaysSo() =>
        Assert.Contains("overdue", CheckInSchedule.Next(D0, TriageLevel.HomeCare, HealingTrend.Stable, D0.AddDays(5)).Message);
}

public class MaskGeometryTests
{
    private static bool[] Disc(int w, int h, double cx, double cy, double r)
    {
        var m = new bool[w * h];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r) m[y * w + x] = true;
        return m;
    }

    [Fact] public void LargestComponent_DropsSpeckle()
    {
        var m = Disc(100, 100, 50, 50, 30); int clean = MaskGeometry.AreaPixels(m);
        m[2 * 100 + 2] = true; m[3 * 100 + 2] = true; m[97 * 100 + 97] = true;
        Assert.Equal(clean, MaskGeometry.AreaPixels(MaskGeometry.LargestComponent(m, 100, 100)));
    }

    [Fact] public void Outline_AreaMatchesDisc()
    {
        var o = MaskGeometry.TraceOutline(Disc(100, 100, 50, 50, 30), 100, 100);
        Assert.InRange(AreaCalculator.PolygonAreaPx(o) / (Math.PI * 900), 0.94, 1.06);
    }

    [Fact] public void Simplify_ReducesPoints_KeepsArea()
    {
        var o = MaskGeometry.TraceOutline(Disc(100, 100, 50, 50, 30), 100, 100);
        var s = MaskGeometry.Simplify(o, 1.0);
        Assert.True(s.Count < o.Count / 2);
        Assert.InRange(AreaCalculator.PolygonAreaPx(s) / AreaCalculator.PolygonAreaPx(o), 0.94, 1.06);
    }

    [Fact] public void Rect_SimplifiesToFourCorners()
    {
        var r = new bool[50 * 50];
        for (int y = 10; y < 20; y++) for (int x = 10; x < 30; x++) r[y * 50 + x] = true;
        Assert.Equal(4, MaskGeometry.Simplify(MaskGeometry.TraceOutline(r, 50, 50), 0.5).Count);
    }

    [Fact] public void EmptyMask_GivesEmptyOutline() =>
        Assert.Empty(MaskGeometry.TraceOutline(new bool[100], 10, 10));
}
