using System.ComponentModel.DataAnnotations;
using ReliefHub.Application.DTOs.Maps;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.DTOs.Volunteers;

/// <summary>
/// Volunteer "Go Online / Go Offline" state for the signed-in user.
/// Online maps to <see cref="VolunteerStatus.Available"/> (or <see cref="VolunteerStatus.OnTask"/> while working);
/// offline maps to <see cref="VolunteerStatus.Unavailable"/>.
/// </summary>
/// <param name="Restriction">
/// Why the volunteer cannot go online right now: <c>pending_verification</c>, <c>rejected</c>, or <c>null</c>.
/// </param>
public record VolunteerOnlineStatusDto(
    Guid VolunteerId,
    bool Online,
    VolunteerStatus Status,
    VerificationStatus VerificationStatus,
    bool CanGoOnline,
    string? Restriction,
    int ActiveAssignments,
    int PendingInvitations);

/// <summary>Payload for the Go Online / Go Offline toggle.</summary>
public record UpdateVolunteerOnlineStatusRequest([Required] bool? Online);

/// <summary>An open volunteer task the signed-in volunteer can review and choose to accept or decline.</summary>
public record VolunteerOpportunityDto(
    Guid TaskId,
    string Title,
    string Description,
    GeoLocationDto Location,
    VolunteerTaskStatus Status,
    string? RequiredSkill,
    bool SkillMatch,
    int VolunteersNeeded,
    int SpotsRemaining,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc,
    Guid CrisisEventId,
    string? CrisisName,
    decimal? DistanceKm,
    bool WithinTravelRange,
    DateTime PostedAtUtc);

/// <summary>Opportunity feed plus whether the volunteer may accept right now.</summary>
/// <param name="Restriction">
/// Why accepting is blocked: <c>offline</c>, <c>pending_verification</c>, <c>rejected</c>, or <c>null</c>.
/// </param>
public record VolunteerOpportunitiesDto(
    bool CanAccept,
    string? Restriction,
    IReadOnlyList<VolunteerOpportunityDto> Items);

/// <summary>
/// One of the signed-in volunteer's assignments with its task details.
/// <c>Offered</c> = pending invitation, <c>Accepted</c> = active, <c>Completed</c> = contribution history.
/// </summary>
public record MyVolunteerAssignmentDto(
    Guid Id,
    AssignmentStatus Status,
    DateTime OfferedAtUtc,
    DateTime? RespondedAtUtc,
    DateTime? CompletedAtUtc,
    decimal? HoursWorked,
    Guid TaskId,
    string Title,
    string Description,
    GeoLocationDto Location,
    VolunteerTaskStatus TaskStatus,
    string? RequiredSkill,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc,
    Guid CrisisEventId,
    string? CrisisName,
    Guid? RequestId);
