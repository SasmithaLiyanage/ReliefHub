using Microsoft.EntityFrameworkCore;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Infrastructure.Persistence;

public static class DbSeeder
{
    public const string DemoPassword = "Demo@12345";

    public static async Task SeedAsync(AppDbContext db, IPasswordHasher hasher)
    {
        var hq = await db.Organisations.FirstOrDefaultAsync(x => x.Name == "ReliefHub HQ");
        if (hq is null)
        {
            hq = new Organisation { Name = "ReliefHub HQ", Type = "Government", Country = "LK" };
            db.Organisations.Add(hq);
            await db.SaveChangesAsync();
        }

        if (!await db.Users.AnyAsync())
        {
            var hash = hasher.Hash(DemoPassword);
            (string Email, string Name, UserRole Role)[] demo =
            {
                ("citizen@reliefhub.org", "Demo Citizen", UserRole.Citizen),
                ("coordinator@reliefhub.org", "Emergency Coordinator", UserRole.EmergencyCoordinator),
                ("case@reliefhub.org", "Case Manager", UserRole.CaseManager),
                ("logistics@reliefhub.org", "Logistics Manager", UserRole.LogisticsManager),
                ("shelter@reliefhub.org", "Shelter Administrator", UserRole.ShelterAdministrator),
                ("volunteer@reliefhub.org", "Volunteer Coordinator", UserRole.VolunteerCoordinator),
                ("donor@reliefhub.org", "Donor Officer", UserRole.DonorOfficer),
                ("partner@reliefhub.org", "Partner Officer", UserRole.PartnerOfficer),
                ("admin@reliefhub.org", "System Admin", UserRole.SystemAdmin),
            };
            foreach (var d in demo)
                db.Users.Add(new User
                {
                    Email = d.Email,
                    FullName = d.Name,
                    Role = d.Role,
                    PasswordHash = hash,
                    OrganisationId = d.Role == UserRole.Citizen ? null : hq.Id
                });
            await db.SaveChangesAsync();
        }

        var coordinator = await UserForRoleAsync(db, UserRole.EmergencyCoordinator);
        var caseManager = await UserForRoleAsync(db, UserRole.CaseManager);
        var shelterManager = await UserForRoleAsync(db, UserRole.ShelterAdministrator);
        var donorOfficer = await UserForRoleAsync(db, UserRole.DonorOfficer);
        var citizen = await UserForRoleAsync(db, UserRole.Citizen);

        if (!await db.CrisisEvents.AnyAsync())
        {
            db.CrisisEvents.Add(new CrisisEvent
            {
                Name = "Kelani River Flood 2026",
                Type = CrisisType.Flood,
                Severity = Severity.High,
                Status = CrisisStatus.Active,
                Description = "Seasonal flooding along the Kelani River basin affecting low-lying communities.",
                StartedAtUtc = new DateTime(2026, 1, 15, 6, 0, 0, DateTimeKind.Utc),
                CreatedByUserId = coordinator.Id
            });
            await db.SaveChangesAsync();
        }

        var crisis = await db.CrisisEvents.OrderBy(x => x.CreatedAtUtc).FirstAsync();

        if (!await db.OperationalAreas.AnyAsync())
        {
            db.OperationalAreas.AddRange(
                new OperationalArea
                {
                    CrisisEventId = crisis.Id,
                    Name = "Kelaniya Flood Zone",
                    Country = "Sri Lanka",
                    CenterLatitude = 6.9687m,
                    CenterLongitude = 79.9221m,
                    RadiusKm = 8m,
                    ManagedByOrganisationId = hq.Id
                },
                new OperationalArea
                {
                    CrisisEventId = crisis.Id,
                    Name = "Kolonnawa Flood Zone",
                    Country = "Sri Lanka",
                    CenterLatitude = 6.9320m,
                    CenterLongitude = 79.8947m,
                    RadiusKm = 7m,
                    ManagedByOrganisationId = hq.Id
                });
            await db.SaveChangesAsync();
        }

        var areas = await db.OperationalAreas.Where(x => x.CrisisEventId == crisis.Id).OrderBy(x => x.Name).Take(2).ToListAsync();

        if (!await db.Shelters.AnyAsync())
        {
            var shelters = new[]
            {
                new Shelter
                {
                    Name = "Kelaniya Community Centre",
                    OrganisationId = hq.Id,
                    OperationalAreaId = areas[0].Id,
                    AddressText = "Biyagama Road, Kelaniya",
                    Latitude = 6.9687m,
                    Longitude = 79.9221m,
                    Capacity = 250,
                    CurrentOccupancy = 84,
                    IsAccessible = true,
                    Status = ShelterStatus.Open,
                    ContactPhone = "+94112910001",
                    ManagerUserId = shelterManager.Id
                },
                new Shelter
                {
                    Name = "Kolonnawa Public Hall",
                    OrganisationId = hq.Id,
                    OperationalAreaId = areas[1].Id,
                    AddressText = "Sri Sumanarama Mawatha, Kolonnawa",
                    Latitude = 6.9320m,
                    Longitude = 79.8947m,
                    Capacity = 180,
                    CurrentOccupancy = 180,
                    IsAccessible = true,
                    Status = ShelterStatus.Full,
                    ContactPhone = "+94112910002",
                    ManagerUserId = shelterManager.Id
                },
                new Shelter
                {
                    Name = "Wattala Relief School",
                    OrganisationId = hq.Id,
                    OperationalAreaId = areas[0].Id,
                    AddressText = "Hendala Road, Wattala",
                    Latitude = 6.9903m,
                    Longitude = 79.8944m,
                    Capacity = 120,
                    CurrentOccupancy = 0,
                    IsAccessible = false,
                    Status = ShelterStatus.Planned,
                    ContactPhone = "+94112910003",
                    ManagerUserId = shelterManager.Id
                }
            };
            db.Shelters.AddRange(shelters);
            await db.SaveChangesAsync();

            db.ShelterFacilities.AddRange(
                new ShelterFacility { ShelterId = shelters[0].Id, Type = FacilityType.Medical, IsAvailable = true, Notes = "Nurse station and first-aid supplies." },
                new ShelterFacility { ShelterId = shelters[0].Id, Type = FacilityType.Water, IsAvailable = true, Notes = "Potable water tank." },
                new ShelterFacility { ShelterId = shelters[0].Id, Type = FacilityType.Wheelchair, IsAvailable = true },
                new ShelterFacility { ShelterId = shelters[1].Id, Type = FacilityType.Food, IsAvailable = true, Notes = "Three meals per day." },
                new ShelterFacility { ShelterId = shelters[1].Id, Type = FacilityType.Sanitation, IsAvailable = true },
                new ShelterFacility { ShelterId = shelters[2].Id, Type = FacilityType.Childcare, IsAvailable = false, Notes = "Available when the shelter opens." });
            await db.SaveChangesAsync();
        }

        if (!await db.Warehouses.AnyAsync())
        {
            db.Warehouses.AddRange(
                new Warehouse
                {
                    Name = "ReliefHub Kelaniya Depot",
                    OrganisationId = hq.Id,
                    AddressText = "Industrial Estate, Peliyagoda",
                    Latitude = 6.9632m,
                    Longitude = 79.8783m
                },
                new Warehouse
                {
                    Name = "ReliefHub Colombo Central Depot",
                    OrganisationId = hq.Id,
                    AddressText = "Baseline Road, Colombo 09",
                    Latitude = 6.9271m,
                    Longitude = 79.8612m
                });
            await db.SaveChangesAsync();
        }

        if (!await db.ResourceTypes.AnyAsync())
        {
            db.ResourceTypes.AddRange(
                new ResourceType { Name = "Rice", Category = ResourceCategory.Food, Unit = "kg", IsPerishable = false },
                new ResourceType { Name = "Bottled Water", Category = ResourceCategory.Water, Unit = "litre", IsPerishable = false },
                new ResourceType { Name = "Canned Food", Category = ResourceCategory.Food, Unit = "box", IsPerishable = false },
                new ResourceType { Name = "Oral Rehydration Salts", Category = ResourceCategory.Medicine, Unit = "box", IsPerishable = false },
                new ResourceType { Name = "Blanket", Category = ResourceCategory.Shelter, Unit = "unit", IsPerishable = false },
                new ResourceType { Name = "Hygiene Kit", Category = ResourceCategory.Shelter, Unit = "unit", IsPerishable = false },
                new ResourceType { Name = "Life Jacket", Category = ResourceCategory.Other, Unit = "unit", IsPerishable = false },
                new ResourceType { Name = "Diesel Fuel", Category = ResourceCategory.Vehicle, Unit = "litre", IsPerishable = false });
            await db.SaveChangesAsync();
        }

        if (!await db.InventoryItems.AnyAsync())
        {
            var warehouses = await db.Warehouses.OrderBy(x => x.Name).Take(2).ToListAsync();
            var resourceTypes = await db.ResourceTypes.OrderBy(x => x.Name).ToListAsync();
            var quantities = new Dictionary<string, (decimal Total, decimal Reserved)>
            {
                ["Rice"] = (5000, 1200),
                ["Bottled Water"] = (12000, 3000),
                ["Canned Food"] = (800, 150),
                ["Oral Rehydration Salts"] = (400, 40),
                ["Blanket"] = (600, 80),
                ["Hygiene Kit"] = (450, 60),
                ["Life Jacket"] = (200, 25),
                ["Diesel Fuel"] = (3000, 500)
            };
            foreach (var resourceType in resourceTypes)
            {
                var quantity = quantities[resourceType.Name];
                db.InventoryItems.Add(new InventoryItem
                {
                    ResourceTypeId = resourceType.Id,
                    WarehouseId = warehouses[0].Id,
                    QuantityTotal = quantity.Total,
                    QuantityReserved = quantity.Reserved,
                    ReorderLevel = quantity.Total / 5
                });
            }
            await db.SaveChangesAsync();
        }

        if (!await db.Skills.AnyAsync())
        {
            db.Skills.AddRange(
                new Skill { Name = "First Aid", Category = "Medical" },
                new Skill { Name = "Driving", Category = "Logistics" },
                new Skill { Name = "Search and Rescue", Category = "Emergency Response" },
                new Skill { Name = "Cooking", Category = "Welfare" },
                new Skill { Name = "Translation", Category = "Communication" },
                new Skill { Name = "Childcare", Category = "Welfare" },
                new Skill { Name = "Water Distribution", Category = "Logistics" },
                new Skill { Name = "Counselling", Category = "Protection" },
                new Skill { Name = "Data Entry", Category = "Administration" },
                new Skill { Name = "Construction", Category = "Shelter" });
            await db.SaveChangesAsync();
        }

        if (!await db.Permissions.AnyAsync())
        {
            var permissionCodes = new[]
            {
                "crisis.view", "crisis.manage", "requests.review", "requests.assign",
                "resources.manage", "shelters.manage", "volunteers.manage", "donations.manage",
                "notifications.send", "reports.view", "users.manage"
            };
            db.Permissions.AddRange(permissionCodes.Select(code => new Permission
            {
                Code = code,
                Description = $"Permission to {code.Replace('.', ' ')}."
            }));
            await db.SaveChangesAsync();
        }

        if (!await db.RolePermissions.AnyAsync())
        {
            var permissions = await db.Permissions.ToListAsync();
            var rolePermissionCodes = new Dictionary<UserRole, string[]>
            {
                [UserRole.Citizen] = new[] { "crisis.view", "requests.review" },
                [UserRole.EmergencyCoordinator] = new[] { "crisis.view", "crisis.manage", "requests.review", "requests.assign", "reports.view" },
                [UserRole.CaseManager] = new[] { "crisis.view", "requests.review", "requests.assign", "reports.view" },
                [UserRole.LogisticsManager] = new[] { "crisis.view", "resources.manage", "shelters.manage", "reports.view" },
                [UserRole.ShelterAdministrator] = new[] { "crisis.view", "shelters.manage", "requests.review" },
                [UserRole.VolunteerCoordinator] = new[] { "crisis.view", "volunteers.manage", "requests.review" },
                [UserRole.DonorOfficer] = new[] { "crisis.view", "donations.manage", "reports.view" },
                [UserRole.PartnerOfficer] = new[] { "crisis.view", "resources.manage", "reports.view" },
                [UserRole.SystemAdmin] = permissions.Select(x => x.Code).ToArray()
            };
            foreach (var role in Enum.GetValues<UserRole>())
            {
                var codes = rolePermissionCodes[role];
                foreach (var permission in permissions.Where(x => codes.Contains(x.Code)))
                    db.RolePermissions.Add(new RolePermission { Role = role, PermissionId = permission.Id });
            }
            await db.SaveChangesAsync();
        }

        if (!await db.Campaigns.AnyAsync())
        {
            db.Campaigns.Add(new Campaign
            {
                Name = "Kelani Flood Recovery Fund",
                Description = "Support emergency shelter, food, water, and medical response for affected Kelani communities.",
                CrisisEventId = crisis.Id,
                TargetAmount = 25000000m,
                Currency = "LKR",
                StartsAtUtc = crisis.StartedAtUtc,
                Status = CampaignStatus.Active,
                CreatedByUserId = donorOfficer.Id
            });
            await db.SaveChangesAsync();
        }

        if (!await db.AssistanceRequests.AnyAsync())
        {
            var household = new HouseholdProfile
            {
                UserId = citizen.Id,
                HouseholdName = "Perera Household",
                MemberCount = 4,
                Phone = "+94771234567",
                AddressText = "Low-level road, Kelaniya",
                Latitude = 6.9698m,
                Longitude = 79.9187m,
                HasChildren = true
            };
            db.HouseholdProfiles.Add(household);
            await db.SaveChangesAsync();

            var requests = new[]
            {
                new AssistanceRequest
                {
                    ReferenceNumber = "REQ-2026-000123",
                    RequesterUserId = citizen.Id,
                    HouseholdProfileId = household.Id,
                    CrisisEventId = crisis.Id,
                    OperationalAreaId = areas[0].Id,
                    Category = RequestCategory.Water,
                    DeclaredUrgency = Urgency.High,
                    Description = "Four-person household needs drinking water after floodwater entered the neighbourhood.",
                    Language = "en",
                    AddressText = "Low-level road, Kelaniya",
                    Latitude = 6.9698m,
                    Longitude = 79.9187m,
                    PeopleAffected = 4,
                    Status = RequestStatus.Verified,
                    PriorityScore = 82.50m
                },
                new AssistanceRequest
                {
                    ReferenceNumber = "REQ-2026-000124",
                    RequesterUserId = citizen.Id,
                    CrisisEventId = crisis.Id,
                    OperationalAreaId = areas[1].Id,
                    Category = RequestCategory.Medicine,
                    DeclaredUrgency = Urgency.Critical,
                    Description = "Insulin and essential medicine required for an elderly resident at a temporary shelter.",
                    Language = "si",
                    AddressText = "Kolonnawa temporary shelter",
                    PeopleAffected = 1,
                    Status = RequestStatus.Prioritised,
                    PriorityScore = 96.00m,
                    AssignedCaseManagerId = caseManager.Id
                },
                new AssistanceRequest
                {
                    ReferenceNumber = "REQ-2026-000125",
                    RequesterUserId = citizen.Id,
                    CrisisEventId = crisis.Id,
                    OperationalAreaId = areas[0].Id,
                    Category = RequestCategory.Shelter,
                    DeclaredUrgency = Urgency.Medium,
                    Description = "Temporary accommodation requested for a displaced family.",
                    Language = "ta",
                    AddressText = "Peliyagoda, Kelaniya",
                    PeopleAffected = 5,
                    Status = RequestStatus.Submitted
                }
            };
            db.AssistanceRequests.AddRange(requests);
            await db.SaveChangesAsync();
            db.RequestHistories.AddRange(
                new RequestHistory { RequestId = requests[0].Id, ToStatus = RequestStatus.Submitted, ChangedByUserId = citizen.Id, Note = "Request submitted through the citizen portal." },
                new RequestHistory { RequestId = requests[0].Id, FromStatus = RequestStatus.Submitted, ToStatus = RequestStatus.UnderReview, ChangedByUserId = caseManager.Id, Note = "Case manager review started." },
                new RequestHistory { RequestId = requests[0].Id, FromStatus = RequestStatus.UnderReview, ToStatus = RequestStatus.Verified, ChangedByUserId = caseManager.Id, Note = "Request verified by case manager." },
                new RequestHistory { RequestId = requests[1].Id, ToStatus = RequestStatus.Submitted, ChangedByUserId = citizen.Id, Note = "Urgent medical request submitted." },
                new RequestHistory { RequestId = requests[1].Id, FromStatus = RequestStatus.Submitted, ToStatus = RequestStatus.Prioritised, ChangedByUserId = coordinator.Id, Note = "Escalated due to critical urgency." },
                new RequestHistory { RequestId = requests[2].Id, ToStatus = RequestStatus.Submitted, ChangedByUserId = citizen.Id, Note = "Shelter request submitted." });
            await db.SaveChangesAsync();
        }
    }

    private static async Task<User> UserForRoleAsync(AppDbContext db, UserRole role)
        => await db.Users.FirstAsync(x => x.Role == role);
}
