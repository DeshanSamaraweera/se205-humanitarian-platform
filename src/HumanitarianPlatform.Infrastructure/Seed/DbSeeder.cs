using System.Text.Json;
using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Application.Common;
using HumanitarianPlatform.Domain;
using HumanitarianPlatform.Domain.Security;
using HumanitarianPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HumanitarianPlatform.Infrastructure.Seed;

/// <summary>
/// Idempotent seeding. Roles and permissions are always ensured (they are data, not code).
/// Demo accounts and sample operational data are added once, in Development only.
/// </summary>
public class DbSeeder
{
    public const string DemoPassword = "Demo@2026!";

    // Demo area for the sample shelters and stock. Change these two numbers to the area you will show in your demo.
    private const double CentreLatitude = 46.2044;
    private const double CentreLongitude = 6.1432;

    private readonly AppDbContext _db;
    private readonly IPasswordHasher _hasher;
    private readonly ILogger<DbSeeder> _logger;

    public DbSeeder(AppDbContext db, IPasswordHasher hasher, ILogger<DbSeeder> logger)
    {
        _db = db;
        _hasher = hasher;
        _logger = logger;
    }

    public async Task SeedAsync(bool includeDemoData, CancellationToken ct = default)
    {
        await SeedRolesAndPermissionsAsync(ct);
        if (includeDemoData)
        {
            await SeedDemoDataAsync(ct);
            await SeedSampleRequestsAsync(ct);
            await SeedVolunteersAndDonationsAsync(ct);
        }
    }

    private async Task SeedRolesAndPermissionsAsync(CancellationToken ct)
    {
        var permissions = await _db.Permissions.ToDictionaryAsync(p => p.Name, ct);
        foreach (var name in Permissions.All.Where(n => !permissions.ContainsKey(n)))
        {
            var permission = new Permission { Name = name };
            _db.Permissions.Add(permission);
            permissions[name] = permission;
        }

        var roles = await _db.Roles.Include(r => r.Permissions).ToDictionaryAsync(r => r.Name, ct);
        foreach (var (roleName, granted) in Permissions.ByRole)
        {
            if (!roles.TryGetValue(roleName, out var role))
            {
                role = new Role { Name = roleName };
                _db.Roles.Add(role);
                roles[roleName] = role;
            }

            foreach (var permissionName in granted)
            {
                var permission = permissions[permissionName];
                if (role.Permissions.All(rp => rp.PermissionId != permission.Id))
                    role.Permissions.Add(new RolePermission { RoleId = role.Id, PermissionId = permission.Id });
            }
        }

        await _db.SaveChangesAsync(ct);
    }

    private async Task SeedDemoDataAsync(CancellationToken ct)
    {
        if (await _db.Users.AnyAsync(u => u.Email == "admin@demo.local", ct)) return;

        var roles = await _db.Roles.ToDictionaryAsync(r => r.Name, ct);

        var eoc = new Organisation { Name = "Regional Emergency Operations Centre", Type = OrganisationType.Government, CountryCode = "ZZ" };
        var relief = new Organisation { Name = "Relief Aid Network", Type = OrganisationType.Ngo, CountryCode = "ZZ" };
        var health = new Organisation { Name = "Community Health Services", Type = OrganisationType.Medical, CountryCode = "ZZ" };
        var fund = new Organisation { Name = "Global Donor Fund", Type = OrganisationType.Donor, CountryCode = "ZZ" };
        _db.Organisations.AddRange(eoc, relief, health, fund);

        var passwordHash = _hasher.Hash(DemoPassword);

        User AddUser(string email, string fullName, Organisation? organisation, string role)
        {
            var user = new User { Email = email, FullName = fullName, PasswordHash = passwordHash, OrganisationId = organisation?.Id };
            user.Roles.Add(new UserRole { UserId = user.Id, RoleId = roles[role].Id });
            _db.Users.Add(user);
            return user;
        }

        var admin = AddUser("admin@demo.local", "Demo System Administrator", eoc, RoleNames.SystemAdministrator);
        AddUser("coordinator@demo.local", "Demo Emergency Coordinator", eoc, RoleNames.EmergencyCoordinator);
        AddUser("casemanager@demo.local", "Demo Case Manager", eoc, RoleNames.CaseManager);
        AddUser("logistics@demo.local", "Demo Logistics Manager", relief, RoleNames.LogisticsManager);
        AddUser("shelter@demo.local", "Demo Shelter Administrator", relief, RoleNames.ShelterAdministrator);
        AddUser("volunteer@demo.local", "Demo Volunteer Coordinator", relief, RoleNames.VolunteerCoordinator);
        AddUser("donor@demo.local", "Demo Donor Officer", fund, RoleNames.DonorOfficer);
        AddUser("partner@demo.local", "Demo Partner Officer", health, RoleNames.PartnerOfficer);
        AddUser("affected@demo.local", "Demo Affected Person", null, RoleNames.AffectedPerson);

        var crisis = new CrisisEvent
        {
            Name = "Demo flood response",
            Type = CrisisType.Flood,
            Status = CrisisStatus.Active,
            CreatedByUserId = admin.Id
        };
        _db.CrisisEvents.Add(crisis);

        var food = new ResourceType { Name = "Food pack", Category = ResourceCategory.Food, Unit = "pack" };
        var water = new ResourceType { Name = "Bottled water", Category = ResourceCategory.Water, Unit = "litre" };
        var medicalKit = new ResourceType { Name = "Medical kit", Category = ResourceCategory.Medicine, Unit = "kit" };
        var blanket = new ResourceType { Name = "Blanket", Category = ResourceCategory.Other, Unit = "piece" };
        var truck = new ResourceType { Name = "Truck", Category = ResourceCategory.Vehicle, Unit = "vehicle" };
        _db.ResourceTypes.AddRange(food, water, medicalKit, blanket, truck);

        _db.ResourceInventories.AddRange(
            new ResourceInventory(relief.Id, food.Id, "Central depot", CentreLatitude + 0.010, CentreLongitude + 0.012, 500, 100),
            new ResourceInventory(relief.Id, water.Id, "Central depot", CentreLatitude + 0.010, CentreLongitude + 0.012, 2000, 400),
            new ResourceInventory(relief.Id, blanket.Id, "North warehouse", CentreLatitude + 0.045, CentreLongitude - 0.020, 300, 50),
            new ResourceInventory(eoc.Id, medicalKit.Id, "Regional warehouse", CentreLatitude - 0.030, CentreLongitude + 0.025, 80, 20),
            new ResourceInventory(eoc.Id, truck.Id, "Fleet yard", CentreLatitude - 0.020, CentreLongitude - 0.015, 6, 1),
            new ResourceInventory(health.Id, medicalKit.Id, "Clinic store", CentreLatitude + 0.020, CentreLongitude - 0.030, 40, 10));

        _db.Shelters.AddRange(
            new Shelter(relief.Id, "Community Hall A", 120, CentreLatitude + 0.020, CentreLongitude - 0.010,
                ShelterFacilities.Water | ShelterFacilities.Sanitation | ShelterFacilities.WheelchairAccess)
            { CrisisEventId = crisis.Id },
            new Shelter(relief.Id, "School Gym B", 250, CentreLatitude - 0.010, CentreLongitude + 0.030,
                ShelterFacilities.Water | ShelterFacilities.Power | ShelterFacilities.Kitchen | ShelterFacilities.Sanitation)
            { CrisisEventId = crisis.Id },
            new Shelter(health.Id, "Clinic Annex C", 40, CentreLatitude + 0.030, CentreLongitude + 0.005,
                ShelterFacilities.Medical | ShelterFacilities.Water | ShelterFacilities.Power | ShelterFacilities.WheelchairAccess)
            { CrisisEventId = crisis.Id });

        await _db.SaveChangesAsync(ct);
        _logger.LogInformation("Seeded demo data. Sign in with any *@demo.local account, password {Password}", DemoPassword);
    }

    // A few volunteers, tasks, a campaign and donations so those screens are not empty in a demo.
    private async Task SeedVolunteersAndDonationsAsync(CancellationToken ct)
    {
        if (await _db.Volunteers.AnyAsync(ct)) return;

        var organisation = await _db.Organisations.FirstOrDefaultAsync(o => o.Name == "Relief Aid Network", ct);
        var coordinator = await _db.Users.FirstOrDefaultAsync(u => u.Email == "volunteer@demo.local", ct)
                          ?? await _db.Users.FirstOrDefaultAsync(u => u.Email == "admin@demo.local", ct);
        if (organisation is null || coordinator is null) return;

        const WeekDays Weekdays = WeekDays.Monday | WeekDays.Tuesday | WeekDays.Wednesday | WeekDays.Thursday | WeekDays.Friday;
        const WeekDays Weekend = WeekDays.Saturday | WeekDays.Sunday;

        var amara = new Volunteer(organisation.Id, "Amara Perera", "amara@example.org", "+94 77 000 0001",
            VolunteerSkills.FirstAid | VolunteerSkills.Counselling, Weekdays, CentreLatitude + 0.005, CentreLongitude + 0.004);
        var nimal = new Volunteer(organisation.Id, "Nimal Silva", "nimal@example.org", "+94 77 000 0002",
            VolunteerSkills.Driving | VolunteerSkills.Logistics, Weekdays | Weekend, CentreLatitude - 0.015, CentreLongitude + 0.020);
        var farah = new Volunteer(organisation.Id, "Farah Khan", "farah@example.org", null,
            VolunteerSkills.Translation | VolunteerSkills.Cooking, Weekend, CentreLatitude + 0.030, CentreLongitude - 0.025);
        var joel = new Volunteer(organisation.Id, "Joel Fernando", null, "+94 77 000 0004",
            VolunteerSkills.Construction, Weekdays, CentreLatitude + 0.010, CentreLongitude - 0.010);
        amara.Verify(coordinator.Id);
        nimal.Verify(coordinator.Id);
        farah.Verify(coordinator.Id); // Joel is left unverified on purpose, so the verify step can be shown.
        _db.Volunteers.AddRange(amara, nimal, farah, joel);

        _db.VolunteerTasks.AddRange(
            new VolunteerTask("Deliver food packs to Community Hall A", "Collect 40 packs from the central depot and drive them to the hall.",
                VolunteerSkills.Driving, coordinator.Id, CentreLatitude + 0.020, CentreLongitude - 0.010, null),
            new VolunteerTask("Check on elderly residents", "Visit six households on the north road and report any medical needs.",
                VolunteerSkills.FirstAid, coordinator.Id, CentreLatitude + 0.004, CentreLongitude + 0.006, null),
            new VolunteerTask("Translate safety notices", "Translate the flood safety notice into Tamil and Sinhala.",
                VolunteerSkills.Translation, coordinator.Id, null, null, null));

        var campaign = new Campaign("Flood relief fund", "Food, water and shelter supplies for flood-affected families.", 50000m, null);
        _db.Campaigns.Add(campaign);

        var donorA = new Donor("Global Donor Fund", "grants@example.org");
        var donorB = new Donor("Local Business Association", "info@example.org");
        var donorC = new Donor("A. Wijesinghe", null);
        _db.Donors.AddRange(donorA, donorB, donorC);

        var big = new Donation(donorA.Id, campaign.Id, DonationType.Monetary, DonationCategory.General, 12000m, null, null, coordinator.Id);
        big.Flag("Large single donation (at or above 10,000).");
        _db.Donations.AddRange(
            new Donation(donorA.Id, campaign.Id, DonationType.Monetary, DonationCategory.Food, 8000m, null, null, coordinator.Id),
            new Donation(donorB.Id, campaign.Id, DonationType.Monetary, DonationCategory.Water, 2500m, null, null, coordinator.Id),
            new Donation(donorC.Id, campaign.Id, DonationType.Material, DonationCategory.Shelter, 0m, "Tents (family size)", 12, coordinator.Id),
            big);
        _db.Expenditures.Add(new Expenditure(campaign.Id, DonationCategory.Food, 3000m, "Rice and dhal from the central market", coordinator.Id));

        await _db.SaveChangesAsync(ct);
        _logger.LogInformation("Seeded demo volunteers, tasks, a campaign and donations.");
    }

    // A few requests so the review queue is not empty. The background worker assesses them after start-up.
    private async Task SeedSampleRequestsAsync(CancellationToken ct)
    {
        if (await _db.AssistanceRequests.AnyAsync(ct)) return;

        var requester = await _db.Users.FirstOrDefaultAsync(u => u.Email == "affected@demo.local", ct);
        var crisis = await _db.CrisisEvents.FirstOrDefaultAsync(c => c.Name == "Demo flood response", ct);
        if (requester is null || crisis is null) return;

        var samples = new (RequestCategory Category, UrgencyLevel Urgency, string Text, int People, double DLat, double DLng)[]
        {
            (RequestCategory.Medicine, UrgencyLevel.Medium, "My grandfather needs insulin. We ran out yesterday and cannot reach the pharmacy.", 3, 0.004, 0.006),
            (RequestCategory.Food, UrgencyLevel.High, "Eleven people are sheltering in our house and have had no food since yesterday morning. Two are small children.", 11, -0.012, 0.018),
            (RequestCategory.Transport, UrgencyLevel.Critical, "An elderly neighbour is trapped on his roof and the water is still rising. We need a boat now.", 1, 0.027, -0.014),
            (RequestCategory.Shelter, UrgencyLevel.Medium, "Our house is flooded. We need a dry place to stay for six people until the water goes down.", 6, 0.009, -0.022),
            (RequestCategory.Medicine, UrgencyLevel.Medium, "Grandfather has no insulin, we ran out yesterday and the pharmacy is unreachable.", 3, 0.0045, 0.0062)
        };

        foreach (var sample in samples)
        {
            var request = new AssistanceRequest(crisis.Id, requester.Id, sample.Category, sample.Urgency, sample.Text,
                CentreLatitude + sample.DLat, CentreLongitude + sample.DLng, null, sample.People);
            _db.AssistanceRequests.Add(request);
            _db.OutboxMessages.Add(new OutboxMessage(OutboxTypes.RequestSubmitted,
                JsonSerializer.Serialize(new { requestId = request.Id })));
        }

        await _db.SaveChangesAsync(ct);
        _logger.LogInformation("Seeded {Count} sample requests; they are assessed in the background.", samples.Length);
    }
}
