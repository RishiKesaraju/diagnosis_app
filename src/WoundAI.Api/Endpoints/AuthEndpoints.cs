using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using WoundAI.Api.Data;
using WoundAI.Api.Services;
using WoundAI.Core;

namespace WoundAI.Api.Endpoints;

public static partial class AuthEndpoints
{
    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex EmailRx();

    public static void MapAuth(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/auth").RequireRateLimiting("auth");

        g.MapPost("/register", async (RegisterRequest r, AppDb db, TokenService tokens) =>
        {
            var email = (r.Email ?? "").Trim().ToLowerInvariant();
            if (!EmailRx().IsMatch(email) || email.Length > 254) return Results.BadRequest(new { error = "Enter a valid email address." });
            if ((r.Password?.Length ?? 0) < 8) return Results.BadRequest(new { error = "Password must be at least 8 characters." });
            if (await db.Users.AnyAsync(u => u.Email == email)) return Results.Conflict(new { error = "That email is already registered." });

            var user = new User { Email = email, DisplayName = r.DisplayName?.Trim(), PasswordHash = PasswordHashing.Hash(r.Password!) };
            db.Users.Add(user);
            await db.SaveChangesAsync();
            return Results.Ok(new AuthResponse(tokens.Create(user), user.Email, user.DisplayName));
        });

        g.MapPost("/login", async (LoginRequest r, AppDb db, TokenService tokens) =>
        {
            var email = (r.Email ?? "").Trim().ToLowerInvariant();
            var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email);
            if (user is null || !PasswordHashing.Verify(r.Password ?? "", user.PasswordHash))
                return Results.Json(new { error = "Incorrect email or password." }, statusCode: 401);
            return Results.Ok(new AuthResponse(tokens.Create(user), user.Email, user.DisplayName));
        });

        // Right to delete: removes the account, all cases, chats, feedback and every stored image.
        app.MapDelete("/api/account", async (ClaimsPrincipal p, AppDb db, ImageStore store) =>
        {
            var uid = p.Uid();
            var user = await db.Users.FirstOrDefaultAsync(u => u.Id == uid);
            if (user is null) return Results.NotFound();
            db.Users.Remove(user);
            await db.SaveChangesAsync();
            store.DeleteUser(uid);
            return Results.NoContent();
        }).RequireAuthorization();
    }
}
