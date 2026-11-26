using ReliefHub.Domain.Enums;

namespace ReliefHub.Api.Security;

/// <summary>Role names (must match UserRole enum names) and authorization policy names.</summary>
public static class Roles
{
    public const string Citizen = nameof(UserRole.Citizen);
    public const string EmergencyCoordinator = nameof(UserRole.EmergencyCoordinator);
    public const string CaseManager = nameof(UserRole.CaseManager);
    public const string ResourceManager = nameof(UserRole.ResourceManager);
    public const string ShelterAdmin = nameof(UserRole.ShelterAdmin);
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
    public const string ManagePartners = "ManagePartners";
    public const string SendBroadcast = "SendBroadcast";
    public const string ManageRequests = "ManageRequests";
    public const string AuthenticatedUser = "AuthenticatedUser";
    public const string RecommendShelters = "RecommendShelters";
    public const string ViewDonations = "ViewDonations";
    public const string StaffUser = "StaffUser";
    public const string ManageCrises = "ManageCrises";
    public const string AdminAccess = "AdminAccess";
    public const string ManageCommunications = "ManageCommunications";

    public static void Register(Microsoft.AspNetCore.Authorization.AuthorizationOptions o)
    {
        o.AddPolicy(ManageUsers, p => p.RequireRole(Roles.SystemAdmin));
        o.AddPolicy(ReviewAiRecommendations, p => p.RequireRole(Roles.CaseManager, Roles.EmergencyCoordinator));
        o.AddPolicy(ApproveCriticalActions, p => p.RequireRole(Roles.EmergencyCoordinator));
        o.AddPolicy(ManageLogistics, p => p.RequireRole(Roles.ResourceManager, Roles.EmergencyCoordinator));
        o.AddPolicy(ManageShelters, p => p.RequireRole(Roles.ShelterAdmin, Roles.EmergencyCoordinator));
        o.AddPolicy(ManageVolunteers, p => p.RequireRole(Roles.VolunteerCoordinator, Roles.EmergencyCoordinator));
        o.AddPolicy(ManageDonations, p => p.RequireRole(Roles.DonorOfficer));
        o.AddPolicy(ViewAnalytics, p => p.RequireRole(Roles.EmergencyCoordinator, Roles.ResourceManager, Roles.DonorOfficer, Roles.SystemAdmin));
        o.AddPolicy(ManagePartners, p => p.RequireRole(Roles.EmergencyCoordinator, Roles.PartnerOfficer, Roles.SystemAdmin));
        o.AddPolicy(SendBroadcast, p => p.RequireRole(Roles.EmergencyCoordinator));
        o.AddPolicy(ManageRequests, p => p.RequireRole(Roles.CaseManager, Roles.EmergencyCoordinator));
        o.AddPolicy(AuthenticatedUser, p => p.RequireAuthenticatedUser());
        o.AddPolicy(RecommendShelters, p => p.RequireRole(Roles.ShelterAdmin, Roles.CaseManager, Roles.EmergencyCoordinator));
        o.AddPolicy(ViewDonations, p => p.RequireRole(Roles.DonorOfficer, Roles.SystemAdmin));
        o.AddPolicy(StaffUser, p => p.RequireRole(
            Roles.EmergencyCoordinator, Roles.CaseManager, Roles.ResourceManager,
            Roles.ShelterAdmin, Roles.VolunteerCoordinator, Roles.DonorOfficer,
            Roles.PartnerOfficer, Roles.SystemAdmin));
        o.AddPolicy(ManageCrises, p => p.RequireRole(Roles.EmergencyCoordinator, Roles.SystemAdmin));
        o.AddPolicy(AdminAccess, p => p.RequireRole(Roles.SystemAdmin, Roles.EmergencyCoordinator));
        o.AddPolicy(ManageCommunications, p => p.RequireRole(Roles.EmergencyCoordinator, Roles.SystemAdmin));
    }
}
