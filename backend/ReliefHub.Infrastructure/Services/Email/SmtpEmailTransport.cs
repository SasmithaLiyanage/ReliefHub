using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;
using Microsoft.Extensions.Logging;
using ReliefHub.Application.Interfaces;

namespace ReliefHub.Infrastructure.Services.Email;

/// <summary>Delivers an email immediately over SMTP (System.Net.Mail — no extra packages).</summary>
public interface IEmailTransport
{
    Task DeliverAsync(EmailMessage message, CancellationToken ct = default);
}

/// <summary>
/// SMTP transport. Logs only outcome and subject — never the recipient's body, links or tokens.
/// If SMTP isn't configured it falls back to a development pickup folder, or skips delivery with a warning.
/// </summary>
public class SmtpEmailTransport : IEmailTransport
{
    private readonly EmailOptions _options;
    private readonly ILogger<SmtpEmailTransport> _logger;

    public SmtpEmailTransport(EmailOptions options, ILogger<SmtpEmailTransport> logger)
    {
        _options = options;
        _logger = logger;
    }

    public async Task DeliverAsync(EmailMessage message, CancellationToken ct = default)
    {
        if (!_options.SmtpConfigured && string.IsNullOrWhiteSpace(_options.PickupDirectory))
        {
            _logger.LogWarning(
                "Email delivery is not configured (set SMTP_HOST and EMAIL_FROM). Email '{Subject}' was not sent.",
                message.Subject);
            return;
        }

        using var mail = BuildMessage(message);
        using var client = BuildClient();
        await client.SendMailAsync(mail, ct);
        _logger.LogInformation("Email '{Subject}' delivered via {Mode}.",
            message.Subject, _options.SmtpConfigured ? "SMTP" : "pickup directory");
    }

    private MailMessage BuildMessage(EmailMessage message)
    {
        var fromAddress = _options.From ?? "no-reply@reliefhub.local";
        var mail = new MailMessage
        {
            From = new MailAddress(fromAddress, _options.FromName, Encoding.UTF8),
            Subject = message.Subject,
            SubjectEncoding = Encoding.UTF8,
            BodyEncoding = Encoding.UTF8,
            Body = message.TextBody,
            IsBodyHtml = false
        };
        mail.To.Add(new MailAddress(message.To));
        mail.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(
            message.HtmlBody, Encoding.UTF8, MediaTypeNames.Text.Html));
        return mail;
    }

    private SmtpClient BuildClient()
    {
        if (!_options.SmtpConfigured)
        {
            Directory.CreateDirectory(_options.PickupDirectory!);
            return new SmtpClient
            {
                DeliveryMethod = SmtpDeliveryMethod.SpecifiedPickupDirectory,
                PickupDirectoryLocation = Path.GetFullPath(_options.PickupDirectory!)
            };
        }

        var client = new SmtpClient(_options.Host, _options.Port)
        {
            EnableSsl = _options.EnableSsl,
            DeliveryMethod = SmtpDeliveryMethod.Network,
            Timeout = 15000
        };
        if (!string.IsNullOrWhiteSpace(_options.Username))
            client.Credentials = new NetworkCredential(_options.Username, _options.Password);
        return client;
    }
}
