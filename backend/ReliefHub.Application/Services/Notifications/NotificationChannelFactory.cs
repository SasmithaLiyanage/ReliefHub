using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.Services.Notifications;

/// <summary>
/// Factory pattern: selects appropriate notification channels based on user preferences and contact availability,
/// and resolves concrete <see cref="INotificationChannel"/> handlers.
/// </summary>
public class NotificationChannelFactory : INotificationChannelFactory
{
    private readonly IReadOnlyDictionary<NotificationChannel, INotificationChannel> _channels;

    public NotificationChannelFactory(IEnumerable<INotificationChannel> channels)
    {
        _channels = channels.ToDictionary(c => c.Channel);
    }

    public IReadOnlyList<NotificationChannel> SelectChannelsForUser(
        User user,
        HouseholdProfile? household,
        IReadOnlyList<NotificationChannel>? requestedChannels = null)
    {
        var selected = new List<NotificationChannel>();
        var candidates = requestedChannels != null && requestedChannels.Count > 0
            ? requestedChannels.Distinct().ToList()
            : BuildDefaultPreferences(user);

        foreach (var ch in candidates)
        {
            if (!_channels.ContainsKey(ch)) continue;

            var usable = ch switch
            {
                NotificationChannel.Email => !string.IsNullOrWhiteSpace(user.Email),
                NotificationChannel.Sms => !string.IsNullOrWhiteSpace(user.Phone) || !string.IsNullOrWhiteSpace(household?.Phone),
                NotificationChannel.InApp => true,
                NotificationChannel.Push => true,
                _ => false
            };

            if (usable) selected.Add(ch);
        }

        if (selected.Count == 0 && _channels.ContainsKey(NotificationChannel.InApp))
            selected.Add(NotificationChannel.InApp);

        return selected;
    }

    public INotificationChannel GetChannel(NotificationChannel channel)
    {
        if (_channels.TryGetValue(channel, out var impl))
            return impl;

        throw new InvalidOperationException($"No INotificationChannel registered for '{channel}'.");
    }

    public IReadOnlyList<INotificationChannel> GetAllChannels() => _channels.Values.ToList();

    private static List<NotificationChannel> BuildDefaultPreferences(User user)
    {
        var list = new List<NotificationChannel> { NotificationChannel.InApp };
        if (!string.IsNullOrWhiteSpace(user.Email)) list.Add(NotificationChannel.Email);
        if (!string.IsNullOrWhiteSpace(user.Phone)) list.Add(NotificationChannel.Sms);
        return list;
    }
}

/// <summary>
/// Sliding-window/streak circuit breaker per notification channel to prevent cascading channel failures.
/// </summary>
public class NotificationCircuitBreaker : INotificationCircuitBreaker
{
    private sealed class State
    {
        public int ConsecutiveFailures;
        public DateTime? OpenUntilUtc;
    }

    private readonly ConcurrentDictionary<NotificationChannel, State> _states = new();
    private readonly int _failureThreshold;
    private readonly TimeSpan _openDuration;

    public NotificationCircuitBreaker(int failureThreshold = 5, int openSeconds = 30)
    {
        _failureThreshold = Math.Max(1, failureThreshold);
        _openDuration = TimeSpan.FromSeconds(Math.Max(1, openSeconds));
    }

    public bool IsOpen(NotificationChannel channel)
    {
        if (!_states.TryGetValue(channel, out var state)) return false;
        lock (state)
        {
            if (!state.OpenUntilUtc.HasValue) return false;
            if (DateTime.UtcNow >= state.OpenUntilUtc.Value)
            {
                // Half-open probe allowed
                state.OpenUntilUtc = null;
                state.ConsecutiveFailures = Math.Max(0, _failureThreshold - 1);
                return false;
            }
            return true;
        }
    }

    public void RecordSuccess(NotificationChannel channel)
    {
        var state = _states.GetOrAdd(channel, _ => new State());
        lock (state)
        {
            state.ConsecutiveFailures = 0;
            state.OpenUntilUtc = null;
        }
    }

    public void RecordFailure(NotificationChannel channel)
    {
        var state = _states.GetOrAdd(channel, _ => new State());
        lock (state)
        {
            state.ConsecutiveFailures++;
            if (state.ConsecutiveFailures >= _failureThreshold)
            {
                state.OpenUntilUtc = DateTime.UtcNow.Add(_openDuration);
            }
        }
    }

    public DateTime? GetOpenUntilUtc(NotificationChannel channel)
    {
        if (!_states.TryGetValue(channel, out var state)) return null;
        lock (state)
        {
            return state.OpenUntilUtc.HasValue && DateTime.UtcNow < state.OpenUntilUtc.Value
                ? state.OpenUntilUtc
                : null;
        }
    }
}

/// <summary>
/// Multilingual template resolver supporting English (en), Sinhala (si), and Tamil (ta),
/// with optional AI translation via <see cref="IAiProvider"/> and guaranteed fallback to stored templates.
/// </summary>
public class NotificationTemplateService : INotificationTemplateService
{
    private static readonly Dictionary<(string Key, string Lang), (string Subject, string Body)> BuiltInTemplates = new()
    {
        [("request.status_changed", "en")] = (
            "Assistance Request {referenceNumber} Updated",
            "Your assistance request {referenceNumber} status changed from {fromStatus} to {toStatus}. {note}"),
        [("request.status_changed", "si")] = (
            "ආධාර ඉල්ලීම {referenceNumber} යාවත්කාලීන කරන ලදී",
            "ඔබගේ ආධාර ඉල්ලීම ({referenceNumber}) {fromStatus} සිට {toStatus} දක්වා යාවත්කාලීන විය. {note}"),
        [("request.status_changed", "ta")] = (
            "உதவி கோரிக்கை {referenceNumber} புதுப்பிக்கப்பட்டது",
            "உங்கள் உதவி கோரிக்கை ({referenceNumber}) {fromStatus} இலிருந்து {toStatus} நிலைக்கு மாற்றப்பட்டது. {note}"),

        [("resource.allocated", "en")] = (
            "Relief Resources Allocated",
            "{quantity} {unit} of {resourceName} has been allocated for request {referenceNumber}."),
        [("resource.allocated", "si")] = (
            "සහන සම්පත් වෙන් කරන ලදී",
            "{referenceNumber} ඉල්ලීම සඳහා {resourceName} {quantity} {unit} වෙන් කර ඇත."),
        [("resource.allocated", "ta")] = (
            "நிவாரண வளங்கள் ஒதுக்கப்பட்டுள்ளன",
            "{referenceNumber} கோரிக்கைக்கு {resourceName} {quantity} {unit} ஒதுக்கப்பட்டுள்ளது."),

        [("shelter.assigned", "en")] = (
            "Emergency Shelter Assignment Confirmed",
            "Your household has been assigned to {shelterName} ({peopleCount} people). Status: {status}."),
        [("shelter.assigned", "si")] = (
            "හදිසි ආරක්ෂක මධ්‍යස්ථානය වෙන් කිරීම තහවුරුයි",
            "ඔබගේ පවුල {shelterName} වෙත (පුද්ගලයින් {peopleCount}) අනුයුක්ත කර ඇත. තත්ත්වය: {status}."),
        [("shelter.assigned", "ta")] = (
            "அவசர தங்குமிடம் ஒதுக்கீடு உறுதிசெய்யப்பட்டது",
            "உங்கள் குடும்பம் {shelterName} தங்குமிடத்திற்கு ({peopleCount} நபர்கள்) ஒதுக்கப்பட்டுள்ளது. நிலை: {status}."),

        [("announcement.published", "en")] = (
            "Emergency Announcement: {title}",
            "{message}"),
        [("announcement.published", "si")] = (
            "හදිසි නිවේදනය: {title}",
            "{message}"),
        [("announcement.published", "ta")] = (
            "அவசர அறிவிப்பு: {title}",
            "{message}"),

        [("volunteer.mobilized", "en")] = (
            "Volunteer Mobilisation Alert",
            "{message}"),
        [("volunteer.mobilized", "si")] = (
            "ස්වේච්ඡා සේවක කැඳවීම",
            "{message}"),
        [("volunteer.mobilized", "ta")] = (
            "தன்னார்வலர் அழைப்பு",
            "{message}"),

        [("donation.received", "en")] = (
            "Donation Received - Thank You",
            "Thank you for your contribution to {campaignName}. Reference: {reference}."),
        [("donation.received", "si")] = (
            "පරිත්‍යාගය ලැබුණි - ස්තූතියි",
            "{campaignName} සඳහා ඔබගේ දායකත්වය ලැබුණි. යොමුව: {reference}."),
        [("donation.received", "ta")] = (
            "நன்கொடை பெறப்பட்டது - நன்றி",
            "{campaignName} பிரச்சாரத்திற்கான உங்கள் பங்களிப்பு பெறப்பட்டது. குறிப்பு: {reference}.")
    };

    private readonly ICommunicationRepository _comms;
    private readonly IAiProvider? _aiProvider;

    public NotificationTemplateService(
        ICommunicationRepository comms,
        IAiProvider? aiProvider = null)
    {
        _comms = comms;
        _aiProvider = aiProvider;
    }

    public async Task<RenderedNotificationContent> RenderAsync(
        string templateKey,
        string? language,
        IReadOnlyDictionary<string, string> variables,
        CancellationToken ct = default)
    {
        var normalizedLang = NormalizeLanguage(language);

        // 1. Check DB CommunicationTemplates first
        var dbTemplate = await _comms.GetTemplateByNameAndLanguageAsync(templateKey, normalizedLang, ct);
        if (dbTemplate != null)
        {
            return new RenderedNotificationContent(
                Substitute(dbTemplate.Subject, variables),
                Substitute(dbTemplate.Body, variables),
                normalizedLang,
                UsedAiTranslation: false);
        }

        // 2. Check built-in stored multilingual templates
        if (BuiltInTemplates.TryGetValue((templateKey, normalizedLang), out var builtIn))
        {
            return new RenderedNotificationContent(
                Substitute(builtIn.Subject, variables),
                Substitute(builtIn.Body, variables),
                normalizedLang,
                UsedAiTranslation: false);
        }

        // 3. Fallback to English stored template
        var (enSubject, enBody) = BuiltInTemplates.TryGetValue((templateKey, "en"), out var enTpl)
            ? enTpl
            : (variables.TryGetValue("title", out var t) ? t : "ReliefHub Notification",
               variables.TryGetValue("message", out var m) ? m : "Operational update from ReliefHub.");

        var renderedSubject = Substitute(enSubject, variables);
        var renderedBody = Substitute(enBody, variables);

        // 4. Optional AI translation through IAiProvider with safe fallback to stored template
        if (normalizedLang != "en" && _aiProvider != null)
        {
            try
            {
                var aiRes = await _aiProvider.AnalyzeRequestAsync(
                    new AiTriageInput("translation", normalizedLang, 1, null, $"Translate to {normalizedLang}: {renderedBody}"),
                    ct);
                if (!aiRes.IsFallback && !string.IsNullOrWhiteSpace(aiRes.Rationale))
                {
                    return new RenderedNotificationContent(renderedSubject, aiRes.Rationale, normalizedLang, UsedAiTranslation: true);
                }
            }
            catch
            {
                // AI translation failed; fall back to stored English template
            }
        }

        return new RenderedNotificationContent(renderedSubject, renderedBody, normalizedLang == "en" ? "en" : "en", UsedAiTranslation: false);
    }

    public static string NormalizeLanguage(string? language)
    {
        if (string.IsNullOrWhiteSpace(language)) return "en";
        var norm = language.Trim().ToLowerInvariant();
        return norm is "en" or "si" or "ta" ? norm : "en";
    }

    private static string Substitute(string template, IReadOnlyDictionary<string, string> variables)
    {
        if (string.IsNullOrEmpty(template) || variables.Count == 0) return template;

        var result = Regex.Replace(template, @"\{\{?([a-zA-Z0-9_]+)\}?\}", match =>
        {
            var key = match.Groups[1].Value;
            foreach (var kv in variables)
            {
                if (string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase))
                    return kv.Value;
            }
            return string.Empty;
        });

        return Regex.Replace(result, @"\s{2,}", " ").Trim();
    }
}
