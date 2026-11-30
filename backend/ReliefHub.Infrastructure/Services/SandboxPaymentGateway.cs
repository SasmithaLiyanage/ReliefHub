using ReliefHub.Application.Interfaces;

namespace ReliefHub.Infrastructure.Services;

/// <summary>
/// Fake sandbox payment gateway implementing <see cref="IPaymentGateway"/> for monetary donations.
/// Simulates payment authorization deterministically without external card processor calls.
/// </summary>
public class SandboxPaymentGateway : IPaymentGateway
{
    public Task<PaymentChargeResult> ChargeAsync(PaymentChargeRequest request, CancellationToken ct = default)
    {
        if (request.Amount <= 0m)
            return Task.FromResult(new PaymentChargeResult(false, null, "Payment amount must be positive."));

        if (string.Equals(request.PaymentMethodToken, "tok_fail", StringComparison.OrdinalIgnoreCase))
            return Task.FromResult(new PaymentChargeResult(false, null, "Sandbox card authorization declined."));

        var reference = $"SBX-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..10].ToUpperInvariant()}";
        return Task.FromResult(new PaymentChargeResult(true, reference, null));
    }
}
