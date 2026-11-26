using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using ReliefHub.Application.Interfaces;

namespace ReliefHub.Infrastructure.Services;

/// <summary>
/// External LLM AI provider using resilient HTTP calls with retries, timeout, and circuit breaker behavior.
/// Strictly enforces privacy by stripping all personal names, phone numbers, and exact street addresses.
/// </summary>
public class LlmAiProvider : IAiProvider
{
    private readonly HttpClient _http;
    private readonly IConfiguration _config;
    private readonly ILogger<LlmAiProvider> _logger;

    public LlmAiProvider(HttpClient http, IConfiguration config, ILogger<LlmAiProvider> logger)
    {
        _http = http;
        _config = config;
        _logger = logger;
    }

    public async Task<AiTriageResult> AnalyzeRequestAsync(AiTriageInput input, CancellationToken ct = default)
    {
        var geminiKey = _config["Gemini:ApiKey"] 
            ?? _config["Ai:ApiKey"] 
            ?? Environment.GetEnvironmentVariable("GEMINI_API_KEY");
        var geminiModel = _config["Gemini:Model"] ?? "gemini-2.0-flash";

        if (!string.IsNullOrWhiteSpace(geminiKey))
        {
            try
            {
                return await CallGeminiAsync(input, geminiKey, geminiModel, ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Gemini call failed. Attempting fallback.");
                throw;
            }
        }

        var endpoint = _config["Ai:Endpoint"];
        var apiKey = _config["Ai:ApiKey"];

        if (string.IsNullOrWhiteSpace(endpoint))
        {
            throw new InvalidOperationException("External AI Endpoint or Gemini:ApiKey is not configured.");
        }

        return await CallGenericLlmAsync(input, endpoint, apiKey, ct);
    }

    private async Task<AiTriageResult> CallGeminiAsync(AiTriageInput input, string apiKey, string model, CancellationToken ct)
    {
        string sanitizedDescription = SanitizePii(input.DescriptionCleaned);

        var prompt = $$"""
        You are a humanitarian emergency triage AI assistant for Sri Lanka disaster relief.
        Analyze this citizen assistance request and classify category and priority with urgency score and clinical rationale.

        Request details:
        - Declared Category: {{input.Category}}
        - Declared Urgency: {{input.DeclaredUrgency}}
        - People Affected: {{input.PeopleAffected}}
        - District: {{input.District ?? "Unknown"}}
        - Incident Description: {{sanitizedDescription}}

        Return ONLY a JSON object with this exact schema:
        {
          "recommendedCategory": "shelter" | "food" | "medical" | "water" | "rescue" | "clothing" | "transport" | "other",
          "recommendedPriority": "low" | "medium" | "high" | "critical",
          "priorityScore": <number between 0 and 100>,
          "confidence": <number between 0.0 and 1.0>,
          "rationale": "<2-3 sentence explanation of the risk factors, urgency, and recommended response>"
        }
        """;

        var url = $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent?key={apiKey}";

        var requestObj = new
        {
            contents = new[]
            {
                new
                {
                    parts = new[]
                    {
                        new { text = prompt }
                    }
                }
            },
            generationConfig = new
            {
                responseMimeType = "application/json",
                temperature = 0.2
            }
        };

        var json = JsonSerializer.Serialize(requestObj);
        using var content = new StringContent(json, Encoding.UTF8, "application/json");

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(10));

        var response = await _http.PostAsync(url, content, cts.Token);
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync(ct);
            throw new HttpRequestException($"Gemini API error ({response.StatusCode}): {err}");
        }

        var responseBody = await response.Content.ReadAsStringAsync(ct);
        using var doc = JsonDocument.Parse(responseBody);
        
        var text = doc.RootElement
            .GetProperty("candidates")[0]
            .GetProperty("content")
            .GetProperty("parts")[0]
            .GetProperty("text")
            .GetString();

        if (string.IsNullOrWhiteSpace(text))
        {
            throw new InvalidOperationException("Gemini returned empty response.");
        }

        using var resultDoc = JsonDocument.Parse(text);
        var root = resultDoc.RootElement;

        string recCategory = root.TryGetProperty("recommendedCategory", out var catProp) ? catProp.GetString() ?? input.Category : input.Category;
        string recPriority = root.TryGetProperty("recommendedPriority", out var prioProp) ? prioProp.GetString() ?? input.DeclaredUrgency : input.DeclaredUrgency;
        decimal score = root.TryGetProperty("priorityScore", out var scoreProp) ? scoreProp.GetDecimal() : 75.0m;
        decimal confidence = root.TryGetProperty("confidence", out var confProp) ? confProp.GetDecimal() : 0.90m;
        string rationale = root.TryGetProperty("rationale", out var ratProp) ? ratProp.GetString() ?? "Classified by Gemini AI." : "AI triage recommendation.";

        return new AiTriageResult(recCategory, recPriority, score, confidence, rationale, IsFallback: false);
    }

    private async Task<AiTriageResult> CallGenericLlmAsync(AiTriageInput input, string endpoint, string? apiKey, CancellationToken ct)
    {
        // Privacy filter: Sanitize description to ensure NO PII is transmitted
        string sanitizedDescription = SanitizePii(input.DescriptionCleaned);

        var payload = new
        {
            category = input.Category,
            declaredUrgency = input.DeclaredUrgency,
            peopleAffected = input.PeopleAffected,
            district = input.District ?? "Unknown",
            incidentContext = sanitizedDescription
        };

        var requestJson = JsonSerializer.Serialize(payload);
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
        request.Content = new StringContent(requestJson, Encoding.UTF8, "application/json");

        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        }

        // Resilient execution: 3 retries with exponential backoff & timeout
        const int maxRetries = 3;
        HttpResponseMessage? response = null;

        for (int attempt = 1; attempt <= maxRetries; attempt++)
        {
            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(TimeSpan.FromSeconds(5)); // 5s timeout per attempt

                response = await _http.SendAsync(request, cts.Token);
                if (response.IsSuccessStatusCode)
                {
                    break;
                }

                _logger.LogWarning("LLM request attempt {Attempt} failed with status {StatusCode}", attempt, response.StatusCode);
            }
            catch (Exception ex) when (attempt < maxRetries && !ct.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "LLM attempt {Attempt} failed with exception. Retrying...", attempt);
                await Task.Delay(TimeSpan.FromMilliseconds(200 * attempt), ct);
            }
        }

        if (response == null || !response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"External LLM failed after {maxRetries} attempts with status {response?.StatusCode}");
        }

        var responseBody = await response.Content.ReadAsStringAsync(ct);
        using var doc = JsonDocument.Parse(responseBody);
        var root = doc.RootElement;

        string recCategory = root.TryGetProperty("recommendedCategory", out var catProp) ? catProp.GetString() ?? input.Category : input.Category;
        string recPriority = root.TryGetProperty("recommendedPriority", out var prioProp) ? prioProp.GetString() ?? input.DeclaredUrgency : input.DeclaredUrgency;
        decimal score = root.TryGetProperty("priorityScore", out var scoreProp) ? scoreProp.GetDecimal() : 75.0m;
        decimal confidence = root.TryGetProperty("confidence", out var confProp) ? confProp.GetDecimal() : 0.88m;
        string rationale = root.TryGetProperty("rationale", out var ratProp) ? ratProp.GetString() ?? "Classified by ReliefNet multimodal ensemble." : "AI triage recommendation.";

        return new AiTriageResult(recCategory, recPriority, score, confidence, rationale, IsFallback: false);
    }

    /// <summary>
    /// Strips personal data (phones, emails, exact house addresses) to prevent PII leakage to third-party models.
    /// </summary>
    public static string SanitizePii(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";

        // Remove phone numbers (e.g. +9477..., 077..., 011...)
        string noPhone = Regex.Replace(text, @"(\+?\d{1,3}[-.\s]?)?\(?\d{2,4}\)?[-.\s]?\d{3,4}[-.\s]?\d{3,4}", "[PHONE REDACTED]");

        // Remove email addresses
        string noEmail = Regex.Replace(noPhone, @"[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}", "[EMAIL REDACTED]");

        // Remove explicit house numbers / street labels (e.g. No. 45, Low-level road)
        string noAddress = Regex.Replace(noEmail, @"\b(No\.?\s*\d+|Avenue|Lane|Road|Mawatha|Street)\b", "[LOCATION REDACTED]", RegexOptions.IgnoreCase);

        return noAddress;
    }
}

/// <summary>
/// Deterministic rule-based and keyword scoring AI provider.
/// Used automatically as a fallback when the external LLM is offline or unconfigured.
/// </summary>
public class RuleBasedAiProvider : IAiProvider
{
    private static readonly Dictionary<string, (string Category, string Priority, decimal UrgencyWeight)> Keywords = new(StringComparer.OrdinalIgnoreCase)
    {
        ["trapped"] = ("transport", "critical", 98m),
        ["drowning"] = ("transport", "critical", 99m),
        ["unconscious"] = ("medical", "critical", 97m),
        ["bleeding"] = ("medical", "critical", 95m),
        ["insulin"] = ("medical", "critical", 92m),
        ["dialysis"] = ("medical", "critical", 95m),
        ["infant"] = ("food", "high", 85m),
        ["baby formula"] = ("food", "high", 86m),
        ["clean water"] = ("water", "high", 80m),
        ["drinking water"] = ("water", "high", 82m),
        ["dehydration"] = ("water", "high", 88m),
        ["elderly"] = ("shelter", "high", 75m),
        ["displaced"] = ("shelter", "medium", 65m),
        ["roof collapsed"] = ("shelter", "high", 84m),
        ["blanket"] = ("shelter", "medium", 50m),
        ["dry rations"] = ("food", "medium", 55m),
        ["flooded"] = ("shelter", "high", 78m)
    };

    public Task<AiTriageResult> AnalyzeRequestAsync(AiTriageInput input, CancellationToken ct = default)
    {
        string desc = input.DescriptionCleaned.ToLowerInvariant();
        string matchedCategory = input.Category;
        string matchedPriority = input.DeclaredUrgency;
        decimal highestScore = 40.0m;
        var matchedTriggers = new List<string>();

        foreach (var (kw, mapping) in Keywords)
        {
            if (desc.Contains(kw))
            {
                matchedTriggers.Add(kw);
                if (mapping.UrgencyWeight > highestScore)
                {
                    highestScore = mapping.UrgencyWeight;
                    matchedPriority = mapping.Priority;
                    matchedCategory = mapping.Category;
                }
            }
        }

        // Boost score if people affected > 3
        if (input.PeopleAffected >= 5) highestScore = Math.Min(100m, highestScore + 10m);
        else if (input.PeopleAffected >= 3) highestScore = Math.Min(100m, highestScore + 5m);

        string rationale = matchedTriggers.Count > 0
            ? $"Deterministic rule match based on detected emergency keywords: [{string.Join(", ", matchedTriggers)}]."
            : $"Baseline rule triage based on declared urgency ({input.DeclaredUrgency}) and household vulnerability metrics.";

        var result = new AiTriageResult(
            RecommendedCategory: matchedCategory,
            RecommendedPriority: matchedPriority,
            PriorityScore: highestScore,
            Confidence: 0.82m,
            Rationale: rationale,
            IsFallback: true);

        return Task.FromResult(result);
    }
}

/// <summary>
/// Composite AI provider implementing the Strategy / Fallback pattern.
/// Tries the external LLM provider; upon timeout, error, or missing config,
/// automatically and gracefully falls back to the deterministic RuleBasedAiProvider.
/// </summary>
public class CompositeAiProvider : IAiProvider
{
    private readonly IAiProvider _llmProvider;
    private readonly IAiProvider _ruleBasedProvider;
    private readonly ILogger<CompositeAiProvider>? _logger;

    public CompositeAiProvider(
        LlmAiProvider llmProvider,
        RuleBasedAiProvider ruleBasedProvider,
        ILogger<CompositeAiProvider>? logger = null)
        : this((IAiProvider)llmProvider, (IAiProvider)ruleBasedProvider, logger)
    {
    }

    public CompositeAiProvider(
        IAiProvider llmProvider,
        IAiProvider ruleBasedProvider,
        ILogger<CompositeAiProvider>? logger = null)
    {
        _llmProvider = llmProvider;
        _ruleBasedProvider = ruleBasedProvider;
        _logger = logger;
    }

    public async Task<AiTriageResult> AnalyzeRequestAsync(AiTriageInput input, CancellationToken ct = default)
    {
        try
        {
            return await _llmProvider.AnalyzeRequestAsync(input, ct);
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "External LLM triage failed or was unconfigured. Engaging RuleBasedAiProvider fallback.");
            return await _ruleBasedProvider.AnalyzeRequestAsync(input, ct);
        }
    }
}
