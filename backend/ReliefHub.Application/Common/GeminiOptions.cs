namespace ReliefHub.Application.Common;

/// <summary>
/// Configuration options for Google Gemini AI triage integration.
/// Bound from the "Gemini" section (with Gemini:ApiKey stored in dotnet user-secrets).
/// </summary>
public class GeminiOptions
{
    public const string SectionName = "Gemini";

    public bool Enabled { get; set; } = true;
    public string? ApiKey { get; set; }
    public string Model { get; set; } = "gemini-3.1-flash-lite";
    public string BaseUrl { get; set; } = "https://generativelanguage.googleapis.com/v1beta";
    public int TimeoutSeconds { get; set; } = 25;
    public int MaxRetries { get; set; } = 2;
    public GeminiPriorityThresholds Thresholds { get; set; } = new();
}

public class GeminiPriorityThresholds
{
    public decimal Critical { get; set; } = 80m;
    public decimal High { get; set; } = 60m;
    public decimal Medium { get; set; } = 35m;
}
