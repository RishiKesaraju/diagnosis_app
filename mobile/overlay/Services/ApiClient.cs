using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using WoundAI.Mobile.Models;

namespace WoundAI.Mobile.Services;

public sealed class ApiException(string message, bool unauthorized = false) : Exception(message)
{
    public bool Unauthorized { get; } = unauthorized;
}

public sealed class ApiClient
{
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(90) };
    private static readonly JsonSerializerOptions J = new(JsonSerializerDefaults.Web);

    public event Action? SessionExpired;
    public string? Token { get; private set; }
    public string? Email { get; private set; }
    public string? DisplayName { get; private set; }
    public bool IsDemo { get; private set; }
    public bool IsLoggedIn => !string.IsNullOrEmpty(Token);

    // iOS simulator shares the Mac's localhost. Android emulator reaches the host at 10.0.2.2.
    // On a physical phone, set this in Settings to your computer's LAN IP, e.g. http://192.168.1.20:5080
    public static string DefaultUrl => DeviceInfo.Platform == DevicePlatform.Android ? "http://10.0.2.2:5080" : "http://localhost:5080";
    public string BaseUrl
    {
        get => Preferences.Get("api_url", DefaultUrl);
        set => Preferences.Set("api_url", value.Trim().TrimEnd('/'));
    }

    // ---------- session ----------
    public async Task InitAsync()
    {
        Token = await LoadSecret("token");
        Email = await LoadSecret("email");
        DisplayName = await LoadSecret("name");
    }

    private static async Task<string?> LoadSecret(string key)
    {
        try { return await SecureStorage.Default.GetAsync(key); }
        catch { return Preferences.Get("fallback_" + key, null); }   // Simulator without Keychain entitlement
    }

    private static async Task SaveSecret(string key, string? value)
    {
        try
        {
            if (value is null) SecureStorage.Default.Remove(key); else await SecureStorage.Default.SetAsync(key, value);
        }
        catch
        {
            if (value is null) Preferences.Remove("fallback_" + key); else Preferences.Set("fallback_" + key, value);
        }
    }

    private async Task StartSession(AuthResponse r)
    {
        Token = r.Token; Email = r.Email; DisplayName = r.DisplayName;
        await SaveSecret("token", r.Token);
        await SaveSecret("email", r.Email);
        await SaveSecret("name", r.DisplayName);
    }

    public async Task LogoutAsync()
    {
        Token = null; Email = null; DisplayName = null;
        await SaveSecret("token", null);
        await SaveSecret("email", null);
        await SaveSecret("name", null);
    }

    public async Task RegisterAsync(string email, string password, string? name) =>
        await StartSession(await Send<AuthResponse>(HttpMethod.Post, "/api/auth/register", new { email, password, displayName = name }));

    public async Task LoginAsync(string email, string password) =>
        await StartSession(await Send<AuthResponse>(HttpMethod.Post, "/api/auth/login", new { email, password }));

    public async Task DeleteAccountAsync() { await Send(HttpMethod.Delete, "/api/account"); await LogoutAsync(); }

    // ---------- data ----------
    public Task<List<CaseSummary>> GetCasesAsync() => Send<List<CaseSummary>>(HttpMethod.Get, "/api/cases");
    public Task<CaseSummary> CreateCaseAsync(string title, string? location = null) => Send<CaseSummary>(HttpMethod.Post, "/api/cases", new { title, bodyLocation = location });
    public Task<CaseDetail> GetCaseAsync(Guid id) => Send<CaseDetail>(HttpMethod.Get, $"/api/cases/{id}");
    public Task DeleteCaseAsync(Guid id) => Send(HttpMethod.Delete, $"/api/cases/{id}");

    public Task<EntryDto> AddEntryAsync(Guid caseId, byte[] jpeg, Dictionary<string, bool> symptoms, int? pain = null, string? note = null, bool dressingChanged = false)
    {
        var form = new MultipartFormDataContent();
        var img = new ByteArrayContent(jpeg);
        img.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        form.Add(img, "image", "photo.jpg");
        form.Add(new StringContent(JsonSerializer.Serialize(symptoms, J)), "symptoms");
        if (pain is int p) form.Add(new StringContent(p.ToString()), "pain");
        if (!string.IsNullOrWhiteSpace(note)) form.Add(new StringContent(note), "note");
        form.Add(new StringContent(dressingChanged ? "true" : "false"), "dressingChanged");
        return Send<EntryDto>(HttpMethod.Post, $"/api/cases/{caseId}/entries", content: form);
    }

    public Task<EntryDto> MeasureAsync(Guid entryId, double referenceMm, double referencePixels, List<double[]> polygon) =>
        Send<EntryDto>(HttpMethod.Post, $"/api/entries/{entryId}/measure", new { referenceMm, referencePixels, polygon });

    public Task<AutoOutlineDto> AutoOutlineAsync(Guid entryId) => Send<AutoOutlineDto>(HttpMethod.Post, $"/api/entries/{entryId}/auto-outline");

    public Task FeedbackAsync(Guid entryId, string? correctLabel, bool consent) =>
        Send(HttpMethod.Post, $"/api/entries/{entryId}/feedback", new { correctLabel, consentToTrain = consent });

    public Task<List<ChatMessageDto>> GetChatAsync(Guid caseId) => Send<List<ChatMessageDto>>(HttpMethod.Get, $"/api/cases/{caseId}/chat");
    public Task<ChatReply> SendChatAsync(Guid caseId, string message) => Send<ChatReply>(HttpMethod.Post, $"/api/cases/{caseId}/chat", new { message });

    public Task<byte[]?> GetEntryImageAsync(Guid id) => GetBytes($"/api/entries/{id}/image");
    public Task<byte[]?> GetEntryHeatmapAsync(Guid id) => GetBytes($"/api/entries/{id}/heatmap");
    public Task<byte[]?> GetReportAsync(Guid caseId) => GetBytes($"/api/cases/{caseId}/report.pdf");

    /// <summary>Learns whether the server is running the dev-only demo model. Never throws.</summary>
    public async Task RefreshHealthAsync()
    {
        try
        {
            using var res = await Raw(HttpMethod.Get, "/api/health");
            using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
            IsDemo = doc.RootElement.TryGetProperty("demo", out var d) && d.ValueKind == JsonValueKind.True;
        }
        catch { /* the real call will surface connection errors */ }
    }

    public async Task<string> HealthAsync()
    {
        using var res = await Raw(HttpMethod.Get, "/api/health");
        return await res.Content.ReadAsStringAsync();
    }

    // ---------- plumbing ----------
    private async Task<byte[]?> GetBytes(string path)
    {
        using var res = await Raw(HttpMethod.Get, path, allow404: true);
        return res.StatusCode == System.Net.HttpStatusCode.NotFound ? null : await res.Content.ReadAsByteArrayAsync();
    }

    private async Task<T> Send<T>(HttpMethod m, string path, object? body = null, HttpContent? content = null)
    {
        using var res = await Raw(m, path, body, content);
        return (await res.Content.ReadFromJsonAsync<T>(J))!;
    }

    private async Task Send(HttpMethod m, string path, object? body = null)
    {
        using var _ = await Raw(m, path, body);
    }

    private async Task<HttpResponseMessage> Raw(HttpMethod m, string path, object? body = null, HttpContent? content = null, bool allow404 = false)
    {
        var req = new HttpRequestMessage(m, BaseUrl + path);
        if (IsLoggedIn) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token);
        if (content is not null) req.Content = content;
        else if (body is not null) req.Content = JsonContent.Create(body, body.GetType(), null, J);

        HttpResponseMessage res;
        try { res = await _http.SendAsync(req); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new ApiException($"Can't reach the server at {BaseUrl}. Is the API running?");
        }

        if (res.IsSuccessStatusCode || (allow404 && res.StatusCode == System.Net.HttpStatusCode.NotFound)) return res;

        string message = $"Request failed ({(int)res.StatusCode}).";
        try
        {
            using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
            if (doc.RootElement.TryGetProperty("error", out var e)) message = e.GetString() ?? message;
        }
        catch { /* not JSON */ }

        bool unauthorized = res.StatusCode == System.Net.HttpStatusCode.Unauthorized && IsLoggedIn;
        res.Dispose();
        if (unauthorized) { await LogoutAsync(); SessionExpired?.Invoke(); message = "Your session expired. Please sign in again."; }
        if (res.StatusCode == System.Net.HttpStatusCode.TooManyRequests) message = "Too many requests. Please wait a minute.";
        throw new ApiException(message, unauthorized);
    }
}
