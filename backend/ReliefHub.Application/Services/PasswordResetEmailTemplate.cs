using System.Net;
using ReliefHub.Application.Interfaces;

namespace ReliefHub.Application.Services;

/// <summary>Builds the branded "Reset Your ReliefHub Password" email (HTML + plain text).</summary>
public static class PasswordResetEmailTemplate
{
    public const string Subject = "Reset Your ReliefHub Password";

    private const string Navy = "#22234A";
    private const string Orange = "#E2620E";
    private const string Red = "#E52020";

    public static EmailMessage Build(string to, string resetUrl, int lifetimeMinutes)
    {
        var url = WebUtility.HtmlEncode(resetUrl);
        var expiry = lifetimeMinutes == 1 ? "1 minute" : $"{lifetimeMinutes} minutes";

        var html = $@"<!DOCTYPE html>
<html lang=""en"">
<head>
<meta charset=""utf-8"">
<meta name=""viewport"" content=""width=device-width, initial-scale=1"">
<meta name=""color-scheme"" content=""light"">
<title>{Subject}</title>
</head>
<body style=""margin:0;padding:0;background:#F4F4F8;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,Helvetica,Arial,sans-serif;color:{Navy};"">
<table role=""presentation"" width=""100%"" cellpadding=""0"" cellspacing=""0"" style=""background:#F4F4F8;padding:32px 12px;"">
  <tr><td align=""center"">
    <table role=""presentation"" width=""100%"" cellpadding=""0"" cellspacing=""0"" style=""max-width:560px;background:#FFFFFF;border-radius:16px;overflow:hidden;box-shadow:0 10px 30px rgba(34,35,74,0.08);"">
      <tr><td style=""height:6px;background:{Red};background-image:linear-gradient(135deg,{Red} 0%,{Orange} 100%);font-size:0;line-height:0;"">&nbsp;</td></tr>
      <tr><td style=""padding:28px 36px 8px 36px;"">
        <span style=""font-size:20px;font-weight:800;letter-spacing:-0.3px;color:{Navy};"">Relief<span style=""color:{Orange};"">Hub</span></span>
      </td></tr>
      <tr><td style=""padding:12px 36px 0 36px;"">
        <h1 style=""margin:0 0 16px 0;font-size:22px;line-height:1.3;color:{Navy};"">{Subject}</h1>
        <p style=""margin:0 0 14px 0;font-size:15px;line-height:1.6;"">Hello,</p>
        <p style=""margin:0 0 24px 0;font-size:15px;line-height:1.6;"">We received a request to reset your ReliefHub account password. Click the button below to create a new password.</p>
      </td></tr>
      <tr><td align=""center"" style=""padding:0 36px 24px 36px;"">
        <a href=""{url}"" style=""display:inline-block;background:{Orange};color:#FFFFFF;text-decoration:none;font-weight:700;font-size:15px;padding:14px 32px;border-radius:999px;"">Reset Password</a>
      </td></tr>
      <tr><td style=""padding:0 36px 8px 36px;"">
        <p style=""margin:0 0 14px 0;font-size:13px;line-height:1.6;color:#5B5C7A;"">This link expires in {expiry} and can only be used once.</p>
        <p style=""margin:0 0 14px 0;font-size:15px;line-height:1.6;"">If you did not request this change, you can safely ignore this email.</p>
        <p style=""margin:0 0 28px 0;font-size:15px;line-height:1.6;"">Regards,<br>ReliefHub Team</p>
      </td></tr>
      <tr><td style=""padding:18px 36px 26px 36px;border-top:1px solid #ECECF2;"">
        <p style=""margin:0;font-size:12px;line-height:1.6;color:#8A8BA3;"">If the button doesn't work, copy and paste this link into your browser:<br>
        <a href=""{url}"" style=""color:{Orange};word-break:break-all;"">{url}</a></p>
      </td></tr>
    </table>
  </td></tr>
</table>
</body>
</html>";

        var text = $@"Hello,

We received a request to reset your ReliefHub account password. Click the button below to create a new password.

Reset Password: {resetUrl}

This link expires in {expiry} and can only be used once.

If you did not request this change, you can safely ignore this email.

Regards,
ReliefHub Team";

        return new EmailMessage(to, Subject, html, text);
    }
}
