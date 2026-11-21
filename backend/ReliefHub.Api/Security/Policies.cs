using ReliefHub.Domain.Enums;

namespace ReliefHub.Api.Security;

/// <summary>Role names (must match UserRole enum names) and authorization policy names.</summary>
public static class Roles
{
    public const string Citizen = nameof(UserRole.Citizen);
    public const string EmergencyCoordinator = nameof(UserRole.EmergencyCoordinator);
    public const string CaseManager = nameof(UserRole.CaseManager);
    public const string LogisticsManager = nameof(UserRole.LogisticsManager);
    public const string ShelterAdministrator = nameof(UserRole.ShelterAdministrator);
    public const string VolunteerCoordinator = nameof(UserRole.VolunteerCoordinator);
    public const string DonorOfficer = nameof(UserRole.DonorOfficer);
    public const string PartnerOfficer = nameof(UserRole.PartnerOfficer);
    public const string SystemAdmin = nameof(UserRole.SystemAdmin);
}

public static class Policies
{
    public const string ManageUsers = "ManageUsers";
    public const string ReviewAiRecommendations = "ReviewAiRecommendations";
    public const string ApproveCriticalActions = "ApproveCriticalActions";
    public const string ManageLogistics = "ManageLogistics";
    public const string ManageShelters = "ManageShelters";
    public const string ManageVolunteers = "ManageVolunteers";
    public const string ManageDonations = "ManageDonations";
    public const string ViewAnalytics = "ViewAnalytics";

    public static void Register(Microsoft.AspNetCore.Authorization.AuthorizationOptions o)
    {
        o.AddPolicy(ManageUsers, p => p.RequireRole(Roles.SystemAdmin));
        o.AddPolicy(ReviewAiRecommendations, p => p.RequireRole(Roles.CaseManager, Roles.EmergencyCoordinator));
        o.AddPolicy(ApproveCriticalActions, p => p.RequireRole(Roles.EmergencyCoordinator));
        o.AddPolicy(ManageLogistics, p => p.RequireRole(Roles.LogisticsManager, Roles.EmergencyCoordinator));
        o.AddPolicy(ManageShelters, p => p.RequireRole(Roles.ShelterAdministrator, Roles.EmergencyCoordinator));
        o.AddPolicy(ManageVolunteers, p => p.RequireRole(Roles.VolunteerCoordinator, Roles.EmergencyCoordinator));
        o.AddPolicy(ManageDonations, p => p.RequireRole(Roles.DonorOfficer, Roles.EmergencyCoordinator));
        o.AddPolicy(ViewAnalytics, p => p.RequireRole(Roles.EmergencyCoordinator, Roles.SystemAdmin));
    }
}
