using HumanitarianPlatform.Application.Abstractions;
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
        if (includeDemoData) await SeedDemoDataAsync(ct);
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
}
