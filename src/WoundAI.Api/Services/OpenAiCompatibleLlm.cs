using System.Net.Http.Json;
using System.Text.Json;
using WoundAI.Core;

namespace WoundAI.Api.Services;

/// <summary>
/// Chat through any "OpenAI-compatible" endpoint (POST {BaseUrl}/chat/completions, Bearer key).
/// Configure with Llm:Provider=openai, Llm:BaseUrl, Llm:Model, Llm:ApiKey. Keep the key in user-secrets or env vars.
/// Only the user's message and a text summary of the case are sent. Photos are never sent.
/// </summary>
public sealed class OpenAiCompatibleLlmClient(HttpClient http, IConfiguration cfg, ILogger<OpenAiCompatibleLlmClient> log) : ILlmClient
{
    public string Name => "openai-compatible";

    public async Task<string> ReplyAsync(string system, IReadOnlyList<ChatTurn> turns, CaseContext ctx, CancellationToken ct)
    {
        try
        {
            var messages = new List<object> { new { role = "system", content = system } };
            messages.AddRange(turns.Select(t => (object)new { role = t.Role, content = t.Content }));

            using var req = new HttpRequestMessage(HttpMethod.Post, "chat/completions")
            {
                Content = JsonContent.Create(new { model = cfg["Llm:Model"], messages }),
            };
            req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", cfg["Llm:ApiKey"]);

            using var res = await http.SendAsync(req, ct);
            if (!res.IsSuccessStatusCode)
            {
                log.LogWarning("LLM call failed: {Status} {Body}", (int)res.StatusCode, await res.Content.ReadAsStringAsync(ct));
                return ChatPromptBuilder.OfflineReply(ctx);
            }

            using var doc = await JsonDocument.ParseAsync(await res.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            var text = doc.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString();
            return string.IsNullOrWhiteSpace(text) ? ChatPromptBuilder.OfflineReply(ctx) : text.Trim();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException
                                       or IndexOutOfRangeException or InvalidOperationException)
        {
            log.LogWarning(ex, "LLM call errored; using offline reply");
            return ChatPromptBuilder.OfflineReply(ctx);
        }
    }
}
