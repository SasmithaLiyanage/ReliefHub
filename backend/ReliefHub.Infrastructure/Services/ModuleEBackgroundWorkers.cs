using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ReliefHub.Application.Common;
using ReliefHub.Application.Interfaces;
using ReliefHub.Infrastructure.Persistence;

namespace ReliefHub.Infrastructure.Services;

/// <summary>
/// Background worker that captures operational <see cref="Domain.Entities.KpiSnapshot"/> metrics hourly.
/// </summary>
public class KpiSnapshotHostedService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<KpiSnapshotHostedService> _logger;

    public KpiSnapshotHostedService(IServiceScopeFactory scopeFactory, ILogger<KpiSnapshotHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("KpiSnapshotHostedService started.");

        // Short startup delay so DB migration/seeding completes first
        try { await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken); }
        catch (OperationCanceledException) { return; }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var analytics = scope.ServiceProvider.GetRequiredService<IAnalyticsService>();
                await analytics.CaptureHourlySnapshotsAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "Hourly KPI snapshot capture failed.");
            }

            try { await Task.Delay(TimeSpan.FromHours(1), stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }
}

/// <summary>
/// Background worker that processes notification-triggering outbox events and retries pending notifications.
/// </summary>
public class NotificationWorkerHostedService : BackgroundService
{
    private static readonly string[] HandledTypes =
    [
        EventTypes.RequestStatusChanged,
        "ResourceAllocated",
        "ShelterAllocationCreated",
        "ShelterOccupancyChanged",
        "AnnouncementPublished"
    ];

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<NotificationWorkerHostedService> _logger;

    public NotificationWorkerHostedService(IServiceScopeFactory scopeFactory, ILogger<NotificationWorkerHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("NotificationWorkerHostedService started.");

        try { await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken); }
        catch (OperationCanceledException) { return; }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessCycleAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "Notification worker cycle failed.");
            }

            try { await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }

    public async Task ProcessCycleAsync(CancellationToken ct = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var notifications = scope.ServiceProvider.GetRequiredService<INotificationService>();

        var pendingEvents = await db.OutboxMessages
            .Where(m => m.ProcessedAtUtc == null &&
                        HandledTypes.Contains(m.Type) &&
                        (m.NextAttemptAtUtc == null || m.NextAttemptAtUtc <= DateTime.UtcNow))
            .OrderBy(m => m.OccurredAtUtc)
            .Take(20)
            .ToListAsync(ct);

        foreach (var msg in pendingEvents)
        {
            try
            {
                await notifications.HandleDomainEventAsync(msg.Type, msg.PayloadJson, ct);
                msg.ProcessedAtUtc = DateTime.UtcNow;
                msg.LastError = null;
            }
            catch (Exception ex)
            {
                msg.AttemptCount++;
                msg.LastError = ex.Message;
                msg.NextAttemptAtUtc = DateTime.UtcNow.AddSeconds(Math.Min(300, Math.Pow(2, msg.AttemptCount)));
            }
        }

        if (pendingEvents.Count > 0)
            await db.SaveChangesAsync(ct);

        await notifications.RetryPendingNotificationsAsync(ct);
    }
}
