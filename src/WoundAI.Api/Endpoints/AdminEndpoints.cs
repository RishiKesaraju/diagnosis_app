using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using WoundAI.Api.Data;
using WoundAI.Api.Services;

namespace WoundAI.Api.Endpoints;

/// <summary>Model monitoring + review queue. Disabled unless Admin:Key is set. Send it as the X-Admin-Key header.</summary>
public static class AdminEndpoints
{
    private static bool IsAdmin(HttpRequest req, IConfiguration cfg)
    {
        var key = cfg["Admin:Key"];
        if (string.IsNullOrEmpty(key)) return false;
        var given = req.Headers["X-Admin-Key"].ToString();
        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(given), Encoding.UTF8.GetBytes(key));
    }

    public static void MapAdmin(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/admin");

        g.MapGet("/stats", async (HttpRequest req, IConfiguration cfg, AppDb db) =>
        {
            if (!IsAdmin(req, cfg)) return Results.NotFound();
            var rows = await db.Entries.Select(e => new { e.Label, e.Confidence, e.IsConfident, e.TriageLevel, e.CreatedAt }).ToListAsync();
            var fb = await db.Feedback.Select(f => new { f.CorrectLabel, f.WasHelpful, Label = f.Entry!.Label }).ToListAsync();
            var week = DateTime.UtcNow.AddDays(-7);
            return Results.Ok(new
            {
                users = await db.Users.CountAsync(),
                cases = await db.Cases.CountAsync(),
                entries = rows.Count,
                entriesLast7Days = rows.Count(r => r.CreatedAt >= week),
                notConfidentPct = rows.Count == 0 ? 0 : Math.Round(100.0 * rows.Count(r => !r.IsConfident) / rows.Count, 1),
                avgConfidence = rows.Count == 0 ? 0 : Math.Round(rows.Average(r => (double)r.Confidence), 3),
                byLabel = rows.GroupBy(r => r.Label ?? "unsure").ToDictionary(x => x.Key, x => x.Count()),
                byTriage = rows.GroupBy(r => r.TriageLevel).ToDictionary(x => x.Key.ToString(), x => x.Count()),
                feedback = fb.Count,
                feedbackDisagreementPct = fb.Count(f => f.CorrectLabel != null) == 0 ? 0 :
                    Math.Round(100.0 * fb.Count(f => f.CorrectLabel != null && f.CorrectLabel != f.Label) / fb.Count(f => f.CorrectLabel != null), 1),
            });
        });

        // Predictions users flagged as wrong, or consented photos, for relabeling and retraining.
        g.MapGet("/review-queue", async (HttpRequest req, IConfiguration cfg, AppDb db) =>
        {
            if (!IsAdmin(req, cfg)) return Results.NotFound();
            var q = await db.Feedback
                .Where(f => f.ConsentToTrain && (f.CorrectLabel != null || !f.Entry!.IsConfident))
                .OrderByDescending(f => f.CreatedAt).Take(200)
                .Select(f => new { f.Id, f.EntryId, predicted = f.Entry!.Label, confidence = f.Entry!.Confidence, f.CorrectLabel, f.CreatedAt })
                .ToListAsync();
            return Results.Ok(q);
        });

        // Only photos whose owner consented to training can be downloaded.
        g.MapGet("/entries/{id:guid}/image", async (Guid id, HttpRequest req, IConfiguration cfg, AppDb db, ImageStore store) =>
        {
            if (!IsAdmin(req, cfg)) return Results.NotFound();
            var e = await db.Entries.FirstOrDefaultAsync(x => x.Id == id && db.Feedback.Any(f => f.EntryId == id && f.ConsentToTrain));
            if (e is null) return Results.NotFound();
            var p = store.FullPath(e.ImageFile);
            return File.Exists(p) ? Results.File(p, "image/jpeg") : Results.NotFound();
        });
    }
}
