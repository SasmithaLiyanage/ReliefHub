namespace ReliefHub.Application.Common;

/// <summary>
/// Geographic coordinates and address details.
/// </summary>
public record GeoLocation(
    decimal Lat,
    decimal Lng,
    string? Address = null,
    string? District = null,
    string? Province = null);
