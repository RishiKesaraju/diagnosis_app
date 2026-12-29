using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using WoundAI.Api.Data;
using WoundAI.Api.Endpoints;
using WoundAI.Api.Services;

var builder = WebApplication.CreateBuilder(args);
var cfg = builder.Configuration;

if (string.IsNullOrEmpty(cfg["urls"])) builder.WebHost.UseUrls("http://0.0.0.0:5080");

// ---- secrets: never hardcode. Jwt__Key / Llm__ApiKey / Admin__Key come from env vars or user-secrets ----
var jwtKey = cfg["Jwt:Key"];
if (string.IsNullOrWhiteSpace(jwtKey))
{
    if (!builder.Environment.IsDevelopment())
        throw new InvalidOperationException("Set Jwt__Key (32+ random characters) before running outside Development.");
    jwtKey = "dev-only-insecure-key-change-me-0123456789";
}
var tokens = new TokenService(jwtKey);

builder.Services.AddSingleton(tokens);
builder.Services.AddDbContext<AppDb>(o => o.UseSqlite(cfg.GetConnectionString("Default") ?? "Data Source=woundai.db"));
builder.Services.AddSingleton<WoundClassifier>();
builder.Services.AddSingleton<IWoundModel>(sp =>
{
    var real = sp.GetRequiredService<WoundClassifier>();
    // Demo stand-in: Development only, and only while no real model is installed.
    if (!real.IsReady && sp.GetRequiredService<IHostEnvironment>().IsDevelopment() && cfg.GetValue<bool>("Model:Demo"))
    {
        sp.GetRequiredService<ILogger<DemoModel>>().LogWarning("DEMO MODE: no model found, using simulated predictions. Not for real use.");
        return new DemoModel();
    }
    return real;
});
builder.Services.AddSingleton<OnnxSegmenter>();
builder.Services.AddSingleton<ISegmenter>(sp =>
{
    var real = sp.GetRequiredService<OnnxSegmenter>();
    if (!real.IsReady && sp.GetRequiredService<IHostEnvironment>().IsDevelopment() && cfg.GetValue<bool>("Model:Demo"))
        return new DemoSegmenter();
    return real;
});
builder.Services.AddSingleton<ImageStore>();
builder.Services.AddSingleton<ImageQualityService>();
builder.Services.AddSingleton<AnalysisService>();
builder.Services.AddSingleton<ReportService>();

// Chat provider: "anthropic" (default) or "openai" (any OpenAI-compatible endpoint). No key => safe canned replies.
var llmKey = cfg["Llm:ApiKey"];
var openAiStyle = string.Equals(cfg["Llm:Provider"], "openai", StringComparison.OrdinalIgnoreCase);
if (!string.IsNullOrWhiteSpace(llmKey) && openAiStyle)
{
    var baseUrl = (cfg["Llm:BaseUrl"] is { Length: > 0 } u ? u : "https://api.openai.com/v1").TrimEnd('/') + "/";
    if (string.IsNullOrWhiteSpace(cfg["Llm:Model"]) || cfg["Llm:Model"]!.StartsWith("claude", StringComparison.OrdinalIgnoreCase))
        throw new InvalidOperationException("Llm:Provider is openai, so set Llm:Model to a model name your provider offers.");
    builder.Services.AddHttpClient<ILlmClient, OpenAiCompatibleLlmClient>(c => { c.BaseAddress = new Uri(baseUrl); c.Timeout = TimeSpan.FromSeconds(45); });
}
else if (!string.IsNullOrWhiteSpace(llmKey))
    builder.Services.AddHttpClient<ILlmClient, AnthropicLlmClient>(c =>
    {
        c.BaseAddress = new Uri("https://api.anthropic.com/");
        c.Timeout = TimeSpan.FromSeconds(45);
    });
else
    builder.Services.AddSingleton<ILlmClient, OfflineLlmClient>();

builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.Configure<FormOptions>(o => o.MultipartBodyLengthLimit = 12 * 1024 * 1024);

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
{
    o.MapInboundClaims = false;
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true, ValidIssuer = TokenService.Issuer,
        ValidateAudience = true, ValidAudience = TokenService.Audience,
        ValidateIssuerSigningKey = true, IssuerSigningKey = tokens.SigningKey,
        ValidateLifetime = true, ClockSkew = TimeSpan.FromMinutes(1),
    };
});
builder.Services.AddAuthorization();

// Per-user (or per-IP) limits so one client can't burn your model/LLM budget.
static Func<HttpContext, RateLimitPartition<string>> Limit(int permits) => ctx =>
    RateLimitPartition.GetFixedWindowLimiter(
        ctx.User.FindFirst(TokenService.UidClaim)?.Value ?? ctx.Connection.RemoteIpAddress?.ToString() ?? "anon",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = permits, Window = TimeSpan.FromMinutes(1) });
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("auth", Limit(10));
    o.AddPolicy("analyze", Limit(20));
    o.AddPolicy("chat", Limit(20));
});

var origins = cfg.GetSection("Cors:Origins").Get<string[]>() ?? [];
if (origins.Length > 0)
    builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod()));

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
    {
    var db = scope.ServiceProvider.GetRequiredService<AppDb>();
    db.Database.EnsureCreated();   // switch to migrations before production
    SchemaUpgrader.Run(db);        // adds columns introduced after your database was first created
}

if (app.Environment.IsDevelopment()) { app.UseSwagger(); app.UseSwaggerUI(); }
if (origins.Length > 0) app.UseCors();

// Security headers. The web app is same-origin and self-hosted (fonts included), so the policy can be strict.
// Swagger UI needs inline scripts, so it is left out of the policy.
app.Use(async (ctx, next) =>
{
    var h = ctx.Response.Headers;
    h["X-Content-Type-Options"] = "nosniff";
    h["X-Frame-Options"] = "DENY";
    h["Referrer-Policy"] = "no-referrer";
    h["Permissions-Policy"] = "camera=(self), geolocation=(), microphone=()";
    if (!ctx.Request.Path.StartsWithSegments("/swagger"))
        h["Content-Security-Policy"] = "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' blob: data:; font-src 'self'; " +
                                       "connect-src 'self'; media-src 'self' blob:; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";
    await next();
});

// The Angular app in wwwroot (build it with `npm run build` in /web). Hashed files are cached for a year; the entry points are never cached.
app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = c =>
    {
        bool entry = c.File.Name is "index.html" or "theme-init.js" or "favicon.svg";
        c.Context.Response.Headers.CacheControl = entry ? "no-cache" : "public,max-age=31536000,immutable";
    },
});
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapAnalyze();
app.MapAuth();
app.MapCases();
app.MapAdmin();

// Unknown /api routes must 404 as JSON, not fall through to the web app.
app.MapMethods("/api/{**rest}", new[] { "GET", "POST", "PUT", "PATCH", "DELETE" }, () => Results.NotFound(new { error = "Not found." }));
app.MapFallbackToFile("index.html");   // deep links like /wound/123 are handled by the Angular router

app.Run();
