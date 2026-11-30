namespace ReliefHub.Application.DTOs.Analytics;

/// <summary>KPI summary aligned with frontend KpiData type.</summary>
public record KpiDataDto(
    int OpenCases,
    int OverdueCases,
    int EscalatedCases,
    int CriticalCases,
    decimal AvgResponseTimeHrs,
    decimal ResourceUtilisation,
    decimal ShelterOccupancyRate,
    decimal AiOverrideRate,
    int ResolvedToday,
    int NewToday);

/// <summary>14-day demand forecast point aligned with frontend DemandForecast type.</summary>
public record DemandForecastDto(
    string Date,
    decimal Predicted,
    decimal? Actual,
    decimal LowerBound,
    decimal UpperBound,
    string? Category = null);

/// <summary>Request breakdown by category.</summary>
public record CategoryCountDto(string Category, int Count, decimal Percentage);

/// <summary>Request breakdown by workflow status.</summary>
public record StatusCountDto(string Status, int Count);

/// <summary>Daily request intake vs resolution point.</summary>
public record DailyIntakeDto(string Date, int Intake, int Resolved);

/// <summary>Stock consumption velocity per resource category.</summary>
public record StockVelocityDto(string Category, decimal TotalStock, decimal ReservedStock, decimal UtilisationPct);

/// <summary>Comprehensive operational analytics overview.</summary>
public record AnalyticsOverviewDto(
    KpiDataDto Kpis,
    IReadOnlyList<CategoryCountDto> RequestsByCategory,
    IReadOnlyList<StatusCountDto> RequestsByStatus,
    IReadOnlyList<DailyIntakeDto> RequestsByDay,
    IReadOnlyList<StockVelocityDto> StockVelocity,
    int TotalRequests,
    int UnresolvedCases,
    decimal AvgResponseTimeHrs,
    decimal ResourceUtilisation,
    decimal ShelterOccupancyRate,
    decimal AiOverrideFrequency);

/// <summary>Hourly KPI snapshot timeseries point.</summary>
public record TimeseriesPointDto(
    DateTime TimestampUtc,
    string Metric,
    decimal Value,
    Guid? CrisisEventId);

/// <summary>Payload to generate a Situation Report (SitRep).</summary>
public record GenerateSitrepRequest(Guid? CrisisEventId = null);

/// <summary>Generated operational Situation Report (SitRep).</summary>
public record SitrepResponseDto(
    Guid? CrisisEventId,
    string CrisisName,
    string Title,
    string SummaryText,
    DateTime GeneratedAtUtc,
    bool IsAiFallback);
