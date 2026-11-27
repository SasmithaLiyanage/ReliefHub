using Microsoft.Extensions.Configuration;

namespace ReliefHub.Infrastructure.Services.Email;

/// <summary>
/// SMTP settings. Read from the "Email" configuration section, with these environment variables taking precedence:
/// SMTP_HOST, SMTP_PORT, SMTP_USERNAME, SMTP_PASSWORD, EMAIL_FROM (optionally EMAIL_FROM_NAME, SMTP_ENABLE_SSL).
/// Credentials must come from environment variables or a secret store — never commit them to appsettings.
/// </summary>
public class EmailOptions
{
    public string? Host { get; set; }
    public int Port { get; set; } = 587;
    public string? Username { get; set; }
    public string? Password { get; set; }
    public string? From { get; set; }
    public string FromName { get; set; } = "ReliefHub";
    public bool EnableSsl { get; set; } = true;

    /// <summary>
    /// Development only: when set and no SMTP host is configured, emails are written as .eml files to this folder
    /// instead of being sent. Never enable in production — the files contain live reset links.
    /// </summary>
    public string? PickupDirectory { get; set; }

    public bool SmtpConfigured => !string.IsNullOrWhiteSpace(Host) && !string.IsNullOrWhiteSpace(From);

    public static EmailOptions FromConfiguration(IConfiguration config)
    {
        var o = config.GetSection("Email").Get<EmailOptions>() ?? new EmailOptions();

        o.Host = Pick(config["SMTP_HOST"], o.Host);
        o.Username = Pick(config["SMTP_USERNAME"], o.Username);
        o.Password = Pick(config["SMTP_PASSWORD"], o.Password);
        o.From = Pick(config["EMAIL_FROM"], o.From);
        o.FromName = Pick(config["EMAIL_FROM_NAME"], o.FromName) ?? "ReliefHub";

        if (int.TryParse(config["SMTP_PORT"], out var port) && port is > 0 and < 65536)
            o.Port = port;
        if (bool.TryParse(config["SMTP_ENABLE_SSL"], out var ssl))
            o.EnableSsl = ssl;

        return o;
    }

    private static string? Pick(string? env, string? fallback)
        => string.IsNullOrWhiteSpace(env) ? fallback : env.Trim();
}
