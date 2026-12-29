using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WoundAI.Api.Data;
using WoundAI.Api.Services;
using WoundAI.Core;

namespace WoundAI.Api.Endpoints;

public static class CaseEndpoints
{
    private static IResult Bad(string msg) => Results.BadRequest(new { error = msg });

    private static Task<WoundEntry?> OwnedEntry(AppDb db, Guid id, Guid uid) =>
        db.Entries.Include(e => e.Case).FirstOrDefaultAsync(e => e.Id == id && e.Case!.UserId == uid);

    public static void MapCases(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api").RequireAuthorization();

        // ---------- cases ----------
        g.MapGet("/cases", async (ClaimsPrincipal u, AppDb db) =>
        {
            var uid = u.Uid();
            var cases = await db.Cases.Where(c => c.UserId == uid).Include(c => c.Entries).ToListAsync();
            return Results.Ok(cases.Select(Mapper.ToSummary)
                .OrderByDescending(c => c.LatestAt ?? c.CreatedAt).ToList());
        });

        g.MapPost("/cases", async (CreateCaseRequest r, ClaimsPrincipal u, AppDb db) =>
        {
            var title = (r.Title ?? "").Trim();
            if (title.Length is 0 or > 80) return Bad("Give the wound a short name (up to 80 characters).");
            var c = new WoundCase { UserId = u.Uid(), Title = title, BodyLocation = r.BodyLocation?.Trim() };
            db.Cases.Add(c);
            await db.SaveChangesAsync();
            return Results.Ok(Mapper.ToSummary(c));
        });

        g.MapGet("/cases/{id:guid}", async (Guid id, ClaimsPrincipal u, AppDb db) =>
        {
            var uid = u.Uid();
            var c = await db.Cases.Include(x => x.Entries).FirstOrDefaultAsync(x => x.Id == id && x.UserId == uid);
            return c is null ? Results.NotFound() : Results.Ok(Mapper.ToDetail(c));
        });

        g.MapDelete("/cases/{id:guid}", async (Guid id, ClaimsPrincipal u, AppDb db, ImageStore store) =>
        {
            var uid = u.Uid();
            var c = await db.Cases.Include(x => x.Entries).FirstOrDefaultAsync(x => x.Id == id && x.UserId == uid);
            if (c is null) return Results.NotFound();
            foreach (var e in c.Entries) store.Delete(e.ImageFile);
            db.Cases.Remove(c);
            await db.SaveChangesAsync();
            return Results.NoContent();
        });

        // ---------- entries (a photo + analysis) ----------
        g.MapPost("/cases/{id:guid}/entries", async (Guid id, HttpRequest req, ClaimsPrincipal u, AppDb db,
            AnalysisService analysis, ImageStore store, CancellationToken ct) =>
        {
            var uid = u.Uid();
            var wc = await db.Cases.FirstOrDefaultAsync(c => c.Id == id && c.UserId == uid, ct);
            if (wc is null) return Results.NotFound();
            if (!req.HasFormContentType) return Bad("Send a multipart form with an 'image' file.");

            var form = await req.ReadFormAsync(ct);
            var raw = await AnalyzeEndpoints.ReadImageAsync(form.Files["image"], ct);
            if (raw is null) return Bad("Attach a photo (max 10 MB) as 'image'.");
            var symptoms = AnalyzeEndpoints.ParseSymptoms(form["symptoms"]);
            int? pain = int.TryParse(form["pain"].ToString(), out var pv) ? Math.Clamp(pv, 0, 10) : null;
            var note = form["note"].ToString().Trim();
            if (note.Length > 500) note = note[..500];
            bool dressingChanged = form["dressingChanged"].ToString() == "true";

            ImageStore.Prepared prep;
            try { prep = store.Prepare(raw); } catch (ArgumentException ex) { return Bad(ex.Message); }

            AnalysisResult r;
            try { r = analysis.Analyze(prep.Jpeg, symptoms, wantHeatmap: true); }
            catch (ModelUnavailableException ex) { return Results.Json(new { error = ex.Message }, statusCode: 503); }

            var rel = store.Save(uid, prep.Jpeg);
            if (r.Heatmap is not null) store.SaveSibling(rel, ".cam.png", r.Heatmap);

            var entry = new WoundEntry
            {
                CaseId = id, ImageFile = rel, Label = r.Prediction.Label, Confidence = r.Prediction.Confidence,
                IsConfident = r.Prediction.IsConfident, LikelyNotAWound = r.Prediction.LikelyNotAWound,
                TriageLevel = (int)r.Triage.Level, TriageHeadline = r.Triage.Headline, NeedsRetake = r.Triage.NeedsRetake,
                ReasonsJson = JsonSerializer.Serialize(r.Triage.Reasons, Mapper.Json),
                TopKJson = JsonSerializer.Serialize(r.Prediction.TopK.Select(t => new ClassScoreDto(t.Label, t.Probability)), Mapper.Json),
                QualityJson = JsonSerializer.Serialize(new QualityDto(r.Quality.Sharpness, r.Quality.Brightness, r.Quality.IsAcceptable, r.Quality.Tips), Mapper.Json),
                SymptomsJson = JsonSerializer.Serialize(symptoms, Mapper.Json),
                Width = prep.Width, Height = prep.Height, HasHeatmap = r.Heatmap is not null,
                PainScore = pain, Note = note.Length == 0 ? null : note, DressingChanged = dressingChanged,
            };
            db.Entries.Add(entry);
            await db.SaveChangesAsync(ct);
            return Results.Ok(Mapper.ToDto(entry));
        }).RequireRateLimiting("analyze");

        g.MapGet("/entries/{id:guid}/image", async (Guid id, ClaimsPrincipal u, AppDb db, ImageStore store) =>
        {
            var e = await OwnedEntry(db, id, u.Uid());
            if (e is null) return Results.NotFound();
            var p = store.FullPath(e.ImageFile);
            return File.Exists(p) ? Results.File(p, "image/jpeg") : Results.NotFound();
        });

        g.MapGet("/entries/{id:guid}/heatmap", async (Guid id, ClaimsPrincipal u, AppDb db, ImageStore store) =>
        {
            var e = await OwnedEntry(db, id, u.Uid());
            if (e is null || !e.HasHeatmap) return Results.NotFound();
            var p = store.FullPath(e.ImageFile + ".cam.png");
            return File.Exists(p) ? Results.File(p, "image/png") : Results.NotFound();
        });

        g.MapDelete("/entries/{id:guid}", async (Guid id, ClaimsPrincipal u, AppDb db, ImageStore store) =>
        {
            var e = await OwnedEntry(db, id, u.Uid());
            if (e is null) return Results.NotFound();
            store.Delete(e.ImageFile);
            db.Entries.Remove(e);
            await db.SaveChangesAsync();
            return Results.NoContent();
        });

        // Area from a reference object (coin) + a polygon the user traced. Coordinates are in the stored image's pixels.
        g.MapPost("/entries/{id:guid}/measure", async (Guid id, MeasureRequest r, ClaimsPrincipal u, AppDb db) =>
        {
            var e = await OwnedEntry(db, id, u.Uid());
            if (e is null) return Results.NotFound();

            double? mm = r.ReferenceMm;
            if (mm is null && r.ReferenceObject is not null && AreaCalculator.ReferenceObjectsMm.TryGetValue(r.ReferenceObject, out var known)) mm = known;
            if (mm is null) return Bad("Choose a reference object.");
            if (r.Polygon is null || r.Polygon.Length < 3 || r.Polygon.Any(p => p.Length != 2)) return Bad("Trace at least 3 points around the wound.");

            try
            {
                var pts = r.Polygon.Select(p => (p[0], p[1])).ToList();
                e.AreaCm2 = AreaCalculator.AreaCm2(pts, r.ReferencePixels, mm.Value);
            }
            catch (ArgumentException ex) { return Bad(ex.Message); }

            await db.SaveChangesAsync();
            return Results.Ok(Mapper.ToDto(e));
        });

        // Edit the diary part of an entry (pain, note, dressing) after the fact.
        g.MapPost("/entries/{id:guid}/diary", async (Guid id, DiaryRequest r, ClaimsPrincipal u, AppDb db) =>
        {
            var e = await OwnedEntry(db, id, u.Uid());
            if (e is null) return Results.NotFound();
            if (r.Pain is int p) e.PainScore = Math.Clamp(p, 0, 10);
            if (r.Note is not null) { var n = r.Note.Trim(); e.Note = n.Length == 0 ? null : (n.Length > 500 ? n[..500] : n); }
            if (r.DressingChanged is bool d) e.DressingChanged = d;
            await db.SaveChangesAsync();
            return Results.Ok(Mapper.ToDto(e));
        });

        // Suggests an outline for the wound so the user only has to adjust it. Coordinates are in the stored image's pixels.
        g.MapPost("/entries/{id:guid}/auto-outline", async (Guid id, ClaimsPrincipal u, AppDb db, ImageStore store, ISegmenter seg) =>
        {
            var e = await OwnedEntry(db, id, u.Uid());
            if (e is null) return Results.NotFound();

            var none = Array.Empty<double[]>();
            if (!seg.IsReady)
                return Results.Ok(new AutoOutlineDto(false, false, "Automatic outlining isn't set up on this server yet. Tap around the wound edge instead.", none, 0));

            var path = store.FullPath(e.ImageFile);
            if (!File.Exists(path)) return Results.NotFound();

            try
            {
                var (mask, mw, mh) = seg.Segment(await File.ReadAllBytesAsync(path));
                var outline = MaskGeometry.TraceOutline(mask, mw, mh);
                if (outline.Count < 3)
                    return Results.Ok(new AutoOutlineDto(true, seg.IsDemo, "No wound was found. Tap around the wound edge instead.", none, 0));

                var simple = MaskGeometry.Simplify(outline, Math.Max(1.0, mw / 200.0));
                if (simple.Count < 3) simple = outline;
                double sx = (double)e.Width / mw, sy = (double)e.Height / mh;
                var polygon = simple.Select(pt => new[] { (pt.X + 0.5) * sx, (pt.Y + 0.5) * sy }).ToList();
                return Results.Ok(new AutoOutlineDto(true, seg.IsDemo,
                    seg.IsDemo ? "Demo outline (simulated). Adjust or redraw it." : "Check the outline, and redraw it if it's off.",
                    polygon, MaskGeometry.AreaPixels(mask)));
            }
            catch (ModelUnavailableException ex)
            {
                return Results.Ok(new AutoOutlineDto(false, false, ex.Message, none, 0));
            }
        }).RequireRateLimiting("analyze");

        g.MapPost("/entries/{id:guid}/feedback", async (Guid id, FeedbackRequest r, ClaimsPrincipal u, AppDb db) =>
        {
            var uid = u.Uid();
            var e = await OwnedEntry(db, id, uid);
            if (e is null) return Results.NotFound();
            db.Feedback.Add(new Feedback { EntryId = id, UserId = uid, CorrectLabel = r.CorrectLabel?.Trim(), WasHelpful = r.WasHelpful, ConsentToTrain = r.ConsentToTrain });
            await db.SaveChangesAsync();
            return Results.NoContent();
        });

        // ---------- chat ----------
        g.MapGet("/cases/{id:guid}/chat", async (Guid id, ClaimsPrincipal u, AppDb db) =>
        {
            var uid = u.Uid();
            if (!await db.Cases.AnyAsync(c => c.Id == id && c.UserId == uid)) return Results.NotFound();
            var msgs = await db.Messages.Where(m => m.CaseId == id).OrderBy(m => m.CreatedAt).Take(200).ToListAsync();
            return Results.Ok(msgs.Select(m => new ChatMessageDto(m.Role, m.Content, Mapper.Utc(m.CreatedAt))));
        });

        g.MapPost("/cases/{id:guid}/chat", async (Guid id, ChatRequest r, ClaimsPrincipal u, AppDb db, ILlmClient llm, CancellationToken ct) =>
        {
            var text = (r.Message ?? "").Trim();
            if (text.Length == 0) return Bad("Type a message.");
            if (text.Length > ChatPromptBuilder.MaxUserChars) text = text[..ChatPromptBuilder.MaxUserChars];

            var uid = u.Uid();
            var wc = await db.Cases.Include(c => c.Entries).FirstOrDefaultAsync(c => c.Id == id && c.UserId == uid, ct);
            if (wc is null) return Results.NotFound();

            var recent = await db.Messages.Where(m => m.CaseId == id).OrderByDescending(m => m.CreatedAt).Take(20).ToListAsync(ct);
            var turns = recent.OrderBy(m => m.CreatedAt).Select(m => new ChatTurn(m.Role, m.Content)).ToList();
            while (turns.Count > 0 && turns[0].Role != "user") turns.RemoveAt(0);
            turns.Add(new ChatTurn("user", text));

            var ctx = Mapper.BuildContext(wc);
            var reply = await llm.ReplyAsync(ChatPromptBuilder.BuildSystem(ctx), turns, ctx, ct);

            var now = DateTime.UtcNow;
            db.Messages.Add(new ChatMessage { CaseId = id, Role = "user", Content = text, CreatedAt = now });
            db.Messages.Add(new ChatMessage { CaseId = id, Role = "assistant", Content = reply, CreatedAt = now.AddMilliseconds(1) });
            await db.SaveChangesAsync(ct);
            return Results.Ok(new ChatReplyDto(reply));
        }).RequireRateLimiting("chat");

        // ---------- report ----------
        g.MapGet("/cases/{id:guid}/report.pdf", async (Guid id, ClaimsPrincipal u, AppDb db, ReportService reports) =>
        {
            var uid = u.Uid();
            var wc = await db.Cases.Include(c => c.Entries).FirstOrDefaultAsync(c => c.Id == id && c.UserId == uid);
            if (wc is null) return Results.NotFound();
            return Results.File(reports.Build(wc), "application/pdf", $"wound-report-{DateTime.UtcNow:yyyyMMdd}.pdf");
        });
    }
}
