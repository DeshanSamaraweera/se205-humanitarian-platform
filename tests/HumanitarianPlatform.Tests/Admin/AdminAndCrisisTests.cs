using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Application.Admin;
using HumanitarianPlatform.Application.Common;
using HumanitarianPlatform.Application.Crises;
using HumanitarianPlatform.Domain;
using HumanitarianPlatform.Domain.Common;
using HumanitarianPlatform.Domain.Security;
using HumanitarianPlatform.Tests.Support;

namespace HumanitarianPlatform.Tests.Admin;

internal class PlainTextHasher : IPasswordHasher
{
    public string Hash(string password) => "hashed:" + password.Length + ":" + new string(password.Reverse().ToArray());
    public bool Verify(string password, string hash) => Hash(password) == hash;
    public string DummyHash => "dummy";
}

internal class FakeAdminStore : IAdminStore
{
    private readonly FakeUserRepository _users;
    private readonly InMemoryRepository<Role> _roles;

    public FakeAdminStore(FakeUserRepository users, InMemoryRepository<Role> roles)
    {
        _users = users;
        _roles = roles;
    }

    private IReadOnlyList<string> NamesOf(User user)
        => user.Roles.Select(ur => _roles.Items.First(r => r.Id == ur.RoleId).Name).ToList();

    public Task<IReadOnlyList<AdminUserRow>> ListUsersAsync(CancellationToken ct = default)
    {
        IReadOnlyList<AdminUserRow> rows = _users.Items
            .Select(u => new AdminUserRow(u.Id, u.Email, u.FullName, null, NamesOf(u), u.IsActive, u.CreatedAtUtc))
            .ToList();
        return Task.FromResult(rows);
    }

    public Task<IReadOnlyList<string>> GetRoleNamesAsync(Guid userId, CancellationToken ct = default)
        => Task.FromResult(NamesOf(_users.Items.First(u => u.Id == userId)));

    public Task<int> CountActiveInRoleAsync(string roleName, CancellationToken ct = default)
        => Task.FromResult(_users.Items.Count(u => u.IsActive && NamesOf(u).Contains(roleName)));

    public Task ReplaceRoleAsync(Guid userId, Guid roleId, CancellationToken ct = default)
    {
        var user = _users.Items.First(u => u.Id == userId);
        user.Roles.Clear();
        user.Roles.Add(new UserRole { UserId = userId, RoleId = roleId });
        return Task.CompletedTask;
    }
}

internal class AdminFixture
{
    public FakeUserRepository Users { get; } = new();
    public InMemoryRepository<Role> Roles { get; } = new();
    public InMemoryRepository<Organisation> Organisations { get; } = new();
    public FakeAuditLogger Audit { get; } = new();
    public FakeUnitOfWork Uow { get; } = new();
    public Guid ActingUserId { get; set; } = Guid.NewGuid();

    public AdminFixture()
    {
        foreach (var name in RoleNames.All) Roles.Items.Add(new Role { Name = name });
    }

    public AdminService NewService(params string[] permissions)
        => new(Users, Roles, Organisations, new FakeAdminStore(Users, Roles), new PlainTextHasher(),
            new FakeCurrentUser(permissions) { UserId = ActingUserId }, Audit, Uow);

    public AdminService Admin() => NewService(Permissions.UsersManage);

    /// <summary>Adds a user. With actingAdmin, the services under test act as this user.</summary>
    public User AddUser(string email, string roleName, bool active = true, bool actingAdmin = false)
    {
        var user = new User { Email = email, FullName = email, IsActive = active };
        if (actingAdmin) ActingUserId = user.Id;
        user.Roles.Add(new UserRole { UserId = user.Id, RoleId = Roles.Items.First(r => r.Name == roleName).Id });
        Users.Items.Add(user);
        return user;
    }

    public static CreateUserDto NewStaff(string email = "new.person@example.org", string role = RoleNames.CaseManager)
        => new(email, "New Person", "Str0ngPass", role, null);
}

public class AdminServiceTests
{
    [Fact]
    public async Task User_administration_needs_the_users_manage_permission()
    {
        var f = new AdminFixture();

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            f.NewService(Permissions.ReportsView).ListUsersAsync());
    }

    [Fact]
    public async Task A_staff_account_is_created_with_the_chosen_role_and_a_hashed_password()
    {
        var f = new AdminFixture();

        var created = await f.Admin().CreateUserAsync(AdminFixture.NewStaff("Case.Manager@Example.org"));

        Assert.Equal("case.manager@example.org", created.Email);
        Assert.Equal(new[] { RoleNames.CaseManager }, created.Roles.ToArray());
        Assert.StartsWith("hashed:", f.Users.Items.Single().PasswordHash);
        Assert.DoesNotContain("Str0ngPass", f.Users.Items.Single().PasswordHash);
        Assert.Contains(f.Audit.Events, e => e.Action == "admin.user.created");
    }

    [Fact]
    public async Task Bad_staff_details_are_reported_per_field()
    {
        var f = new AdminFixture();

        var error = await Assert.ThrowsAsync<ValidationFailedException>(() =>
            f.Admin().CreateUserAsync(new CreateUserDto("nope", "", "weak", "Wizard", null)));

        Assert.True(error.Errors.ContainsKey("email"));
        Assert.True(error.Errors.ContainsKey("fullname"));
        Assert.True(error.Errors.ContainsKey("password"));
        Assert.True(error.Errors.ContainsKey("role"));
    }

    [Fact]
    public async Task An_email_that_is_already_used_is_refused()
    {
        var f = new AdminFixture();
        f.AddUser("taken@example.org", RoleNames.CaseManager);

        await Assert.ThrowsAsync<DomainException>(() => f.Admin().CreateUserAsync(AdminFixture.NewStaff("taken@example.org")));
    }

    [Fact]
    public async Task A_role_can_be_changed_but_not_your_own()
    {
        var f = new AdminFixture();
        var person = f.AddUser("person@example.org", RoleNames.AffectedPerson);
        f.AddUser("me@example.org", RoleNames.SystemAdministrator, actingAdmin: true);

        var changed = await f.Admin().ChangeRoleAsync(person.Id, new ChangeRoleDto(RoleNames.LogisticsManager));

        Assert.Equal(new[] { RoleNames.LogisticsManager }, changed.Roles.ToArray());
        Assert.Contains(f.Audit.Events, e => e.Action == "admin.user.role_changed");
        await Assert.ThrowsAsync<DomainException>(() =>
            f.Admin().ChangeRoleAsync(f.ActingUserId, new ChangeRoleDto(RoleNames.AffectedPerson)));
    }

    [Fact]
    public async Task The_last_active_system_administrator_cannot_be_demoted_or_deactivated()
    {
        var f = new AdminFixture();
        var only = f.AddUser("root@example.org", RoleNames.SystemAdministrator);

        await Assert.ThrowsAsync<DomainException>(() =>
            f.Admin().ChangeRoleAsync(only.Id, new ChangeRoleDto(RoleNames.CaseManager)));
        await Assert.ThrowsAsync<DomainException>(() =>
            f.Admin().SetActiveAsync(only.Id, new SetActiveDto(false)));

        f.AddUser("second@example.org", RoleNames.SystemAdministrator);
        var demoted = await f.Admin().ChangeRoleAsync(only.Id, new ChangeRoleDto(RoleNames.CaseManager));
        Assert.Equal(new[] { RoleNames.CaseManager }, demoted.Roles.ToArray());
    }

    [Fact]
    public async Task You_cannot_deactivate_yourself_but_can_deactivate_and_restore_someone_else()
    {
        var f = new AdminFixture();
        var person = f.AddUser("person@example.org", RoleNames.CaseManager);

        await Assert.ThrowsAsync<DomainException>(() => f.Admin().SetActiveAsync(f.ActingUserId, new SetActiveDto(false)));
        var off = await f.Admin().SetActiveAsync(person.Id, new SetActiveDto(false));
        var on = await f.Admin().SetActiveAsync(person.Id, new SetActiveDto(true));

        Assert.False(off.IsActive);
        Assert.True(on.IsActive);
    }

    [Fact]
    public async Task Organisations_need_a_name_and_a_two_letter_country_code()
    {
        var f = new AdminFixture();
        var service = f.Admin();

        var error = await Assert.ThrowsAsync<ValidationFailedException>(() =>
            service.CreateOrganisationAsync(new CreateOrganisationDto("", OrganisationType.Ngo, "Sri Lanka")));
        var created = await service.CreateOrganisationAsync(new CreateOrganisationDto("Red Cross", OrganisationType.Ngo, "lk"));

        Assert.True(error.Errors.ContainsKey("name"));
        Assert.True(error.Errors.ContainsKey("countrycode"));
        Assert.Equal("LK", created.CountryCode);
    }

    [Fact]
    public void The_role_list_shows_every_role_and_its_permissions()
    {
        var roles = new AdminFixture().Admin().ListRoles();

        Assert.Equal(RoleNames.All.Length, roles.Count);
        Assert.Contains(Permissions.CrisesManage, roles.Single(r => r.Name == RoleNames.EmergencyCoordinator).Permissions);
        Assert.DoesNotContain(Permissions.UsersManage, roles.Single(r => r.Name == RoleNames.EmergencyCoordinator).Permissions);
    }
}

public class CrisisServiceTests
{
    private static (CrisisService Service, InMemoryRepository<CrisisEvent> Crises, FakeAuditLogger Audit) New(
        params string[] permissions)
    {
        var crises = new InMemoryRepository<CrisisEvent>();
        var audit = new FakeAuditLogger();
        var service = new CrisisService(crises, new InMemoryRepository<OperationalArea>(),
            new FakeCurrentUser(permissions) { UserId = Guid.NewGuid() }, audit, new FakeUnitOfWork());
        return (service, crises, audit);
    }

    [Fact]
    public async Task Crisis_screens_need_the_crises_manage_permission()
    {
        var (service, _, _) = New(Permissions.ReportsView);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ListAsync());
    }

    [Fact]
    public async Task A_crisis_starts_planned_unless_it_is_activated_straight_away()
    {
        var (service, _, audit) = New(Permissions.CrisesManage);

        var planned = await service.CreateAsync(new CreateCrisisDto("Landslide response", CrisisType.Landslide));
        var active = await service.CreateAsync(new CreateCrisisDto("Flood response", CrisisType.Flood, true));

        Assert.Equal(CrisisStatus.Planned, planned.Status);
        Assert.Equal(CrisisStatus.Active, active.Status);
        Assert.Equal(2, audit.Events.Count(e => e.Action == "crisis.created"));
    }

    [Fact]
    public async Task A_crisis_moves_forward_and_a_closed_one_cannot_be_reopened()
    {
        var (service, _, _) = New(Permissions.CrisesManage);
        var crisis = await service.CreateAsync(new CreateCrisisDto("Flood response", CrisisType.Flood));

        var active = await service.ChangeStatusAsync(crisis.Id, new ChangeCrisisStatusDto(CrisisStatus.Active));
        var stabilising = await service.ChangeStatusAsync(crisis.Id, new ChangeCrisisStatusDto(CrisisStatus.Stabilising));
        var closed = await service.ChangeStatusAsync(crisis.Id, new ChangeCrisisStatusDto(CrisisStatus.Closed));

        Assert.Equal(CrisisStatus.Active, active.Status);
        Assert.Equal(CrisisStatus.Stabilising, stabilising.Status);
        Assert.Equal(CrisisStatus.Closed, closed.Status);
        Assert.NotNull(closed.ClosedAtUtc);
        await Assert.ThrowsAsync<DomainException>(() =>
            service.ChangeStatusAsync(crisis.Id, new ChangeCrisisStatusDto(CrisisStatus.Active)));
    }

    [Fact]
    public async Task A_planned_crisis_cannot_jump_straight_to_stabilising()
    {
        var (service, _, _) = New(Permissions.CrisesManage);
        var crisis = await service.CreateAsync(new CreateCrisisDto("Storm response", CrisisType.Storm));

        await Assert.ThrowsAsync<DomainException>(() =>
            service.ChangeStatusAsync(crisis.Id, new ChangeCrisisStatusDto(CrisisStatus.Stabilising)));
    }

    [Fact]
    public async Task Operational_areas_are_validated_and_listed_with_their_crisis()
    {
        var (service, _, _) = New(Permissions.CrisesManage);
        var crisis = await service.CreateAsync(new CreateCrisisDto("Flood response", CrisisType.Flood, true));

        var error = await Assert.ThrowsAsync<ValidationFailedException>(() =>
            service.AddAreaAsync(crisis.Id, new AddAreaDto("", 120, 200, 900)));
        var updated = await service.AddAreaAsync(crisis.Id, new AddAreaDto("Kelani riverbank", 6.95, 79.88, 12));

        Assert.True(error.Errors.ContainsKey("name"));
        Assert.True(error.Errors.ContainsKey("centrelatitude"));
        Assert.True(error.Errors.ContainsKey("radiuskm"));
        Assert.Equal("Kelani riverbank", updated.Areas.Single().Name);
        Assert.Single((await service.ListAsync()).Single().Areas);
    }

    [Fact]
    public async Task Areas_cannot_be_added_to_a_closed_crisis()
    {
        var (service, _, _) = New(Permissions.CrisesManage);
        var crisis = await service.CreateAsync(new CreateCrisisDto("Old flood", CrisisType.Flood, true));
        await service.ChangeStatusAsync(crisis.Id, new ChangeCrisisStatusDto(CrisisStatus.Closed));

        await Assert.ThrowsAsync<DomainException>(() =>
            service.AddAreaAsync(crisis.Id, new AddAreaDto("Too late", 6.9, 79.8, 5)));
    }
}
