namespace ReliefHub.Application.Common;

public class JwtOptions
{
    public string Secret { get; set; } = "";      // min 32 chars. Must equal JWT_SECRET in Next.js
    public string Issuer { get; set; } = "ReliefHub";
    public string Audience { get; set; } = "ReliefHubClients";
    public int AccessMinutes { get; set; } = 15;
    public int RefreshDays { get; set; } = 7;
}
