using System.Globalization;
using System.Text;
using ReliefHub.Application.Common;
using ReliefHub.Application.DTOs.Analytics;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.Services;

/// <summary>
/// Application service computing real-time KPIs, analytics breakdowns,
/// KPI snapshot timeseries, moving-average / exponential-smoothing demand forecasts,
/// CSV exports, and Situation Reports (SitRep) with AI fallback.
/// </summary>
public class AnalyticsService : IAnalyticsService
{
    private readonly IAnalyticsRepository _analytics;
    private readonly IAdminRepository _adminRepo;
    private readonly IUserRepository _users;
    private readonly IAuditService _audit;
    private readonly IUnitOfWork _uow;
    private readonly IAiProvider? _aiProvider;

    public AnalyticsService(
        IAnalyticsRepository analytics,
        IAdminRepository adminRepo,
        IUserRepository users,
        IAuditService audit,
        IUnitOfWork uow,
        IAiProvider? aiProvider = null)
    {
        _analytics = analytics;
        _adminRepo = adminRepo;
        _users = users;
        _audit = audit;
        _uow = uow;
        _aiProvider = aiProvider;
    }

    public async Task<KpiDataDto> GetKpisAsync(Guid? crisisEventId = null, CancellationToken ct = default)
    {
        var requests = await _analytics.ListRequestsAsync(crisisEventId, ct);
        var inventory = await _analytics.ListInventoryItemsAsync(crisisEventId, ct);
        var shelters = await _analytics.ListSheltersAsync(crisisEventId, ct);
        var decisions = await _analytics.ListHumanDecisionsAsync(ct);
        var recs = await _analytics.ListAiRecommendationsAsync(ct);

        return ComputeKpis(requests, inventory, shelters, decisions, recs, DateTime.UtcNow);
    }

    public async Task<AnalyticsOverviewDto> GetOverviewAsync(string range = "7d", Guid? crisisEventId = null, CancellationToken ct = default)
    {
        var days = ParseRangeDays(range);
        var now = DateTime.UtcNow;
        var since = now.Date.AddDays(-(days - 1));

        var requests = await _analytics.ListRequestsAsync(crisisEventId, ct);
        var inventory = await _analytics.ListInventoryItemsAsync(crisisEventId, ct);
        var resourceTypes = await _analytics.ListResourceTypesAsync(ct);
        var shelters = await _analytics.ListSheltersAsync(crisisEventId, ct);
        var decisions = await _analytics.ListHumanDecisionsAsync(ct);
        var recs = await _analytics.ListAiRecommendationsAsync(ct);

        var kpis = ComputeKpis(requests, inventory, shelters, decisions, recs, now);

        var totalRequests = requests.Count;
        var byCategory = requests
            .GroupBy(r => r.Category)
            .Select(g => new CategoryCountDto(
                g.Key.ToString().ToLowerInvariant(),
                g.Count(),
                totalRequests > 0 ? Math.Round(g.Count() * 100m / totalRequests, 1) : 0m))
            .OrderByDescending(c => c.Count)
            .ToList();

        var byStatus = requests
            .GroupBy(r => r.Status)
            .Select(g => new StatusCountDto(ToSnakeCase(g.Key.ToString()), g.Count()))
            .OrderByDescending(s => s.Count)
            .ToList();

        var byDay = Enumerable.Range(0, days)
            .Select(offset =>
            {
                var day = since.AddDays(offset);
                var next = day.AddDays(1);
                var intake = requests.Count(r => r.CreatedAtUtc >= day && r.CreatedAtUtc < next);
                var resolved = requests.Count(r =>
                    (r.Status == RequestStatus.Closed || r.Status == RequestStatus.Delivered) &&
                    ((r.ClosedAtUtc ?? r.UpdatedAtUtc) >= day && (r.ClosedAtUtc ?? r.UpdatedAtUtc) < next));
                return new DailyIntakeDto(day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), intake, resolved);
            })
            .ToList();

        var rtMap = resourceTypes.ToDictionary(rt => rt.Id);
        var stockVelocity = inventory
            .GroupBy(i => rtMap.TryGetValue(i.ResourceTypeId, out var rt) ? rt.Category.ToString().ToLowerInvariant() : "other")
            .Select(g =>
            {
                var total = g.Sum(x => x.QuantityTotal);
                var reserved = g.Sum(x => x.QuantityReserved);
                var pct = total > 0m ? Math.Round(reserved * 100m / total, 1) : 0m;
                return new StockVelocityDto(g.Key, total, reserved, pct);
            })
            .OrderByDescending(s => s.UtilisationPct)
            .ToList();

        return new AnalyticsOverviewDto(
            kpis,
            byCategory,
            byStatus,
            byDay,
            stockVelocity,
            totalRequests,
            kpis.OpenCases,
            kpis.AvgResponseTimeHrs,
            kpis.ResourceUtilisation,
            kpis.ShelterOccupancyRate,
            kpis.AiOverrideRate);
    }

    public async Task<IReadOnlyList<TimeseriesPointDto>> GetTimeseriesAsync(
        string metric,
        Guid? crisisEventId = null,
        int days = 7,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(metric))
            throw new AppException(400, "Query parameter 'metric' is required.");

        var normalizedMetric = metric.Trim().ToLowerInvariant();
        var lookback = Math.Clamp(days, 1, 90);
        var since = DateTime.UtcNow.AddDays(-lookback);

        var snapshots = await _analytics.ListSnapshotsAsync(normalizedMetric, crisisEventId, since, ct);
        if (snapshots.Count > 0)
        {
            return snapshots
                .OrderBy(s => s.CapturedAtUtc)
                .Select(s => new TimeseriesPointDto(s.CapturedAtUtc, s.MetricName, s.Value, s.CrisisEventId))
                .ToList();
        }

        // Compute current point if background job has not yet written snapshots for this metric
        var kpis = await GetKpisAsync(crisisEventId, ct);
        var currentVal = normalizedMetric switch
        {
            "open_cases" or "unresolved_cases" => kpis.OpenCases,
            "avg_response_time_hrs" or "response_time" => kpis.AvgResponseTimeHrs,
            "resource_utilisation" => kpis.ResourceUtilisation,
            "shelter_occupancy_rate" => kpis.ShelterOccupancyRate,
            "ai_override_rate" => kpis.AiOverrideRate,
            _ => kpis.OpenCases
        };

        return new[] { new TimeseriesPointDto(DateTime.UtcNow, normalizedMetric, currentVal, crisisEventId) };
    }

    public async Task<IReadOnlyList<DemandForecastDto>> GetForecastAsync(
        string? category = null,
        int horizonDays = 14,
        CancellationToken ct = default)
    {
        var requests = await _analytics.ListRequestsAsync(null, ct);
        var now = DateTime.UtcNow.Date;
        var days = Math.Clamp(horizonDays, 1, 30);

        IEnumerable<AssistanceRequest> filtered = requests;
        if (!string.IsNullOrWhiteSpace(category) && Enum.TryParse<RequestCategory>(category.Trim(), true, out var parsedCat))
        {
            filtered = filtered.Where(r => r.Category == parsedCat);
        }

        var filteredList = filtered.ToList();

        // Build 14 days of historical daily demand (past 14 days up to yesterday/today)
        const int historyWindow = 14;
        var historyCounts = new List<decimal>(historyWindow);
        for (var i = historyWindow - 1; i >= 0; i--)
        {
            var day = now.AddDays(-i);
            var next = day.AddDays(1);
            var count = filteredList.Count(r => r.CreatedAtUtc >= day && r.CreatedAtUtc < next);
            historyCounts.Add(count);
        }

        // Exponential smoothing (alpha = 0.35) + 7-day Simple Moving Average blend
        const decimal alpha = 0.35m;
        decimal smoothed = historyCounts.Count > 0 ? historyCounts[0] : 0m;
        var smoothedSeries = new List<decimal>(historyCounts.Count);
        foreach (var actual in historyCounts)
        {
            smoothed = alpha * actual + (1m - alpha) * smoothed;
            smoothedSeries.Add(smoothed);
        }

        var sma7 = historyCounts.TakeLast(7).DefaultIfEmpty(0m).Average();
        var baselineForecast = Math.Round((smoothed * 0.6m) + (sma7 * 0.4m), 2);
        var mean = historyCounts.DefaultIfEmpty(0m).Average();
        var variance = historyCounts.Count > 0
            ? historyCounts.Average(x => (double)((x - mean) * (x - mean)))
            : 0d;
        var stdDev = (decimal)Math.Sqrt(variance);
        var margin = Math.Max(1m, Math.Round(1.28m * stdDev, 1));

        // Return 14 points spanning past 7 days (with actuals) + next 7 days (forecasts) or full horizonDays
        var pastDays = Math.Min(7, days / 2);
        var result = new List<DemandForecastDto>(days);

        for (var i = 0; i < days; i++)
        {
            var offset = i - pastDays;
            var targetDate = now.AddDays(offset);
            var dateStr = targetDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

            if (offset <= 0)
            {
                var histIdx = historyWindow - 1 + offset;
                var actual = histIdx >= 0 && histIdx < historyCounts.Count ? historyCounts[histIdx] : 0m;
                var pred = histIdx >= 0 && histIdx < smoothedSeries.Count ? Math.Round(smoothedSeries[histIdx], 1) : baselineForecast;
                result.Add(new DemandForecastDto(
                    dateStr,
                    pred,
                    actual,
                    Math.Max(0m, Math.Round(pred - margin, 1)),
                    Math.Round(pred + margin, 1),
                    category?.ToLowerInvariant()));
            }
            else
            {
                // Mild trend damping over future horizon
                var pred = Math.Max(0m, Math.Round(baselineForecast + (offset * 0.05m * (smoothed - sma7)), 1));
                var expandingMargin = Math.Round(margin * (1m + (offset * 0.08m)), 1);
                result.Add(new DemandForecastDto(
                    dateStr,
                    pred,
                    null,
                    Math.Max(0m, Math.Round(pred - expandingMargin, 1)),
                    Math.Round(pred + expandingMargin, 1),
                    category?.ToLowerInvariant()));
            }
        }

        return result;
    }

    public async Task<(byte[] Content, string FileName)> ExportCsvAsync(Guid? crisisEventId = null, CancellationToken ct = default)
    {
        var requests = await _analytics.ListRequestsAsync(crisisEventId, ct);
        var sb = new StringBuilder();
        sb.AppendLine("ReferenceNumber,Category,Priority,Status,District,Province,PeopleAffected,CreatedAtUtc,UpdatedAtUtc");

        foreach (var r in requests.OrderByDescending(x => x.CreatedAtUtc))
        {
            sb.AppendLine(string.Join(",",
                EscapeCsv(r.ReferenceNumber),
                EscapeCsv(r.Category.ToString()),
                EscapeCsv(r.Priority.ToString()),
                EscapeCsv(r.Status.ToString()),
                EscapeCsv(r.District ?? string.Empty),
                EscapeCsv(r.Province ?? string.Empty),
                r.PeopleAffected.ToString(CultureInfo.InvariantCulture),
                r.CreatedAtUtc.ToString("O", CultureInfo.InvariantCulture),
                r.UpdatedAtUtc.ToString("O", CultureInfo.InvariantCulture)));
        }

        var fileName = $"reliefhub-analytics-{DateTime.UtcNow:yyyyMMdd-HHmm}.csv";
        return (Encoding.UTF8.GetBytes(sb.ToString()), fileName);
    }

    public async Task<SitrepResponseDto> GenerateSitrepAsync(Guid actorId, GenerateSitrepRequest req, string? ip, CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(_users, actorId, ct, UserRole.EmergencyCoordinator);

        CrisisEvent? crisis = null;
        if (req.CrisisEventId.HasValue)
        {
            crisis = await _adminRepo.GetCrisisByIdAsync(req.CrisisEventId.Value, ct)
                ?? throw new AppException(404, "Crisis event not found.");
        }

        var overview = await GetOverviewAsync("7d", req.CrisisEventId, ct);
        var crisisName = crisis?.Name ?? "National ReliefHub Operations";
        var now = DateTime.UtcNow;

        var fallbackSummary = BuildDeterministicSitrep(crisisName, crisis?.District, overview);
        var summaryText = fallbackSummary;
        var isAiFallback = true;

        if (_aiProvider != null)
        {
            try
            {
                var aiRes = await _aiProvider.AnalyzeRequestAsync(
                    new AiTriageInput(
                        "sitrep",
                        "high",
                        crisis?.AffectedPopulation ?? overview.TotalRequests,
                        crisis?.District ?? "Sri Lanka",
                        $"Generate operational SitRep for {crisisName}. OpenCases={overview.UnresolvedCases}, Critical={overview.Kpis.CriticalCases}, ShelterOccupancy={overview.ShelterOccupancyRate}%, ResourceUtilisation={overview.ResourceUtilisation}%."),
                    ct);

                if (!aiRes.IsFallback && !string.IsNullOrWhiteSpace(aiRes.Rationale))
                {
                    summaryText = $"{aiRes.Rationale}\n\n{fallbackSummary}";
                    isAiFallback = false;
                }
            }
            catch
            {
                // Graceful deterministic template fallback
                isAiFallback = true;
            }
        }

        await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "SITREP_GENERATED", "CrisisEvent", crisis?.Id.ToString() ?? "ALL",
                $"Generated Situation Report for '{crisisName}' (AiFallback={isAiFallback}).",
                isAiRelated: !isAiFallback,
                ip: ip, ct: innerCt);
            await _uow.SaveChangesAsync(innerCt);
        }, ct);

        return new SitrepResponseDto(
            crisis?.Id,
            crisisName,
            $"ReliefHub Situation Report — {crisisName} ({now:yyyy-MM-dd HH:mm} UTC)",
            summaryText,
            now,
            isAiFallback);
    }

    public async Task CaptureHourlySnapshotsAsync(CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var requests = await _analytics.ListRequestsAsync(null, ct);
        var inventory = await _analytics.ListInventoryItemsAsync(null, ct);
        var shelters = await _analytics.ListSheltersAsync(null, ct);
        var decisions = await _analytics.ListHumanDecisionsAsync(ct);
        var recs = await _analytics.ListAiRecommendationsAsync(ct);
        var crises = await _adminRepo.ListCrisesAsync(ct);

        var snapshots = new List<KpiSnapshot>();

        void AddSnapshotSet(Guid? crisisId, KpiDataDto kpi)
        {
            snapshots.Add(new KpiSnapshot { CapturedAtUtc = now, CrisisEventId = crisisId, MetricName = "open_cases", Value = kpi.OpenCases });
            snapshots.Add(new KpiSnapshot { CapturedAtUtc = now, CrisisEventId = crisisId, MetricName = "avg_response_time_hrs", Value = kpi.AvgResponseTimeHrs });
            snapshots.Add(new KpiSnapshot { CapturedAtUtc = now, CrisisEventId = crisisId, MetricName = "resource_utilisation", Value = kpi.ResourceUtilisation });
            snapshots.Add(new KpiSnapshot { CapturedAtUtc = now, CrisisEventId = crisisId, MetricName = "shelter_occupancy_rate", Value = kpi.ShelterOccupancyRate });
            snapshots.Add(new KpiSnapshot { CapturedAtUtc = now, CrisisEventId = crisisId, MetricName = "ai_override_rate", Value = kpi.AiOverrideRate });
        }

        AddSnapshotSet(null, ComputeKpis(requests, inventory, shelters, decisions, recs, now));

        foreach (var crisis in crises.Where(c => c.Status == CrisisStatus.Active))
        {
            var cReq = requests.Where(r => r.CrisisEventId == crisis.Id).ToList();
            var cInv = inventory.Where(i => i.CrisisEventId == crisis.Id).ToList();
            var cShl = shelters.Where(s => s.CrisisEventId == crisis.Id).ToList();
            AddSnapshotSet(crisis.Id, ComputeKpis(cReq, cInv, cShl, decisions, recs, now));
        }

        await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            await _analytics.AddSnapshotsAsync(snapshots, innerCt);
            await _uow.SaveChangesAsync(innerCt);
        }, ct);
    }

    internal static KpiDataDto ComputeKpis(
        IReadOnlyList<AssistanceRequest> requests,
        IReadOnlyList<InventoryItem> inventory,
        IReadOnlyList<Shelter> shelters,
        IReadOnlyList<HumanDecision> decisions,
        IReadOnlyList<AiRecommendation> recommendations,
        DateTime nowUtc)
    {
        var today = nowUtc.Date;

        static bool IsTerminal(RequestStatus s) =>
            s is RequestStatus.Closed or RequestStatus.Delivered or RequestStatus.Rejected or RequestStatus.Merged;

        var open = requests.Where(r => !IsTerminal(r.Status)).ToList();
        var openCases = open.Count;
        var overdueCases = open.Count(r => r.DueByUtc.HasValue && r.DueByUtc.Value < nowUtc);
        var escalatedCases = requests.Count(r => r.Status == RequestStatus.Escalated);
        var criticalCases = open.Count(r => r.Priority == Priority.Critical);

        var progressed = requests
            .Where(r => r.Status != RequestStatus.Submitted && (r.ClosedAtUtc.HasValue || r.UpdatedAtUtc > r.CreatedAtUtc))
            .Select(r => Math.Max(0d, ((r.ClosedAtUtc ?? r.UpdatedAtUtc) - r.CreatedAtUtc).TotalHours))
            .ToList();
        var avgResponseHrs = progressed.Count > 0 ? Math.Round((decimal)progressed.Average(), 2) : 0m;

        var totalStock = inventory.Sum(i => i.QuantityTotal);
        var reservedStock = inventory.Sum(i => i.QuantityReserved);
        var resourceUtil = totalStock > 0m ? Math.Round(reservedStock * 100m / totalStock, 1) : 0m;

        var activeShelters = shelters.Where(s => s.Status != ShelterStatus.Closed && s.Capacity > 0).ToList();
        var totalCap = activeShelters.Sum(s => s.Capacity);
        var totalOcc = activeShelters.Sum(s => s.CurrentOccupancy);
        var shelterOcc = totalCap > 0 ? Math.Round(totalOcc * 100m / totalCap, 1) : 0m;

        decimal aiOverrideRate;
        if (decisions.Count > 0)
        {
            var overrides = decisions.Count(d => d.Decision is DecisionType.Modify or DecisionType.Reject);
            aiOverrideRate = Math.Round(overrides * 100m / decisions.Count, 1);
        }
        else if (recommendations.Count > 0)
        {
            var overrides = recommendations.Count(r => r.Status is RecommendationStatus.Modified or RecommendationStatus.Rejected);
            aiOverrideRate = Math.Round(overrides * 100m / recommendations.Count, 1);
        }
        else
        {
            aiOverrideRate = 0m;
        }

        var resolvedToday = requests.Count(r =>
            r.Status is RequestStatus.Closed or RequestStatus.Delivered &&
            (r.ClosedAtUtc ?? r.UpdatedAtUtc).Date == today);
        var newToday = requests.Count(r => r.CreatedAtUtc.Date == today);

        return new KpiDataDto(
            openCases,
            overdueCases,
            escalatedCases,
            criticalCases,
            avgResponseHrs,
            resourceUtil,
            shelterOcc,
            aiOverrideRate,
            resolvedToday,
            newToday);
    }

    private static string BuildDeterministicSitrep(string crisisName, string? district, AnalyticsOverviewDto overview)
    {
        var topCategories = string.Join(", ", overview.RequestsByCategory.Take(3).Select(c => $"{c.Category} ({c.Count})"));
        return
            $"1. Executive Summary ({crisisName}{(string.IsNullOrWhiteSpace(district) ? "" : $" - {district}")}): " +
            $"Total assistance requests stand at {overview.TotalRequests}, with {overview.UnresolvedCases} open cases ({overview.Kpis.CriticalCases} critical, {overview.Kpis.OverdueCases} overdue). " +
            $"Mean response time is {overview.AvgResponseTimeHrs:N1} hrs.\n" +
            $"2. Shelter & Resource Posture: Shelter network occupancy is {overview.ShelterOccupancyRate:N1}%, and relief inventory utilisation is {overview.ResourceUtilisation:N1}%.\n" +
            $"3. Priority Demand Drivers: {(string.IsNullOrWhiteSpace(topCategories) ? "No active category concentrations." : topCategories)}. AI override frequency is {overview.AiOverrideFrequency:N1}%.";
    }

    private static int ParseRangeDays(string? range)
    {
        if (string.IsNullOrWhiteSpace(range)) return 7;
        var clean = range.Trim().ToLowerInvariant().TrimEnd('d');
        return int.TryParse(clean, out var d) ? Math.Clamp(d, 1, 90) : 7;
    }

    private static string ToSnakeCase(string pascal)
    {
        if (string.IsNullOrEmpty(pascal)) return string.Empty;
        var sb = new StringBuilder();
        for (var i = 0; i < pascal.Length; i++)
        {
            var c = pascal[i];
            if (char.IsUpper(c) && i > 0) sb.Append('_');
            sb.Append(char.ToLowerInvariant(c));
        }
        return sb.ToString();
    }

    private static string EscapeCsv(string val)
    {
        if (val.Contains(',') || val.Contains('"') || val.Contains('\n') || val.Contains('\r'))
            return $"\"{val.Replace("\"", "\"\"")}\"";
        return val;
    }
}
