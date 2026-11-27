using System.Text.Json;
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
        var now = DateTime.UtcNow;

        if (!await db.Organisations.AnyAsync())
        {
            db.Organisations.AddRange(
                new Organisation { Name = "ReliefHub HQ", Type = OrganisationType.Government, Country = "Sri Lanka", ContactPerson = "Nadeesha Perera", ContactEmail = "operations@reliefhub.org", ContactPhone = "+94112345670", Latitude = 6.9271m, Longitude = 79.8612m, MemberCount = 42 },
                new Organisation { Name = "Disaster Management Centre", Type = OrganisationType.Government, Country = "Sri Lanka", ContactPerson = "Ruwan Jayasinghe", ContactEmail = "coordination@dmc.gov.lk", ContactPhone = "+94112675400", Latitude = 6.9147m, Longitude = 79.8778m, MemberCount = 120 },
                new Organisation { Name = "Sri Lanka Red Cross Society", Type = OrganisationType.Ngo, Country = "Sri Lanka", ContactPerson = "Amali Fernando", ContactEmail = "relief@redcross.lk", ContactPhone = "+94112691111", Latitude = 6.9143m, Longitude = 79.8720m, MemberCount = 85 },
                new Organisation { Name = "Lanka Community Relief Foundation", Type = OrganisationType.Ngo, Country = "Sri Lanka", ContactPerson = "Suresh Kumar", ContactEmail = "help@lcrf.lk", ContactPhone = "+94332221234", Latitude = 7.2083m, Longitude = 79.8358m, MemberCount = 34 },
                new Organisation { Name = "Island Logistics Services", Type = OrganisationType.Private, Country = "Sri Lanka", ContactPerson = "Dilshan Silva", ContactEmail = "partners@islandlogistics.lk", ContactPhone = "+94115551234", Latitude = 6.9632m, Longitude = 79.8783m, MemberCount = 56 },
                new Organisation { Name = "South Asia Relief Network", Type = OrganisationType.International, Country = "Sri Lanka", ContactPerson = "Maya de Alwis", ContactEmail = "srilanka@sarn.org", ContactPhone = "+94112345671", Latitude = 6.9140m, Longitude = 79.8730m, MemberCount = 19 });
            await db.SaveChangesAsync();
        }

        var organisations = await db.Organisations.ToListAsync();
        var hq = organisations.Single(x => x.Name == "ReliefHub HQ");
        var partnerOrganisation = organisations.Single(x => x.Name == "Sri Lanka Red Cross Society");
        var ngo = organisations.Single(x => x.Name == "Lanka Community Relief Foundation");
        var privatePartner = organisations.Single(x => x.Name == "Island Logistics Services");
        var internationalPartner = organisations.Single(x => x.Name == "South Asia Relief Network");

        var demoRoles = new (UserRole Role, string Email, string Name, string Phone)[]
        {
            (UserRole.Citizen, "citizen@reliefhub.org", "Kavindi Perera", "+94771234567"),
            (UserRole.EmergencyCoordinator, "emergency_coordinator@reliefhub.org", "Nadeesha Perera", "+94771230001"),
            (UserRole.CaseManager, "case_manager@reliefhub.org", "Ruwan Jayasinghe", "+94771230002"),
            (UserRole.ResourceManager, "resource_manager@reliefhub.org", "Dilshan Silva", "+94771230003"),
            (UserRole.ShelterAdmin, "shelter_admin@reliefhub.org", "Amali Fernando", "+94771230004"),
            (UserRole.VolunteerCoordinator, "volunteer_coordinator@reliefhub.org", "Suresh Kumar", "+94771230005"),
            (UserRole.DonorOfficer, "donor_officer@reliefhub.org", "Maya de Alwis", "+94771230006"),
            (UserRole.PartnerOfficer, "partner_officer@reliefhub.org", "Anushka Wijesinghe", "+94771230007"),
            (UserRole.SystemAdmin, "system_admin@reliefhub.org", "Tharindu Silva", "+94771230008")
        };
        var hash = hasher.Hash(DemoPassword);
        foreach (var demo in demoRoles)
        {
            if (!await db.Users.AnyAsync(x => x.Email == demo.Email))
                db.Users.Add(new User
                {
                    Email = demo.Email,
                    FullName = demo.Name,
                    Phone = demo.Phone,
                    Role = demo.Role,
                    PasswordHash = hash,
                    OrganisationId = demo.Role == UserRole.Citizen ? null : demo.Role == UserRole.PartnerOfficer ? partnerOrganisation.Id : hq.Id
                });
        }
        await db.SaveChangesAsync();

        var users = await db.Users.ToListAsync();
        var userByRole = users
            .GroupBy(x => x.Role)
            .ToDictionary(g => g.Key, g => g.FirstOrDefault(u => u.Email.EndsWith("@reliefhub.org")) ?? g.First());
        var citizen = userByRole[UserRole.Citizen];
        var coordinator = userByRole[UserRole.EmergencyCoordinator];
        var caseManager = userByRole[UserRole.CaseManager];
        var resourceManager = userByRole[UserRole.ResourceManager];
        var shelterAdmin = userByRole[UserRole.ShelterAdmin];
        var volunteerCoordinator = userByRole[UserRole.VolunteerCoordinator];
        var donorOfficer = userByRole[UserRole.DonorOfficer];
        var partnerOfficer = userByRole[UserRole.PartnerOfficer];
        var admin = userByRole[UserRole.SystemAdmin];

        if (!await db.CrisisEvents.AnyAsync())
        {
            db.CrisisEvents.AddRange(
                new CrisisEvent { Name = "Kelani River Flood Response", Type = CrisisType.Flood, Severity = Severity.High, Status = CrisisStatus.Active, Description = "Flood response supporting communities in Colombo and Gampaha districts along the Kelani River.", AffectedPopulation = 18500, Latitude = 6.9550m, Longitude = 79.9100m, District = "Gampaha", Province = "Western", StartedAtUtc = now.AddDays(-12), CreatedByUserId = coordinator.Id },
                new CrisisEvent { Name = "Uva Monsoon Landslide Response", Type = CrisisType.Landslide, Severity = Severity.Critical, Status = CrisisStatus.Active, Description = "Landslide response and temporary shelter support for communities in Badulla District.", AffectedPopulation = 4200, Latitude = 6.9900m, Longitude = 81.0550m, District = "Badulla", Province = "Uva", StartedAtUtc = now.AddDays(-5), CreatedByUserId = coordinator.Id });
            await db.SaveChangesAsync();
        }
        var crises = await db.CrisisEvents.OrderBy(x => x.StartedAtUtc).ToListAsync();
        var flood = crises[0];
        var landslide = crises[1];

        if (!await db.OperationalAreas.AnyAsync())
        {
            db.OperationalAreas.AddRange(
                new OperationalArea { CrisisEventId = flood.Id, Name = "Kelaniya and Peliyagoda", Country = "Sri Lanka", CenterLatitude = 6.9687m, CenterLongitude = 79.9221m, RadiusKm = 12m, ManagedByOrganisationId = hq.Id },
                new OperationalArea { CrisisEventId = flood.Id, Name = "Colombo North and Kolonnawa", Country = "Sri Lanka", CenterLatitude = 6.9320m, CenterLongitude = 79.8947m, RadiusKm = 10m, ManagedByOrganisationId = hq.Id },
                new OperationalArea { CrisisEventId = landslide.Id, Name = "Passara and Badulla", Country = "Sri Lanka", CenterLatitude = 6.9850m, CenterLongitude = 81.0550m, RadiusKm = 18m, ManagedByOrganisationId = hq.Id },
                new OperationalArea { CrisisEventId = landslide.Id, Name = "Hali-Ela response area", Country = "Sri Lanka", CenterLatitude = 6.9500m, CenterLongitude = 81.0350m, RadiusKm = 12m, ManagedByOrganisationId = partnerOrganisation.Id });
            await db.SaveChangesAsync();
        }
        var areas = await db.OperationalAreas.ToListAsync();
        var floodAreas = areas.Where(x => x.CrisisEventId == flood.Id).OrderBy(x => x.Name).ToArray();
        var landslideAreas = areas.Where(x => x.CrisisEventId == landslide.Id).OrderBy(x => x.Name).ToArray();

        if (!await db.Shelters.AnyAsync())
        {
            var shelters = new[]
            {
                new Shelter { Name = "Kelaniya Divisional Relief Centre", OrganisationId = hq.Id, CrisisEventId = flood.Id, OperationalAreaId = floodAreas[0].Id, AddressText = "Biyagama Road, Kelaniya", District = "Gampaha", Province = "Western", Latitude = 6.9687m, Longitude = 79.9221m, Capacity = 260, CurrentOccupancy = 178, IsAccessible = true, Status = ShelterStatus.Open, ContactPhone = "+94112910001", ContactPerson = "Malini Perera", ManagerUserId = shelterAdmin.Id },
                new Shelter { Name = "Kolonnawa Public Hall", OrganisationId = hq.Id, CrisisEventId = flood.Id, OperationalAreaId = floodAreas[1].Id, AddressText = "Sri Sumanarama Mawatha, Kolonnawa", District = "Colombo", Province = "Western", Latitude = 6.9320m, Longitude = 79.8947m, Capacity = 180, CurrentOccupancy = 180, IsAccessible = true, Status = ShelterStatus.Full, ContactPhone = "+94112910002", ContactPerson = "Chaminda Silva", ManagerUserId = shelterAdmin.Id },
                new Shelter { Name = "Wattala Community School", OrganisationId = partnerOrganisation.Id, CrisisEventId = flood.Id, OperationalAreaId = floodAreas[0].Id, AddressText = "Hendala Road, Wattala", District = "Gampaha", Province = "Western", Latitude = 6.9903m, Longitude = 79.8944m, Capacity = 145, CurrentOccupancy = 62, IsAccessible = true, Status = ShelterStatus.Open, ContactPhone = "+94112910003", ContactPerson = "Fathima Niyas", ManagerUserId = shelterAdmin.Id },
                new Shelter { Name = "Badulla District Relief Centre", OrganisationId = ngo.Id, CrisisEventId = landslide.Id, OperationalAreaId = landslideAreas[0].Id, AddressText = "Lower Street, Badulla", District = "Badulla", Province = "Uva", Latitude = 6.9934m, Longitude = 81.0550m, Capacity = 220, CurrentOccupancy = 96, IsAccessible = true, Status = ShelterStatus.Open, ContactPhone = "+94552222210", ContactPerson = "Saman Kumara", ManagerUserId = shelterAdmin.Id }
            };
            db.Shelters.AddRange(shelters);
            await db.SaveChangesAsync();
            db.ShelterFacilities.AddRange(
                new ShelterFacility { ShelterId = shelters[0].Id, Type = FacilityType.Medical, IsAvailable = true, Notes = "Nurse station and first-aid supplies." },
                new ShelterFacility { ShelterId = shelters[0].Id, Type = FacilityType.Water, IsAvailable = true, Notes = "Potable water tank." },
                new ShelterFacility { ShelterId = shelters[0].Id, Type = FacilityType.Wheelchair, IsAvailable = true },
                new ShelterFacility { ShelterId = shelters[1].Id, Type = FacilityType.Food, IsAvailable = true, Notes = "Three meals per day." },
                new ShelterFacility { ShelterId = shelters[1].Id, Type = FacilityType.Sanitation, IsAvailable = true },
                new ShelterFacility { ShelterId = shelters[2].Id, Type = FacilityType.Childcare, IsAvailable = true },
                new ShelterFacility { ShelterId = shelters[3].Id, Type = FacilityType.Power, IsAvailable = true },
                new ShelterFacility { ShelterId = shelters[3].Id, Type = FacilityType.Isolation, IsAvailable = true });
            await db.SaveChangesAsync();
        }

        if (!await db.ResourceTypes.AnyAsync())
        {
            db.ResourceTypes.AddRange(
                new ResourceType { Name = "Rice", Category = ResourceCategory.Food, Unit = "kg" },
                new ResourceType { Name = "Drinking Water", Category = ResourceCategory.Water, Unit = "litre" },
                new ResourceType { Name = "First Aid Kits", Category = ResourceCategory.Medicine, Unit = "kit" },
                new ResourceType { Name = "Blankets", Category = ResourceCategory.Blankets, Unit = "unit" },
                new ResourceType { Name = "Family Tents", Category = ResourceCategory.Tents, Unit = "unit" },
                new ResourceType { Name = "Clothing Packs", Category = ResourceCategory.Clothing, Unit = "pack" },
                new ResourceType { Name = "Rescue Tools", Category = ResourceCategory.Tools, Unit = "set" },
                new ResourceType { Name = "Diesel Fuel", Category = ResourceCategory.Fuel, Unit = "litre" },
                new ResourceType { Name = "Hygiene Kits", Category = ResourceCategory.Other, Unit = "kit" });
            await db.SaveChangesAsync();
        }
        var resourceTypes = await db.ResourceTypes.ToListAsync();
        var resourceByName = resourceTypes.GroupBy(x => x.Name).ToDictionary(g => g.Key, g => g.First());

        if (!await db.Warehouses.AnyAsync())
        {
            db.Warehouses.AddRange(
                new Warehouse { Name = "Peliyagoda Central Depot", OrganisationId = hq.Id, CrisisEventId = flood.Id, AddressText = "Industrial Estate, Peliyagoda", District = "Gampaha", Province = "Western", Latitude = 6.9632m, Longitude = 79.8783m },
                new Warehouse { Name = "Colombo 09 Relief Depot", OrganisationId = hq.Id, CrisisEventId = flood.Id, AddressText = "Baseline Road, Colombo 09", District = "Colombo", Province = "Western", Latitude = 6.9271m, Longitude = 79.8612m },
                new Warehouse { Name = "Badulla Partner Depot", OrganisationId = ngo.Id, CrisisEventId = landslide.Id, AddressText = "Mahiyangana Road, Badulla", District = "Badulla", Province = "Uva", Latitude = 6.9930m, Longitude = 81.0558m });
            await db.SaveChangesAsync();
        }
        var warehouses = await db.Warehouses.OrderBy(x => x.Name).ToListAsync();
        if (!await db.InventoryItems.AnyAsync())
        {
            var stock = new (string Name, decimal Total, decimal Reserved)[]
            {
                ("Rice", 8200m, 1750m), ("Drinking Water", 18000m, 4200m), ("First Aid Kits", 780m, 115m),
                ("Blankets", 1450m, 320m), ("Family Tents", 330m, 48m), ("Clothing Packs", 920m, 170m),
                ("Rescue Tools", 145m, 28m), ("Diesel Fuel", 6200m, 900m), ("Hygiene Kits", 840m, 190m)
            };
            foreach (var depot in warehouses)
            foreach (var item in stock)
            {
                var quantity = depot.Name.Contains("Badulla", StringComparison.Ordinal) ? item.Total / 3m : item.Total;
                db.InventoryItems.Add(new InventoryItem
                {
                    ResourceTypeId = resourceByName[item.Name].Id,
                    WarehouseId = depot.Id,
                    CrisisEventId = depot.CrisisEventId,
                    District = depot.District,
                    Province = depot.Province,
                    QuantityTotal = quantity,
                    QuantityReserved = Math.Min(item.Reserved, quantity),
                    ReorderLevel = quantity / 5m,
                    LastRestockedUtc = now.AddDays(-2)
                });
            }
            await db.SaveChangesAsync();
        }

        if (!await db.Permissions.AnyAsync())
        {
            var codes = new[] { "crisis.view", "crisis.manage", "requests.review", "requests.assign", "resources.manage", "shelters.manage", "volunteers.manage", "donations.manage", "partners.manage", "notifications.send", "reports.view", "users.manage" };
            db.Permissions.AddRange(codes.Select(code => new Permission { Code = code, Description = $"Permission to {code.Replace('.', ' ')}." }));
            await db.SaveChangesAsync();
        }
        if (!await db.RolePermissions.AnyAsync())
        {
            var permissions = await db.Permissions.ToListAsync();
            var rolePermissionCodes = new Dictionary<UserRole, string[]>
            {
                [UserRole.Citizen] = ["crisis.view"],
                [UserRole.EmergencyCoordinator] = ["crisis.view", "crisis.manage", "requests.review", "requests.assign", "resources.manage", "shelters.manage", "volunteers.manage", "donations.manage", "partners.manage", "notifications.send", "reports.view"],
                [UserRole.CaseManager] = ["crisis.view", "requests.review", "requests.assign", "reports.view"],
                [UserRole.ResourceManager] = ["crisis.view", "resources.manage", "shelters.manage", "reports.view"],
                [UserRole.ShelterAdmin] = ["crisis.view", "shelters.manage"],
                [UserRole.VolunteerCoordinator] = ["crisis.view", "volunteers.manage", "requests.review"],
                [UserRole.DonorOfficer] = ["crisis.view", "donations.manage", "reports.view"],
                [UserRole.PartnerOfficer] = ["crisis.view", "resources.manage", "partners.manage", "reports.view"],
                [UserRole.SystemAdmin] = permissions.Select(x => x.Code).ToArray()
            };
            foreach (var role in Enum.GetValues<UserRole>())
            foreach (var permission in permissions.Where(x => rolePermissionCodes[role].Contains(x.Code)))
                db.RolePermissions.Add(new RolePermission { Role = role, PermissionId = permission.Id });
            await db.SaveChangesAsync();
        }

        if (!await db.HouseholdProfiles.AnyAsync())
        {
            var household = new HouseholdProfile
            {
                UserId = citizen.Id, HouseholdName = "Perera Household", MemberCount = 4, Phone = citizen.Phone,
                AddressText = "Low-level road, Kelaniya", Latitude = 6.9698m, Longitude = 79.9187m,
                PreferredLanguage = "si", HasChildren = true, HasElderly = true,
                SpecialNeedsJson = JsonSerializer.Serialize(new[] { "elderly_member", "child" })
            };
            db.HouseholdProfiles.Add(household);
            await db.SaveChangesAsync();
            db.HouseholdMembers.AddRange(
                new HouseholdMember { HouseholdProfileId = household.Id, Name = "Kavindi Perera", Age = 36, Gender = "female", Relationship = "head_of_household" },
                new HouseholdMember { HouseholdProfileId = household.Id, Name = "Nimal Perera", Age = 71, Gender = "male", Relationship = "parent", SpecialNeeds = "Requires daily medication" },
                new HouseholdMember { HouseholdProfileId = household.Id, Name = "Sewmi Perera", Age = 9, Gender = "female", Relationship = "child" },
                new HouseholdMember { HouseholdProfileId = household.Id, Name = "Ravindu Perera", Age = 34, Gender = "male", Relationship = "spouse" });
            await db.SaveChangesAsync();
        }
        var householdProfile = await db.HouseholdProfiles.SingleAsync(x => x.UserId == citizen.Id);

        if (!await db.AssistanceRequests.AnyAsync())
        {
            var categories = Enum.GetValues<RequestCategory>();
            var priorities = new[] { Priority.Critical, Priority.High, Priority.Medium, Priority.Low };
            var statuses = new[] { RequestStatus.Submitted, RequestStatus.UnderReview, RequestStatus.Verified, RequestStatus.Approved, RequestStatus.Allocated, RequestStatus.Dispatched, RequestStatus.Delivered, RequestStatus.Closed, RequestStatus.Rejected, RequestStatus.Escalated };
            var locations = new (string District, string Province, string Address, decimal Lat, decimal Lng)[]
            {
                ("Gampaha", "Western", "Kandy Road, Kelaniya", 6.9687m, 79.9221m),
                ("Colombo", "Western", "Angoda Road, Kolonnawa", 6.9320m, 79.8947m),
                ("Gampaha", "Western", "Hendala Road, Wattala", 6.9903m, 79.8944m),
                ("Colombo", "Western", "Madampitiya Road, Colombo 15", 6.9560m, 79.8670m),
                ("Badulla", "Uva", "Passara Road, Badulla", 6.9850m, 81.0550m),
                ("Badulla", "Uva", "Hali-Ela, Badulla", 6.9500m, 81.0350m),
                ("Kegalle", "Sabaragamuwa", "Ruwanwella Road, Kegalle", 7.2513m, 80.3464m),
                ("Ratnapura", "Sabaragamuwa", "Kuruwita, Ratnapura", 6.7790m, 80.3670m),
                ("Kalutara", "Western", "Panadura Road, Kalutara", 6.5854m, 79.9607m),
                ("Kandy", "Central", "Peradeniya Road, Kandy", 7.2906m, 80.6337m)
            };
            var newRequests = new List<AssistanceRequest>(60);
            for (var i = 0; i < 60; i++)
            {
                var location = locations[i % locations.Length];
                var crisis = i % 3 == 2 ? landslide : flood;
                var area = crisis.Id == flood.Id ? floodAreas[i % floodAreas.Length] : landslideAreas[i % landslideAreas.Length];
                var priority = priorities[i % priorities.Length];
                var status = statuses[i / 6];
                var affected = 1 + i % 7;
                var created = now.AddDays(-(i % 22) - 1).AddHours(i % 12);
                newRequests.Add(new AssistanceRequest
                {
                    ReferenceNumber = $"REQ-{now.Year}-{123 + i:000000}",
                    RequesterUserId = citizen.Id,
                    HouseholdProfileId = i % 3 == 0 ? householdProfile.Id : null,
                    CrisisEventId = crisis.Id,
                    OperationalAreaId = area.Id,
                    Category = categories[i % categories.Length],
                    Title = RequestTitle(categories[i % categories.Length], location.District),
                    Priority = priority,
                    DeclaredPriority = priorities[(i + 1) % priorities.Length],
                    Description = RequestDescription(categories[i % categories.Length], affected, location.District),
                    Language = i % 3 == 0 ? "si" : i % 3 == 1 ? "en" : "ta",
                    AddressText = location.Address,
                    District = location.District,
                    Province = location.Province,
                    Latitude = location.Lat,
                    Longitude = location.Lng,
                    PeopleAffected = affected,
                    HouseholdSize = affected,
                    SpecialNeedsJson = i % 4 == 0 ? JsonSerializer.Serialize(new[] { "elderly_member" }) : "[]",
                    Status = status,
                    PriorityScore = priority switch { Priority.Critical => 92m, Priority.High => 72m, Priority.Medium => 48m, _ => 22m },
                    AssignedCaseManagerId = i % 6 == 0 || i / 6 >= 2 ? caseManager.Id : null,
                    AssignedTeam = i % 2 == 0 ? "North Response Team" : "Community Support Team",
                    DueByUtc = created.AddDays(2),
                    CreatedAtUtc = created,
                    UpdatedAtUtc = created.AddHours(2),
                    ClosedAtUtc = status is RequestStatus.Closed or RequestStatus.Rejected ? created.AddDays(1) : null
                });
            }
            db.AssistanceRequests.AddRange(newRequests);
            await db.SaveChangesAsync();

            foreach (var request in newRequests)
            {
                var path = StatusPath(request.Status);
                for (var step = 0; step < path.Length; step++)
                {
                    db.RequestHistories.Add(new RequestHistory
                    {
                        RequestId = request.Id,
                        FromStatus = step == 0 ? null : path[step - 1],
                        ToStatus = path[step],
                        ChangedByUserId = step == 0 ? citizen.Id : step % 2 == 0 ? coordinator.Id : caseManager.Id,
                        Note = step == 0 ? "Assistance request submitted by the household." : $"Request moved to {path[step]} after response team review.",
                        TimestampUtc = request.CreatedAtUtc.AddHours(step * 3)
                    });
                }
            }
            await db.SaveChangesAsync();
        }
        var requests = await db.AssistanceRequests.OrderBy(x => x.ReferenceNumber).ToListAsync();

        if (!await db.Skills.AnyAsync())
        {
            db.Skills.AddRange(
                new Skill { Name = "First Aid", Category = "Medical" },
                new Skill { Name = "Water Distribution", Category = "Logistics" },
                new Skill { Name = "Search and Rescue", Category = "Emergency Response" },
                new Skill { Name = "Driving", Category = "Transport" },
                new Skill { Name = "Sinhala-Tamil Translation", Category = "Communication" },
                new Skill { Name = "Childcare", Category = "Welfare" },
                new Skill { Name = "Counselling", Category = "Protection" },
                new Skill { Name = "Shelter Setup", Category = "Shelter" });
            await db.SaveChangesAsync();
        }
        var skills = await db.Skills.ToListAsync();
        if (!await db.Volunteers.AnyAsync())
        {
            var volunteerUsers = new[] { citizen, userByRole[UserRole.VolunteerCoordinator], caseManager, resourceManager, partnerOfficer, donorOfficer };
            var volunteerStatuses = new[] { VolunteerStatus.Available, VolunteerStatus.OnTask, VolunteerStatus.Available, VolunteerStatus.Unavailable, VolunteerStatus.Available, VolunteerStatus.OnTask };
            var verification = new[] { VerificationStatus.Verified, VerificationStatus.Verified, VerificationStatus.Verified, VerificationStatus.Pending, VerificationStatus.Rejected, VerificationStatus.Verified };
            for (var i = 0; i < volunteerUsers.Length; i++)
            {
                var assignedCrisis = i == 3 ? landslide : flood;
                db.Volunteers.Add(new Volunteer
                {
                    UserId = volunteerUsers[i].Id,
                    CrisisEventId = assignedCrisis.Id,
                    Phone = volunteerUsers[i].Phone,
                    HomeLatitude = i == 3 ? 6.9850m : 6.9687m + i * 0.002m,
                    HomeLongitude = i == 3 ? 81.0550m : 79.9221m + i * 0.002m,
                    AddressText = i == 3 ? "Passara Road, Badulla" : (i % 2 == 0 ? "Biyagama Road, Kelaniya" : "Kolonnawa Road, Colombo"),
                    District = i == 3 ? "Badulla" : (i % 2 == 0 ? "Gampaha" : "Colombo"),
                    Province = i == 3 ? "Uva" : "Western",
                    MaxTravelKm = 20m + (i * 5m),
                    Languages = i % 2 == 0 ? "si,en" : "si,ta,en",
                    VerificationStatus = verification[i],
                    VerifiedByUserId = verification[i] == VerificationStatus.Verified ? volunteerCoordinator.Id : null,
                    VerifiedAtUtc = verification[i] == VerificationStatus.Verified ? now.AddDays(-5) : null,
                    Status = volunteerStatuses[i],
                    CreatedAtUtc = now.AddDays(-15 + i)
                });
            }
            await db.SaveChangesAsync();
            var volunteers = await db.Volunteers.OrderBy(x => x.CreatedAtUtc).ToListAsync();
            for (var i = 0; i < volunteers.Count; i++)
            {
                var day = (DayOfWeek)((i + 1) % 7);
                db.VolunteerAvailabilities.AddRange(
                    new VolunteerAvailability { VolunteerId = volunteers[i].Id, DayOfWeek = day, StartTime = new TimeOnly(8, 0), EndTime = new TimeOnly(13, 0) },
                    new VolunteerAvailability { VolunteerId = volunteers[i].Id, DayOfWeek = (DayOfWeek)(((int)day + 2) % 7), StartTime = new TimeOnly(14, 0), EndTime = new TimeOnly(19, 0) });
                var skill = skills[i % skills.Count];
                db.VolunteerSkills.Add(new VolunteerSkill { VolunteerId = volunteers[i].Id, SkillId = skill.Id, Level = 3 + i % 3 });
                if (i % 2 == 0)
                    db.VolunteerSkills.Add(new VolunteerSkill { VolunteerId = volunteers[i].Id, SkillId = skills[(i + 1) % skills.Count].Id, Level = 2 + i % 3 });
            }
            await db.SaveChangesAsync();

            var tasks = new List<VolunteerTask>();
            var taskStatuses = Enum.GetValues<VolunteerTaskStatus>();
            for (var i = 0; i < 10; i++)
            {
                var crisis = i < 7 ? flood : landslide;
                var area = crisis.Id == flood.Id ? floodAreas[i % floodAreas.Length] : landslideAreas[i % landslideAreas.Length];
                var taskStatus = taskStatuses[i % taskStatuses.Length];
                var isPast = taskStatus is VolunteerTaskStatus.Completed or VolunteerTaskStatus.Cancelled;
                var startsAt = isPast ? now.AddDays(-2 - (i % 3)) : now.AddHours(2 + (i % 4) * 6);
                var endsAt = isPast ? startsAt.AddHours(4) : now.AddDays(1 + (i % 5)).AddHours(4);
                var district = crisis.Id == flood.Id ? (i % 2 == 0 ? "Gampaha" : "Colombo") : "Badulla";
                var province = crisis.Id == flood.Id ? "Western" : "Uva";
                tasks.Add(new VolunteerTask
                {
                    CrisisEventId = crisis.Id,
                    OperationalAreaId = area.Id,
                    RequestId = requests[(i * 4) % requests.Count].Id,
                    Title = new[] { "Distribute drinking water", "Set up family shelter", "Deliver medicine", "Translate for affected families", "Conduct household welfare checks" }[i % 5],
                    Description = "Support the local response team and report completion to the volunteer coordinator.",
                    RequiredSkillId = skills[i % skills.Count].Id,
                    VolunteersNeeded = 2 + i % 4,
                    Latitude = area.CenterLatitude,
                    Longitude = area.CenterLongitude,
                    AddressText = area.Name,
                    District = district,
                    Province = province,
                    StartsAtUtc = startsAt,
                    EndsAtUtc = endsAt,
                    Status = taskStatus,
                    CreatedByUserId = volunteerCoordinator.Id,
                    CreatedAtUtc = now.AddDays(-i)
                });
            }
            db.VolunteerTasks.AddRange(tasks);
            await db.SaveChangesAsync();
            for (var i = 0; i < 5; i++)
                db.TaskAssignments.Add(new TaskAssignment { VolunteerTaskId = tasks[i].Id, VolunteerId = volunteers[i].Id, Status = i % 2 == 0 ? AssignmentStatus.Accepted : AssignmentStatus.Completed, OfferedAtUtc = now.AddDays(-i - 1), RespondedAtUtc = now.AddDays(-i), CompletedAtUtc = i % 2 == 1 ? now.AddDays(-i).AddHours(3) : null, HoursWorked = i % 2 == 1 ? 3.5m : null });
            if (tasks.Count > 6 && volunteers.Count > 0)
            {
                db.TaskAssignments.AddRange(
                    new TaskAssignment { VolunteerTaskId = tasks[5].Id, VolunteerId = volunteers[0].Id, Status = AssignmentStatus.Offered, OfferedAtUtc = now.AddHours(-3) },
                    new TaskAssignment { VolunteerTaskId = tasks[6].Id, VolunteerId = volunteers[0].Id, Status = AssignmentStatus.Completed, OfferedAtUtc = now.AddDays(-3), RespondedAtUtc = now.AddDays(-3).AddHours(1), CompletedAtUtc = now.AddDays(-2), HoursWorked = 3.5m });
            }
            await db.SaveChangesAsync();
        }

        if (!await db.Donors.AnyAsync())
        {
            db.Donors.AddRange(
                new Donor { UserId = citizen.Id, DisplayName = "Kavindi Perera", Email = citizen.Email },
                new Donor { OrganisationId = privatePartner.Id, DisplayName = "Island Logistics Services", Email = "partners@islandlogistics.lk" },
                new Donor { OrganisationId = partnerOrganisation.Id, DisplayName = "Sri Lanka Red Cross Society", Email = "relief@redcross.lk" },
                new Donor { DisplayName = "Anonymous Colombo Family", IsAnonymous = true });
            await db.SaveChangesAsync();
        }
        var donors = await db.Donors.ToListAsync();

        if (!await db.Campaigns.AnyAsync())
        {
            db.Campaigns.AddRange(
                new Campaign { Name = "Kelani Flood Family Recovery", Description = "Fund food, clean water, medical supplies, and temporary accommodation for flood-affected families.", CrisisEventId = flood.Id, TargetAmount = 25000000m, Currency = "LKR", StartsAtUtc = flood.StartedAtUtc, EndsAtUtc = now.AddDays(18), Status = CampaignStatus.Active, CreatedByUserId = donorOfficer.Id },
                new Campaign { Name = "Badulla Landslide Emergency Fund", Description = "Provide safe shelter, transport, and essential supplies to households displaced by landslides.", CrisisEventId = landslide.Id, TargetAmount = 12000000m, Currency = "LKR", StartsAtUtc = landslide.StartedAtUtc, EndsAtUtc = now.AddDays(25), Status = CampaignStatus.Active, CreatedByUserId = donorOfficer.Id },
                new Campaign { Name = "Western Province Preparedness Drive", Description = "Build emergency stocks and improve community preparedness across Western Province.", CrisisEventId = flood.Id, TargetAmount = 8000000m, Currency = "LKR", StartsAtUtc = now.AddDays(-50), EndsAtUtc = now.AddDays(-3), Status = CampaignStatus.Completed, CreatedByUserId = donorOfficer.Id });
            await db.SaveChangesAsync();
        }
        var campaigns = await db.Campaigns.OrderBy(x => x.Name).ToListAsync();
        if (!await db.Donations.AnyAsync())
        {
            for (var i = 0; i < 18; i++)
            {
                var isMonetary = i % 3 == 0;
                var donor = donors[i % donors.Count];
                var campaign = campaigns[i % campaigns.Count];
                var donation = new Donation
                {
                    DonorId = donor.Id,
                    CampaignId = campaign.Id,
                    DonorName = donor.IsAnonymous ? "Anonymous donor" : donor.DisplayName,
                    Type = isMonetary ? DonationType.Monetary : DonationType.Material,
                    Amount = isMonetary ? 25000m + (i * 17500m) : null,
                    Currency = "LKR",
                    ResourceTypeId = isMonetary ? null : resourceTypes[i % resourceTypes.Count].Id,
                    Quantity = isMonetary ? null : 30m + (i * 5m),
                    MaterialDescription = isMonetary ? null : $"Relief supply contribution #{i + 1}",
                    Status = i % 3 == 0 ? DonationStatus.Received : i % 3 == 1 ? DonationStatus.Allocated : DonationStatus.Utilized,
                    IsFlagged = i == 16,
                    FlagReason = i == 16 ? "Large one-off pledge awaiting donor verification." : null,
                    ReceivedAtUtc = now.AddDays(-i - 1),
                    CreatedAtUtc = now.AddDays(-i - 1)
                };
                if (!isMonetary)
                {
                    var itemType = resourceTypes[i % resourceTypes.Count];
                    donation.Items.Add(new DonationItem { Name = itemType.Name, Quantity = donation.Quantity!.Value, Unit = itemType.Unit });
                }
                db.Donations.Add(donation);
            }
            await db.SaveChangesAsync();
        }

        if (!await db.ResourceAllocations.AnyAsync())
        {
            var inventory = await db.InventoryItems.OrderBy(x => x.WarehouseId).ToListAsync();
            for (var i = 0; i < 16; i++)
                db.ResourceAllocations.Add(new ResourceAllocation
                {
                    RequestId = requests[(i * 3) % requests.Count].Id,
                    InventoryItemId = inventory[i % inventory.Count].Id,
                    Quantity = 10m + i * 2m,
                    RecipientLabel = $"Household {i + 1}, {requests[(i * 3) % requests.Count].District}",
                    Notes = i % 2 == 0 ? "Prioritised for emergency response." : "Distribution scheduled through the local relief centre.",
                    Status = (AllocationStatus)(i % 4),
                    AllocatedByUserId = resourceManager.Id,
                    ApprovedByUserId = coordinator.Id,
                    CreatedAtUtc = now.AddDays(-i),
                    ApprovedAtUtc = now.AddDays(-i).AddHours(2)
                });
            await db.SaveChangesAsync();
        }

        if (!await db.DispatchRecords.AnyAsync())
        {
            var seededAllocations = await db.ResourceAllocations
                .Where(a => a.Status == AllocationStatus.Allocated
                         || a.Status == AllocationStatus.Dispatched
                         || a.Status == AllocationStatus.Delivered)
                .OrderBy(a => a.CreatedAtUtc)
                .ToListAsync();

            var vehicles = new[]
            {
                "WP LKA-4521 (Covered Relief Truck)",
                "WP CAA-8194 (DMC Supply Van)",
                "UV BGA-3012 (4x4 Field Pickup)",
                "WP ND-6740 (Water Bowser Lorry)"
            };
            var drivers = new[]
            {
                ("Ruwan Perera", "+94772345612"),
                ("Kasun Jayawardena", "+94714567823"),
                ("Nimal Dissanayake", "+94769871234"),
                ("Tharindu Silva", "+94775123490")
            };

            for (var i = 0; i < seededAllocations.Count; i++)
            {
                var alloc = seededAllocations[i];
                var (driverName, driverPhone) = drivers[i % drivers.Length];
                var dispatchStatus = alloc.Status switch
                {
                    AllocationStatus.Delivered => DispatchStatus.Delivered,
                    AllocationStatus.Dispatched => DispatchStatus.InTransit,
                    _ => DispatchStatus.Scheduled
                };
                DateTime? dispatchedAt = dispatchStatus is DispatchStatus.InTransit or DispatchStatus.Delivered
                    ? alloc.CreatedAtUtc.AddHours(3)
                    : null;
                DateTime? deliveredAt = dispatchStatus == DispatchStatus.Delivered
                    ? alloc.CreatedAtUtc.AddHours(5)
                    : null;

                db.DispatchRecords.Add(new DispatchRecord
                {
                    ResourceAllocationId = alloc.Id,
                    VehicleDescription   = vehicles[i % vehicles.Length],
                    DriverName           = driverName,
                    DriverPhone          = driverPhone,
                    Status               = dispatchStatus,
                    DispatchedAtUtc      = dispatchedAt,
                    DeliveredAtUtc       = deliveredAt,
                    RouteDistanceKm      = Math.Round(6.5m + (i % 5) * 4.2m, 2),
                    EstimatedMinutes     = 20 + (i % 5) * 12,
                    Notes                = "Coordinated via ReliefHub Western/Uva logistics dispatch desk."
                });
            }

            if (seededAllocations.Count > 0)
                await db.SaveChangesAsync();
        }

        if (!await db.CommunicationTemplates.AnyAsync())
        {
            db.CommunicationTemplates.AddRange(
                new CommunicationTemplate { Name = "Flood safety update - English", Type = CommunicationType.Sms, Subject = "Flood safety update", Body = "ReliefHub update: {message}. Visit your nearest relief centre for assistance.", Language = "en", VariablesJson = "[\"message\"]" },
                new CommunicationTemplate { Name = "Flood safety update - Sinhala", Type = CommunicationType.Sms, Subject = "ගංවතුර ආරක්ෂක දැනුම්දීම", Body = "ReliefHub දැනුම්දීම: {message}", Language = "si", VariablesJson = "[\"message\"]" },
                new CommunicationTemplate { Name = "Volunteer mobilisation email", Type = CommunicationType.Email, Subject = "Volunteer support requested", Body = "We need your support with {task} in {district}.", Language = "en", VariablesJson = "[\"task\",\"district\"]" },
                new CommunicationTemplate { Name = "Shelter opening notice", Type = CommunicationType.Push, Subject = "Relief centre information", Body = "A relief centre is open at {location}.", Language = "en", VariablesJson = "[\"location\"]" });
            await db.SaveChangesAsync();
        }
        var templates = await db.CommunicationTemplates.ToListAsync();
        if (!await db.CommunicationBatches.AnyAsync())
        {
            var communicationTypes = Enum.GetValues<CommunicationType>();
            var communicationStatuses = Enum.GetValues<CommunicationStatus>();
            for (var i = 0; i < 12; i++)
                db.CommunicationBatches.Add(new CommunicationBatch
                {
                    Type = communicationTypes[i % communicationTypes.Length],
                    Subject = new[] { "Kelani flood safety and relief update", "Volunteer distribution schedule", "Badulla shelter and transport update" }[i % 3],
                    Body = "ReliefHub response teams are coordinating local assistance. Contact your divisional relief centre for current information.",
                    RecipientCount = 420 + i * 85,
                    DeliveredCount = i % 4 == 2 ? 0 : 390 + i * 70,
                    FailedCount = i % 4 == 2 ? 24 : 5 + i,
                    IsDuplicateSuppressed = i == 10,
                    TemplateId = templates[i % templates.Count].Id,
                    Language = i % 3 == 0 ? "en" : i % 3 == 1 ? "si" : "ta",
                    Status = communicationStatuses[i % communicationStatuses.Length],
                    CrisisEventId = i < 8 ? flood.Id : landslide.Id,
                    SentAtUtc = i % 4 == 0 ? null : now.AddDays(-i),
                    CreatedAtUtc = now.AddDays(-i)
                });
            await db.SaveChangesAsync();
        }

        if (!await db.PartnerRequests.AnyAsync())
        {
            var partnerTargets = new[] { partnerOrganisation, ngo, privatePartner, internationalPartner };
            var requestTypes = Enum.GetValues<PartnerRequestType>();
            var requestStatuses = Enum.GetValues<PartnerRequestStatus>();
            for (var i = 0; i < 8; i++)
                db.PartnerRequests.Add(new PartnerRequest
                {
                    RequestingOrganisationId = hq.Id,
                    PartnerOrganisationId = partnerTargets[i % partnerTargets.Length].Id,
                    Type = requestTypes[i % requestTypes.Length],
                    Description = new[] { "Provide bottled water and dry food for Kelani flood shelters.", "Deploy trained nurses and first-aid staff to the district relief centre.", "Coordinate daily transport and household needs assessment." }[i % 3],
                    ResourceTypeId = i % 3 == 0 ? resourceByName["Drinking Water"].Id : null,
                    Quantity = i % 3 == 0 ? 1200m + i * 100m : null,
                    Status = requestStatuses[i % requestStatuses.Length],
                    CrisisEventId = i < 6 ? flood.Id : landslide.Id,
                    CreatedByUserId = partnerOfficer.Id,
                    CreatedAtUtc = now.AddDays(-i - 1),
                    RespondedAtUtc = i % 3 == 0 ? now.AddDays(-i) : null
                });
            await db.SaveChangesAsync();
        }

        if (!await db.AuditEvents.AnyAsync())
        {
            var auditActors = new[] { coordinator, caseManager, resourceManager, donorOfficer, partnerOfficer, admin };
            var actions = new[] { "REQUEST_REVIEWED", "AI_RECOMMENDATION_APPROVED", "INVENTORY_ALLOCATED", "SHELTER_STATUS_UPDATED", "DONATION_RECEIVED", "PARTNER_REQUEST_ACCEPTED", "VOLUNTEER_VERIFIED", "COMMUNICATION_SENT", "CRISIS_EVENT_UPDATED", "REQUEST_ESCALATED", "CAMPAIGN_CREATED", "USER_ROLE_UPDATED" };
            for (var i = 0; i < 24; i++)
            {
                var actor = auditActors[i % auditActors.Length];
                db.AuditEvents.Add(new AuditEvent
                {
                    ActorUserId = actor.Id,
                    ActorName = actor.FullName,
                    ActorRole = actor.Role.ToString(),
                    IsAiRelated = i % 4 == 1,
                    Action = actions[i % actions.Length],
                    EntityType = i % 3 == 0 ? "AssistanceRequest" : i % 3 == 1 ? "ResourceAllocation" : "CrisisEvent",
                    EntityId = requests[i % requests.Count].Id.ToString(),
                    Details = "Development demo audit record for incident response review.",
                    OriginalValue = i % 2 == 0 ? "under_review" : null,
                    NewValue = i % 2 == 0 ? "verified" : null,
                    IpAddress = $"10.20.1.{20 + i}",
                    TimestampUtc = now.AddHours(-i * 4)
                });
            }
            await db.SaveChangesAsync();
        }

        if (!await db.Notifications.AnyAsync())
        {
            var noticeUsers = new[] { citizen, coordinator, caseManager, resourceManager, shelterAdmin, volunteerCoordinator, donorOfficer, partnerOfficer, admin };
            var noticeTypes = Enum.GetValues<NotificationType>();
            var channels = Enum.GetValues<NotificationChannel>();
            for (var i = 0; i < noticeUsers.Length; i++)
                db.Notifications.Add(new Notification
                {
                    RecipientUserId = noticeUsers[i].Id,
                    Severity = noticeTypes[i % noticeTypes.Length],
                    ActionUrl = i == 0 ? "/citizen/requests" : "/dashboard",
                    Channel = channels[i % channels.Length],
                    TemplateKey = "demo.response_update",
                    Subject = new[] { "Request received", "Relief operation update", "Action required", "Volunteer coordination update" }[i % 4],
                    Body = "ReliefHub has an update related to the current Sri Lanka response operation.",
                    Language = i % 3 == 0 ? "si" : "en",
                    EventId = Guid.NewGuid(),
                    Status = NotificationStatus.Sent,
                    AttemptCount = 1,
                    ScheduledAtUtc = now.AddDays(-i),
                    SentAtUtc = now.AddDays(-i),
                    ReadAtUtc = i % 2 == 0 ? now.AddDays(-i).AddHours(1) : null,
                    CreatedAtUtc = now.AddDays(-i)
                });
            await db.SaveChangesAsync();
        }

        // Module D demo seed data: additional Sri Lanka shelters (Colombo, Ratnapura, Batticaloa),
        // shelter allocations, service areas, and cached routes.
        if (!await db.Shelters.AnyAsync(s => s.Name == "Ratnapura District School"))
        {
            var extraShelters = new[]
            {
                new Shelter { Name = "Maligawatta Community Hall", OrganisationId = hq.Id, CrisisEventId = flood.Id, OperationalAreaId = floodAreas[1].Id, AddressText = "Maligawatta Rd, Colombo 10", District = "Colombo", Province = "Western", Latitude = 6.9380m, Longitude = 79.8730m, Capacity = 200, CurrentOccupancy = 156, IsAccessible = true, Status = ShelterStatus.Open, ContactPhone = "+94112345678", ContactPerson = "Saman Kumara", ManagerUserId = shelterAdmin.Id },
                new Shelter { Name = "Ratnapura District School", OrganisationId = ngo.Id, CrisisEventId = landslide.Id, OperationalAreaId = landslideAreas[0].Id, AddressText = "Central Ratnapura", District = "Ratnapura", Province = "Sabaragamuwa", Latitude = 6.6920m, Longitude = 80.3950m, Capacity = 150, CurrentOccupancy = 98, IsAccessible = true, Status = ShelterStatus.Open, ContactPhone = "+94452223344", ContactPerson = "Pradeep Silva", ManagerUserId = shelterAdmin.Id },
                new Shelter { Name = "Batticaloa Community Centre", OrganisationId = partnerOrganisation.Id, CrisisEventId = landslide.Id, OperationalAreaId = landslideAreas[1].Id, AddressText = "Batticaloa Town", District = "Batticaloa", Province = "Eastern", Latitude = 7.7250m, Longitude = 81.6900m, Capacity = 250, CurrentOccupancy = 134, IsAccessible = true, Status = ShelterStatus.Open, ContactPhone = "+94653334455", ContactPerson = "Thilak Rajapakse", ManagerUserId = shelterAdmin.Id }
            };
            db.Shelters.AddRange(extraShelters);
            await db.SaveChangesAsync();
            db.ShelterFacilities.AddRange(
                new ShelterFacility { ShelterId = extraShelters[0].Id, Type = FacilityType.Medical, IsAvailable = true, Notes = "First aid & nurse desk" },
                new ShelterFacility { ShelterId = extraShelters[0].Id, Type = FacilityType.Wheelchair, IsAvailable = true, Notes = "Wheelchair ramp & ground floor" },
                new ShelterFacility { ShelterId = extraShelters[0].Id, Type = FacilityType.Food, IsAvailable = true, Notes = "Meals 3x daily" },
                new ShelterFacility { ShelterId = extraShelters[1].Id, Type = FacilityType.Food, IsAvailable = true, Notes = "Meals 2x daily" },
                new ShelterFacility { ShelterId = extraShelters[1].Id, Type = FacilityType.Water, IsAvailable = true, Notes = "Clean water supply" },
                new ShelterFacility { ShelterId = extraShelters[2].Id, Type = FacilityType.Power, IsAvailable = true, Notes = "Backup generator" },
                new ShelterFacility { ShelterId = extraShelters[2].Id, Type = FacilityType.Wheelchair, IsAvailable = true, Notes = "Ramp access" });
            await db.SaveChangesAsync();
        }

        if (!await db.ShelterAllocations.AnyAsync())
        {
            var seededShelters = await db.Shelters.OrderBy(s => s.Name).ToListAsync();
            if (seededShelters.Count > 0)
            {
                db.ShelterAllocations.AddRange(
                    new ShelterAllocation { ShelterId = seededShelters[0].Id, HouseholdProfileId = householdProfile.Id, RequestId = requests[0].Id, PeopleCount = 4, Status = ShelterAllocationStatus.CheckedIn, AllocatedByUserId = shelterAdmin.Id, AllocatedAtUtc = now.AddDays(-2), CheckedInAtUtc = now.AddDays(-2) },
                    new ShelterAllocation { ShelterId = seededShelters[Math.Min(1, seededShelters.Count - 1)].Id, HouseholdProfileId = householdProfile.Id, RequestId = requests[1].Id, PeopleCount = 3, Status = ShelterAllocationStatus.Reserved, AllocatedByUserId = shelterAdmin.Id, AllocatedAtUtc = now.AddHours(-6) });
                await db.SaveChangesAsync();
            }
        }

        if (!await db.ServiceAreas.AnyAsync())
        {
            db.ServiceAreas.AddRange(
                new ServiceArea { CrisisEventId = flood.Id, Name = "Colombo & Kelaniya Relief Zone", CenterLatitude = 6.9535m, CenterLongitude = 79.9050m, RadiusKm = 15m, Type = "ServiceCentre" },
                new ServiceArea { CrisisEventId = flood.Id, Name = "Gampaha Mobile Distribution Hub", CenterLatitude = 7.0840m, CenterLongitude = 80.0098m, RadiusKm = 12m, Type = "DistributionHub" },
                new ServiceArea { CrisisEventId = landslide.Id, Name = "Badulla & Passara Emergency Sector", CenterLatitude = 6.9850m, CenterLongitude = 81.0550m, RadiusKm = 20m, Type = "ServiceCentre" },
                new ServiceArea { CrisisEventId = landslide.Id, Name = "Ratnapura Landslide Response Zone", CenterLatitude = 6.6828m, CenterLongitude = 80.3992m, RadiusKm = 25m, Type = "MedicalOutpost" });
            await db.SaveChangesAsync();
        }

        if (!await db.RouteCaches.AnyAsync())
        {
            db.RouteCaches.AddRange(
                new RouteCache { OriginLatitude = 6.9271m, OriginLongitude = 79.8612m, DestinationLatitude = 6.9687m, DestinationLongitude = 79.9221m, DistanceKm = 9.40m, DurationMinutes = 22, Provider = "osrm", CachedAtUtc = now, ExpiresAtUtc = now.AddHours(24) },
                new RouteCache { OriginLatitude = 6.9632m, OriginLongitude = 79.8783m, DestinationLatitude = 6.9320m, DestinationLongitude = 79.8947m, DistanceKm = 4.80m, DurationMinutes = 12, Provider = "osrm", CachedAtUtc = now, ExpiresAtUtc = now.AddHours(24) });
            await db.SaveChangesAsync();
        }

        // Module E demo seed data: donation allocations, expenditures, emergency announcements,
        // multilingual templates (en/si/ta), and historical KPI snapshots.
        if (!await db.DonationAllocations.AnyAsync())
        {
            var monetaryDonations = await db.Donations
                .Where(d => d.Type == DonationType.Monetary && d.Amount != null)
                .OrderBy(d => d.CreatedAtUtc)
                .ToListAsync();

            if (monetaryDonations.Count > 0)
            {
                db.DonationAllocations.AddRange(
                    new DonationAllocation
                    {
                        DonationId = monetaryDonations[0].Id,
                        CrisisEventId = flood.Id,
                        Amount = Math.Min(monetaryDonations[0].Amount!.Value, 25000m),
                        Purpose = "Dry rations and drinking water packs for Kelaniya families",
                        ApprovedByUserId = donorOfficer.Id,
                        AllocatedAtUtc = now.AddDays(-6)
                    },
                    new DonationAllocation
                    {
                        DonationId = monetaryDonations[Math.Min(1, monetaryDonations.Count - 1)].Id,
                        CrisisEventId = landslide.Id,
                        Amount = Math.Min(monetaryDonations[Math.Min(1, monetaryDonations.Count - 1)].Amount!.Value, 30000m),
                        Purpose = "Emergency temporary shelter and blankets in Badulla",
                        ApprovedByUserId = donorOfficer.Id,
                        AllocatedAtUtc = now.AddDays(-3)
                    });
                await db.SaveChangesAsync();
            }
        }

        if (!await db.Expenditures.AnyAsync())
        {
            db.Expenditures.AddRange(
                new Expenditure { CampaignId = campaigns[0].Id, Amount = 18500m, Description = "Purchased bottled water and dry food parcels", Category = "Direct Household Aid", SpentAtUtc = now.AddDays(-4), RecordedByUserId = donorOfficer.Id },
                new Expenditure { CampaignId = campaigns[0].Id, Amount = 6500m, Description = "Rescue boat fuel and logistics dispatch in Kelaniya", Category = "Rescue Logistics", SpentAtUtc = now.AddDays(-2), RecordedByUserId = donorOfficer.Id },
                new Expenditure { CampaignId = campaigns[1].Id, Amount = 14000m, Description = "Thermal blankets and hygiene kits for Badulla relief centre", Category = "Shelter Supplies", SpentAtUtc = now.AddDays(-1), RecordedByUserId = donorOfficer.Id });
            await db.SaveChangesAsync();
        }

        if (!await db.EmergencyAnnouncements.AnyAsync())
        {
            db.EmergencyAnnouncements.AddRange(
                new EmergencyAnnouncement
                {
                    CrisisEventId = flood.Id,
                    OperationalAreaId = floodAreas[0].Id,
                    Title = "Kelani River Flood Advisory - Kelaniya & Kolonnawa",
                    Message = "Water levels remain elevated along the lower Kelani River basin. Households in low-lying zones should relocate to Kelaniya Divisional Relief Centre or Kolonnawa Public Hall.",
                    Languages = "en,si,ta",
                    Severity = Severity.Critical,
                    CreatedByUserId = coordinator.Id,
                    ApprovedByUserId = coordinator.Id,
                    PublishedAtUtc = now.AddHours(-18)
                },
                new EmergencyAnnouncement
                {
                    CrisisEventId = landslide.Id,
                    OperationalAreaId = landslideAreas[0].Id,
                    Title = "Passara Slope Stability Watch",
                    Message = "Avoid steep hillside roads in Passara and Hali-Ela during heavy rainfall. Report ground cracks to 117 immediately.",
                    Languages = "en,si,ta",
                    Severity = Severity.High,
                    CreatedByUserId = admin.Id
                });
            await db.SaveChangesAsync();
        }

        if (!await db.CommunicationTemplates.AnyAsync(t => t.Name == "request.status_changed" && t.Language == "ta"))
        {
            db.CommunicationTemplates.AddRange(
                new CommunicationTemplate { Name = "request.status_changed", Type = CommunicationType.Sms, Subject = "Request {referenceNumber} Updated", Body = "Your request {referenceNumber} changed from {fromStatus} to {toStatus}. {note}", Language = "en", VariablesJson = "[\"referenceNumber\",\"fromStatus\",\"toStatus\",\"note\"]" },
                new CommunicationTemplate { Name = "request.status_changed", Type = CommunicationType.Sms, Subject = "ආධාර ඉල්ලීම {referenceNumber} යාවත්කාලීන විය", Body = "ඔබගේ ඉල්ලීම ({referenceNumber}) {fromStatus} සිට {toStatus} දක්වා වෙනස් විය.", Language = "si", VariablesJson = "[\"referenceNumber\",\"fromStatus\",\"toStatus\"]" },
                new CommunicationTemplate { Name = "request.status_changed", Type = CommunicationType.Sms, Subject = "கோரிக்கை {referenceNumber} புதுப்பிக்கப்பட்டது", Body = "உங்கள் உதவி கோரிக்கை ({referenceNumber}) {toStatus} நிலைக்கு மாற்றப்பட்டது.", Language = "ta", VariablesJson = "[\"referenceNumber\",\"toStatus\"]" });
            await db.SaveChangesAsync();
        }

        if (!await db.KpiSnapshots.AnyAsync())
        {
            for (var h = 23; h >= 0; h -= 3)
            {
                var ts = now.AddHours(-h);
                db.KpiSnapshots.AddRange(
                    new KpiSnapshot { CapturedAtUtc = ts, CrisisEventId = null, MetricName = "open_cases", Value = 40 + (h % 5) },
                    new KpiSnapshot { CapturedAtUtc = ts, CrisisEventId = null, MetricName = "avg_response_time_hrs", Value = 3.2m + ((h % 4) * 0.25m) },
                    new KpiSnapshot { CapturedAtUtc = ts, CrisisEventId = null, MetricName = "resource_utilisation", Value = 68m + (h % 7) },
                    new KpiSnapshot { CapturedAtUtc = ts, CrisisEventId = null, MetricName = "shelter_occupancy_rate", Value = 64m + (h % 6) },
                    new KpiSnapshot { CapturedAtUtc = ts, CrisisEventId = null, MetricName = "ai_override_rate", Value = 16m + (h % 4) });
            }
            await db.SaveChangesAsync();
        }
    }

    private static RequestStatus[] StatusPath(RequestStatus status) => status switch
    {
        RequestStatus.Submitted => [RequestStatus.Submitted],
        RequestStatus.UnderReview => [RequestStatus.Submitted, RequestStatus.UnderReview],
        RequestStatus.Verified => [RequestStatus.Submitted, RequestStatus.UnderReview, RequestStatus.Verified],
        RequestStatus.Approved => [RequestStatus.Submitted, RequestStatus.UnderReview, RequestStatus.Verified, RequestStatus.Approved],
        RequestStatus.Allocated => [RequestStatus.Submitted, RequestStatus.UnderReview, RequestStatus.Verified, RequestStatus.Approved, RequestStatus.Allocated],
        RequestStatus.Dispatched => [RequestStatus.Submitted, RequestStatus.UnderReview, RequestStatus.Verified, RequestStatus.Approved, RequestStatus.Allocated, RequestStatus.Dispatched],
        RequestStatus.Delivered => [RequestStatus.Submitted, RequestStatus.UnderReview, RequestStatus.Verified, RequestStatus.Approved, RequestStatus.Allocated, RequestStatus.Dispatched, RequestStatus.Delivered],
        RequestStatus.Closed => [RequestStatus.Submitted, RequestStatus.UnderReview, RequestStatus.Verified, RequestStatus.Approved, RequestStatus.Allocated, RequestStatus.Dispatched, RequestStatus.Delivered, RequestStatus.Closed],
        RequestStatus.Rejected => [RequestStatus.Submitted, RequestStatus.UnderReview, RequestStatus.Verified, RequestStatus.Rejected],
        RequestStatus.Escalated => [RequestStatus.Submitted, RequestStatus.UnderReview, RequestStatus.Escalated],
        _ => [RequestStatus.Submitted]
    };

    private static string RequestTitle(RequestCategory category, string district) => category switch
    {
        RequestCategory.Food => $"Food supplies for family in {district}",
        RequestCategory.Water => $"Safe drinking water needed in {district}",
        RequestCategory.Shelter => $"Temporary shelter for displaced household in {district}",
        RequestCategory.Medical => $"Medical assistance request in {district}",
        RequestCategory.Clothing => $"Clothing and bedding support in {district}",
        RequestCategory.Sanitation => $"Hygiene and sanitation supplies in {district}",
        RequestCategory.Education => $"Learning supplies for children in {district}",
        RequestCategory.Psychosocial => $"Community wellbeing support in {district}",
        RequestCategory.Transport => $"Emergency transport request in {district}",
        _ => $"Other emergency support request in {district}"
    };

    private static string RequestDescription(RequestCategory category, int householdSize, string district) =>
        $"A {householdSize}-person household in {district} requests {category.ToString().ToLowerInvariant()} assistance following the current emergency. The family has been contacted through the community response network.";
}
