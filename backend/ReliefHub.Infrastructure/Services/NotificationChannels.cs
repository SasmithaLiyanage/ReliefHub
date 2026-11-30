using System.Net;
using System.Net.Http.Headers;
using System.Net.Mail;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Infrastructure.Services;

/// <summary>Configuration options for email (SMTP / SendGrid) and SMS (Twilio sandbox) notification channels.</summary>
public class NotificationOptions
{
    public EmailChannelOptions Email { get; set; } = new();
    public SmsChannelOptions Sms { get; set; } = new();
}

public class EmailChannelOptions
{
    public bool UseSandbox { get; set; } = true;
    public string? SendGridApiKey { get; set; }
    public string? SmtpHost { get; set; }
    public int SmtpPort { get; set; } = 587;
    public string? SmtpUser { get; set; }
    public string? SmtpPassword { get; set; }
    public string FromEmail { get; set; } = "noreply@reliefhub.org";
    public string FromName { get; set; } = "ReliefHub Sri Lanka";
}

public class SmsChannelOptions
{
    public bool UseSandbox { get; set; } = true;
    public string? TwilioAccountSid { get; set; }
    public string? TwilioAuthToken { get; set; }
    public string FromNumber { get; set; } = "+94112000117";
}

/// <summary>Email delivery channel supporting SendGrid HTTP API, SMTP, or configured sandbox logging.</summary>
public class EmailNotificationChannel : INotificationChannel
{
    private readonly HttpClient _http;
    private readonly EmailChannelOptions _options;
    private readonly ILogger<EmailNotificationChannel> _logger;

    public EmailNotificationChannel(
        HttpClient http,
        IOptions<NotificationOptions> options,
        ILogger<EmailNotificationChannel> logger)
    {
        _http = http;
        _options = options.Value.Email;
        _logger = logger;
    }

    public NotificationChannel Channel => NotificationChannel.Email;

    public async Task<ChannelSendResult> SendAsync(NotificationDispatchRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.RecipientEmail))
            return new ChannelSendResult(false, null, "Recipient email address is missing.");

        if (!string.IsNullOrWhiteSpace(_options.SendGridApiKey))
        {
            var payload = new
            {
                personalizations = new[] { new { to = new[] { new { email = request.RecipientEmail } } } },
                from = new { email = _options.FromEmail, name = _options.FromName },
                subject = request.Subject,
                content = new[] { new { type = "text/plain", value = request.Body } }
            };

            using var msg = new HttpRequestMessage(HttpMethod.Post, "https://api.sendgrid.com/v3/mail/send");
            msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.SendGridApiKey);
            msg.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

            var resp = await _http.SendAsync(msg, ct);
            if (!resp.IsSuccessStatusCode)
                return new ChannelSendResult(false, null, $"SendGrid returned {(int)resp.StatusCode}");

            var msgId = resp.Headers.TryGetValues("X-Message-Id", out var vals) ? vals.FirstOrDefault() : $"sg-{Guid.NewGuid():N}";
            return new ChannelSendResult(true, msgId);
        }

        if (!string.IsNullOrWhiteSpace(_options.SmtpHost))
        {
            using var client = new SmtpClient(_options.SmtpHost, _options.SmtpPort)
            {
                EnableSsl = true,
                Credentials = string.IsNullOrWhiteSpace(_options.SmtpUser)
                    ? CredentialCache.DefaultNetworkCredentials
                    : new NetworkCredential(_options.SmtpUser, _options.SmtpPassword)
            };

            using var mail = new MailMessage(_options.FromEmail, request.RecipientEmail, request.Subject, request.Body);
            await client.SendMailAsync(mail, ct);
            return new ChannelSendResult(true, $"smtp-{Guid.NewGuid():N}");
        }

        // Sandbox logging mode when SMTP/SendGrid is unconfigured
        _logger.LogInformation("[EmailSandbox] To={Email} Lang={Lang} Subject={Subject}",
            request.RecipientEmail, request.Language, request.Subject);
        return new ChannelSendResult(true, $"email-sandbox-{Guid.NewGuid():N}");
    }

    public NotificationChannelHealth GetHealth()
    {
        var configured = !string.IsNullOrWhiteSpace(_options.SendGridApiKey) || !string.IsNullOrWhiteSpace(_options.SmtpHost);
        return new NotificationChannelHealth(
            "svc-email",
            "Email Service (SMTP / SendGrid)",
            "operational",
            configured ? 85 : 12,
            configured ? null : "Running in local Email sandbox logging mode.");
    }
}

/// <summary>SMS delivery channel supporting Twilio REST API or sandbox logging.</summary>
public class SmsNotificationChannel : INotificationChannel
{
    private readonly HttpClient _http;
    private readonly SmsChannelOptions _options;
    private readonly ILogger<SmsNotificationChannel> _logger;

    public SmsNotificationChannel(
        HttpClient http,
        IOptions<NotificationOptions> options,
        ILogger<SmsNotificationChannel> logger)
    {
        _http = http;
        _options = options.Value.Sms;
        _logger = logger;
    }

    public NotificationChannel Channel => NotificationChannel.Sms;

    public async Task<ChannelSendResult> SendAsync(NotificationDispatchRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.RecipientPhone))
            return new ChannelSendResult(false, null, "Recipient phone number is missing.");

        if (!string.IsNullOrWhiteSpace(_options.TwilioAccountSid) && !string.IsNullOrWhiteSpace(_options.TwilioAuthToken))
        {
            var url = $"https://api.twilio.com/2010-04-01/Accounts/{_options.TwilioAccountSid}/Messages.json";
            using var msg = new HttpRequestMessage(HttpMethod.Post, url);
            var auth = Convert.ToBase64String(Encoding.ASCII.GetBytes($"{_options.TwilioAccountSid}:{_options.TwilioAuthToken}"));
            msg.Headers.Authorization = new AuthenticationHeaderValue("Basic", auth);
            msg.Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["To"] = request.RecipientPhone,
                ["From"] = _options.FromNumber,
                ["Body"] = $"{request.Subject}: {request.Body}"
            });

            var resp = await _http.SendAsync(msg, ct);
            if (!resp.IsSuccessStatusCode)
                return new ChannelSendResult(false, null, $"Twilio returned {(int)resp.StatusCode}");

            return new ChannelSendResult(true, $"twilio-{Guid.NewGuid():N}");
        }

        _logger.LogInformation("[SmsSandbox] To={Phone} Lang={Lang} Message={Subject}",
            request.RecipientPhone, request.Language, request.Subject);
        return new ChannelSendResult(true, $"sms-sandbox-{Guid.NewGuid():N}");
    }

    public NotificationChannelHealth GetHealth()
    {
        var configured = !string.IsNullOrWhiteSpace(_options.TwilioAccountSid);
        return new NotificationChannelHealth(
            "svc-sms",
            "SMS Gateway (Twilio / Sandbox)",
            "operational",
            configured ? 110 : 10,
            configured ? null : "Running in local SMS sandbox logging mode.");
    }
}

/// <summary>In-app notification channel delivering persisted notifications to user inbox feeds.</summary>
public class InAppNotificationChannel : INotificationChannel
{
    public NotificationChannel Channel => NotificationChannel.InApp;

    public Task<ChannelSendResult> SendAsync(NotificationDispatchRequest request, CancellationToken ct = default)
        => Task.FromResult(new ChannelSendResult(true, $"inapp-{request.NotificationId:N}"));

    public NotificationChannelHealth GetHealth() =>
        new("svc-inapp", "In-App Notification Feed", "operational", 5, null);
}

/// <summary>Push notification channel delivering alert notifications.</summary>
public class PushNotificationChannel : INotificationChannel
{
    private readonly ILogger<PushNotificationChannel> _logger;
    public PushNotificationChannel(ILogger<PushNotificationChannel> logger) => _logger = logger;

    public NotificationChannel Channel => NotificationChannel.Push;

    public Task<ChannelSendResult> SendAsync(NotificationDispatchRequest request, CancellationToken ct = default)
    {
        _logger.LogInformation("[PushSandbox] User={UserId} Subject={Subject}", request.RecipientUserId, request.Subject);
        return Task.FromResult(new ChannelSendResult(true, $"push-{request.NotificationId:N}"));
    }

    public NotificationChannelHealth GetHealth() =>
        new("svc-push", "Push Notification Service", "operational", 8, null);
}
