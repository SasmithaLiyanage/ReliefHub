namespace ReliefHub.Application.Common;

/// <summary>Password reset behaviour. Bound from the "PasswordReset" configuration section.</summary>
public class PasswordResetOptions
{
    /// <summary>How long a reset link stays valid.</summary>
    public int TokenLifetimeMinutes { get; set; } = 30;

    /// <summary>Minimum gap between two reset emails for the same account.</summary>
    public int RequestCooldownSeconds { get; set; } = 60;

    /// <summary>Maximum reset emails per account per rolling hour.</summary>
    public int MaxRequestsPerHour { get; set; } = 5;

    /// <summary>Public base URL of the web app, used to build the reset link (e.g. https://app.example.org).</summary>
    public string FrontendBaseUrl { get; set; } = "http://localhost:3000";
}
