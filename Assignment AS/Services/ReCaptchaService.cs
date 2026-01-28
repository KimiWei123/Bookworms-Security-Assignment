using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Configuration;

namespace Assignment_AS.Services;

public class ReCaptchaService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly string _secret;

    public ReCaptchaService(IHttpClientFactory httpClientFactory, IConfiguration config)
    {
        _httpClientFactory = httpClientFactory;
        _secret = config["GoogleReCaptcha:SecretKey"] ?? throw new ArgumentNullException("ReCaptcha:Secret");
    }

    public async Task<(bool Success, double Score, string Action, string[]? ErrorCodes)> VerifyTokenAsync(string token)
    {
        if (string.IsNullOrWhiteSpace(_secret) || string.IsNullOrWhiteSpace(token))
            return (false, 0, string.Empty, new[] { "missing-secret-or-token" });

        var client = _httpClientFactory.CreateClient();
        var content = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("secret", _secret),
            new KeyValuePair<string, string>("response", token)
        });

        var resp = await client.PostAsync("https://www.google.com/recaptcha/api/siteverify", content);
        if (!resp.IsSuccessStatusCode) return (false, 0, string.Empty, new[] { "request-failed" });

        var json = await resp.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var success = root.GetProperty("success").GetBoolean();
        var score = root.TryGetProperty("score", out var sp) ? sp.GetDouble() : 0.0;
        var action = root.TryGetProperty("action", out var ap) ? ap.GetString() ?? "" : "";
        string[]? errors = null;
        if (root.TryGetProperty("error-codes", out var ec) && ec.ValueKind == JsonValueKind.Array)
            errors = ec.EnumerateArray().Select(x => x.GetString() ?? "").Where(s => !string.IsNullOrEmpty(s)).ToArray();

        return (success, score, action, errors);
    }

    private record RecaptchaResponse(bool Success, double Score, string[] ErrorCodes);
}