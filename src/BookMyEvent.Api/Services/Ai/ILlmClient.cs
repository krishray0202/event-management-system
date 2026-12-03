namespace BookMyEvent.Api.Services.Ai;

/// <summary>Thin abstraction over a hosted LLM so the provider can be swapped (and faked in tests).</summary>
public interface ILlmClient
{
    /// <summary>True when an API key is configured.</summary>
    bool IsConfigured { get; }

    /// <summary>Returns the model's text, or null when the call fails / is not configured.</summary>
    Task<string?> CompleteAsync(string systemPrompt, string userPrompt, CancellationToken ct = default);
}
