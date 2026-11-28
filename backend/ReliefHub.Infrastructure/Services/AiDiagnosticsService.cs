using System.Collections.Concurrent;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using ReliefHub.Application.Common;
using ReliefHub.Application.Interfaces;

namespace ReliefHub.Infrastructure.Services;

/// <summary>
/// Provides runtime Gemini configuration and key-presence check without exposing the secret value.
/// </summary>
public class AiRuntimeConfig : IAiRuntimeConfig
{
    private readonly IOptions<GeminiOptions> _options;
    private readonly IConfiguration _config;

    public AiRuntimeConfig(IOptions<GeminiOptions> options, IConfiguration config)
    {
        _options = options;
        _config = config;
    }

    public GeminiOptions Options => _options.Value ?? new GeminiOptions();

    public bool ApiKeyPresent
    {
        get
        {
            var key = Options.ApiKey;
            if (string.IsNullOrWhiteSpace(key))
            {
                key = _config["Gemini:ApiKey"] ?? _config["Ai:ApiKey"];
            }
            if (string.IsNullOrWhiteSpace(key))
            {
                key = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
            }
            return !string.IsNullOrWhiteSpace(key);
        }
    }
}

/// <summary>
/// Thread-safe 1-hour sliding-window diagnostics tracker for Gemini AI calls.
/// Never stores or exposes API keys in error messages.
/// </summary>
public class AiDiagnosticsService : IAiDiagnosticsService
{
    private readonly ConcurrentQueue<CallRecord> _recentCalls = new();
    private readonly object _stateLock = new();
    private DateTime? _lastSuccessUtc;
    private DateTime? _lastErrorUtc;
    private string? _lastErrorMessage;

    private readonly record struct CallRecord(DateTime TimestampUtc, bool UsedFallback, long LatencyMs);

    public void RecordCall(bool success, bool usedFallback, long latencyMs, string? errorMessage = null)
    {
        var now = DateTime.UtcNow;
        _recentCalls.Enqueue(new CallRecord(now, usedFallback, Math.Max(0, latencyMs)));
        PruneOld(now);

        lock (_stateLock)
        {
            if (success && !usedFallback)
            {
                _lastSuccessUtc = now;
            }
            else if (!success || !string.IsNullOrWhiteSpace(errorMessage))
            {
                _lastErrorUtc = now;
                _lastErrorMessage = SanitiseMessage(errorMessage);
            }
        }
    }

    public AiDiagnosticsSnapshot GetSnapshot()
    {
        var now = DateTime.UtcNow;
        PruneOld(now);

        var items = _recentCalls.ToArray();
        var cutoff = now.AddHours(-1);
        var inWindow = items.Where(x => x.TimestampUtc >= cutoff).ToArray();

        int calls = inWindow.Length;
        int fallbacks = inWindow.Count(x => x.UsedFallback);
        double avgLatency = calls > 0 ? Math.Round(inWindow.Average(x => (double)x.LatencyMs), 1) : 0d;

        lock (_stateLock)
        {
            return new AiDiagnosticsSnapshot(
                _lastSuccessUtc,
                _lastErrorUtc,
                _lastErrorMessage,
                calls,
                fallbacks,
                avgLatency);
        }
    }

    private void PruneOld(DateTime nowUtc)
    {
        var cutoff = nowUtc.AddHours(-1);
        while (_recentCalls.TryPeek(out var head) && head.TimestampUtc < cutoff)
        {
            _recentCalls.TryDequeue(out _);
        }
    }

    private static string? SanitiseMessage(string? message)
    {
        if (string.IsNullOrWhiteSpace(message)) return null;
        var scrubbed = System.Text.RegularExpressions.Regex.Replace(message, @"AIza[0-9A-Za-z\-_]{10,}", "[KEY_REDACTED]");
        scrubbed = System.Text.RegularExpressions.Regex.Replace(scrubbed, @"([?&]key=)[^&\s]+", "$1[KEY_REDACTED]", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return scrubbed.Length > 200 ? scrubbed[..200] : scrubbed;
    }
}
