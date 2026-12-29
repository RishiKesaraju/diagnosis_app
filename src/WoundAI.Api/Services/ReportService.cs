using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using System.Text.Json;
using WoundAI.Api.Data;
using WoundAI.Core;

namespace WoundAI.Api.Services;

public sealed class ReportService(ImageStore store)
{
    public byte[] Build(WoundCase wc)
    {
        QuestPDF.Settings.License = LicenseType.Community;   // free for individuals / small orgs; check QuestPDF's terms for your use
        var entries = wc.Entries.OrderBy(e => e.CreatedAt).ToList();
        var trend = Mapper.TrendFor(entries);

        return Document.Create(doc => doc.Page(page =>
        {
            page.Margin(36);
            page.DefaultTextStyle(t => t.FontSize(10));
            page.Header().Column(h =>
            {
                h.Item().Text("Wound progress report").FontSize(20).Bold();
                h.Item().Text($"{wc.Title}{(string.IsNullOrWhiteSpace(wc.BodyLocation) ? "" : " · " + wc.BodyLocation)}").FontSize(12);
                h.Item().Text($"Generated {DateTime.UtcNow:yyyy-MM-dd} UTC").FontColor(Colors.Grey.Darken1);
            });
            page.Content().PaddingVertical(12).Column(col =>
            {
                col.Spacing(10);
                col.Item().Text($"Trend: {trend.Trend}. {trend.Message}").Bold();
                foreach (var e in entries)
                {
                    var reasons = JsonSerializer.Deserialize<List<string>>(e.ReasonsJson, Mapper.Json) ?? new();
                    var path = store.FullPath(e.ImageFile);
                    col.Item().Border(1).BorderColor(Colors.Grey.Lighten1).Padding(8).Row(row =>
                    {
                        if (File.Exists(path)) row.ConstantItem(120).Height(120).Image(File.ReadAllBytes(path)).FitArea();
                        row.RelativeItem().PaddingLeft(10).Column(c =>
                        {
                            c.Item().Text($"{Mapper.Utc(e.CreatedAt):yyyy-MM-dd HH:mm} UTC").Bold();
                            c.Item().Text($"Photo analysis: {(e.IsConfident ? e.Label : "unsure")} ({e.Confidence:P0})");
                            c.Item().Text($"Triage: {(TriageLevel)e.TriageLevel}. {e.TriageHeadline}");
                            if (e.AreaCm2 is double a) c.Item().Text($"Measured area: {a:0.##} cm²");
                            if (e.PainScore is int pain) c.Item().Text($"Pain: {pain}/10");
                            if (e.DressingChanged) c.Item().Text("Dressing changed");
                            if (!string.IsNullOrWhiteSpace(e.Note)) c.Item().Text($"Note: {e.Note}");
                            foreach (var r in reasons.Take(4)) c.Item().Text("• " + r).FontSize(9);
                        });
                    });
                }
            });
            page.Footer().Text("Informational only. Not a medical diagnosis. Automated photo classification can be wrong.")
                .FontSize(8).FontColor(Colors.Grey.Darken1);
        })).GeneratePdf();
    }
}
