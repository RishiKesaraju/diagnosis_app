using System.Net.Http.Json;
using System.Text.Json;
using WoundAI.Core;

namespace WoundAI.Api.Services;

public interface ILlmClient
{
    string Name { get; }
    Task<string> ReplyAsync(string system, IReadOnlyList<ChatTurn> turns, CaseContext ctx, CancellationToken ct);
}

/// <summary>Used when Llm:ApiKey isn't set, so the app still works end to end.</summary>
public sealed class OfflineLlmClient : ILlmClient
{
    public string Name => "offline";
    public Task<string> ReplyAsync(string system, IReadOnlyList<ChatTurn> turns, CaseContext ctx, CancellationToken ct) =>
        Task.FromResult(ChatPromptBuilder.OfflineReply(ctx));
}

/// <summary>Calls the Anthropic Messages API directly. Swap this class to use any other provider.</summary>
public sealed class AnthropicLlmClient : ILlmClient
{
    private readonly HttpClient _http;
    private readonly string _key, _model;
    private readonly ILogger<AnthropicLlmClient> _log;

    public string Name => "anthropic";

    public AnthropicLlmClient(HttpClient http, IConfiguration cfg, ILogger<AnthropicLlmClient> log)
    {
        _http = http;
        _key = cfg["Llm:ApiKey"] ?? throw new InvalidOperationException("Llm:ApiKey missing");
        _model = cfg["Llm:Model"] ?? "claude-sonnet-5-5";
        _log = log;
    }

    public async Task<string> ReplyAsync(string system, IReadOnlyList<ChatTurn> turns, CaseContext ctx, CancellationToken ct)
    {
        try
        {
            var body = new
            {
                model = _model,
                max_tokens = 600,
                system,
                messages = turns.Select(t => new { role = t.Role, content = t.Content }).ToArray(),
            };
            using var req = new HttpRequestMessage(HttpMethod.Post, "v1/messages") { Content = JsonContent.Create(body) };
            req.Headers.Add("x-api-key", _key);
            req.Headers.Add("anthropic-version", "2023-06-01");
            using var res = await _http.SendAsync(req, ct);
            if (!res.IsSuccessStatusCode)
            {
                _log.LogWarning("LLM call failed: {Status} {Body}", (int)res.StatusCode, await res.Content.ReadAsStringAsync(ct));
                return ChatPromptBuilder.OfflineReply(ctx);
            }
            using var doc = await JsonDocument.ParseAsync(await res.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            var text = string.Concat(doc.RootElement.GetProperty("content").EnumerateArray()
                .Where(e => e.GetProperty("type").GetString() == "text")
                .Select(e => e.GetProperty("text").GetString()));
            return string.IsNullOrWhiteSpace(text) ? ChatPromptBuilder.OfflineReply(ctx) : text.Trim();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException)
        {
            _log.LogWarning(ex, "LLM call errored; using offline reply");
            return ChatPromptBuilder.OfflineReply(ctx);
        }
    }
}
