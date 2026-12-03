using System.Net.Http.Json;
using System.Text.Json;

namespace BookMyEvent.Api.Services.Ai;

/// <summary>Google Gemini (free tier friendly) implementation of <see cref="ILlmClient"/>.</summary>
public class GeminiLlmClient : ILlmClient
{
    private readonly HttpClient _http;
    private readonly ILogger<GeminiLlmClient> _logger;
    private readonly string? _apiKey;
    private readonly string _model;

    public GeminiLlmClient(HttpClient http, IConfiguration config, ILogger<GeminiLlmClient> logger)
    {
        _http = http;
        _logger = logger;
        _apiKey = config["Ai:ApiKey"];
        _model = config["Ai:Model"] ?? "gemini-2.5-flash";
    }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_apiKey);

    public async Task<string?> CompleteAsync(string systemPrompt, string userPrompt, CancellationToken ct = default)
    {
        if (!IsConfigured) return null;

        try
        {
            var url = $"https://generativelanguage.googleapis.com/v1beta/models/{_model}:generateContent";
            using var request = new HttpRequestMessage(HttpMethod.Post, url);
            request.Headers.Add("x-goog-api-key", _apiKey);
            request.Content = JsonContent.Create(new
            {
                systemInstruction = new { parts = new[] { new { text = systemPrompt } } },
                contents = new[] { new { role = "user", parts = new[] { new { text = userPrompt } } } },
                generationConfig = new { temperature = 0.6, maxOutputTokens = 700 }
            });

            using var response = await _http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Gemini returned {Status}", (int)response.StatusCode);
                return null;
            }

            using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            var text = doc.RootElement
                .GetProperty("candidates")[0]
                .GetProperty("content")
                .GetProperty("parts")[0]
                .GetProperty("text")
                .GetString();

            return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException
                                       or KeyNotFoundException or InvalidOperationException or IndexOutOfRangeException)
        {
            _logger.LogWarning(ex, "Gemini call failed; using offline fallback");
            return null;
        }
    }
}
