using HumanitarianPlatform.Application.Auth;
using HumanitarianPlatform.Application.Common;
using HumanitarianPlatform.Domain;
using HumanitarianPlatform.Domain.Common;
using HumanitarianPlatform.Domain.Security;
using HumanitarianPlatform.Tests.Support;

namespace HumanitarianPlatform.Tests.Auth;

public class AuthServiceTests
{
    private const string GoodPassword = "Demo@2026!";

    [Fact]
    public async Task Login_with_correct_password_returns_a_token_with_roles_and_permissions()
    {
        var f = new AuthFixture();
        f.AddUser("coordinator@demo.local", GoodPassword, RoleNames.EmergencyCoordinator,
            new[] { Permissions.AiDecide, Permissions.AuditRead });

        // Email is normalised: surrounding spaces and capitals do not matter.
        var result = await f.Service.LoginAsync(new LoginRequest(" Coordinator@Demo.local ", GoodPassword));

        Assert.StartsWith("token-for-coordinator@demo.local", result.AccessToken);
        Assert.Equal(RoleNames.EmergencyCoordinator, Assert.Single(result.User.Roles));
        Assert.Contains(Permissions.AiDecide, result.User.Permissions);
        Assert.Contains(Permissions.AuditRead, result.User.Permissions);
        Assert.Equal("auth.login.succeeded", Assert.Single(f.Audit.Events).Action);
        Assert.Equal(1, f.Uow.SaveCount);
    }

    [Fact]
    public async Task Wrong_password_is_rejected_and_the_failed_attempt_is_audited_and_saved()
    {
        var f = new AuthFixture();
        var user = f.AddUser("a@demo.local", GoodPassword, RoleNames.CaseManager, Array.Empty<string>());

        await Assert.ThrowsAsync<AuthenticationFailedException>(() =>
            f.Service.LoginAsync(new LoginRequest("a@demo.local", "wrong-password")));

        var audit = Assert.Single(f.Audit.Events);
        Assert.Equal("auth.login.failed", audit.Action);
        Assert.Equal(user.Id.ToString(), audit.EntityId);
        Assert.Equal(1, f.Uow.SaveCount);
    }

    [Fact]
    public async Task Unknown_email_gives_the_same_error_as_a_wrong_password()
    {
        var f = new AuthFixture();

        var ex = await Assert.ThrowsAsync<AuthenticationFailedException>(() =>
            f.Service.LoginAsync(new LoginRequest("nobody@demo.local", GoodPassword)));

        Assert.Equal("Invalid email or password.", ex.Message);
        Assert.Equal("unknown", Assert.Single(f.Audit.Events).EntityId);
    }

    [Fact]
    public async Task Deactivated_account_cannot_sign_in_even_with_the_right_password()
    {
        var f = new AuthFixture();
        f.AddUser("old@demo.local", GoodPassword, RoleNames.CaseManager, Array.Empty<string>(), active: false);

        await Assert.ThrowsAsync<AuthenticationFailedException>(() =>
            f.Service.LoginAsync(new LoginRequest("old@demo.local", GoodPassword)));
    }

    [Fact]
    public async Task Register_creates_an_affected_person_with_a_hashed_password()
    {
        var f = new AuthFixture();
        f.Roles.Items.Add(new Role { Name = RoleNames.AffectedPerson });

        var profile = await f.Service.RegisterAsync(new RegisterRequest("New.Person@Demo.local", "Str0ngPass", "New Person"));

        var saved = Assert.Single(f.Users.Items);
        Assert.Equal("new.person@demo.local", saved.Email);
        Assert.NotEqual("Str0ngPass", saved.PasswordHash);
        Assert.True(f.Hasher.Verify("Str0ngPass", saved.PasswordHash));
        Assert.Equal(RoleNames.AffectedPerson, Assert.Single(profile.Roles));
        Assert.Contains("auth.registered", f.Audit.Events.Select(e => e.Action));
    }

    [Theory]
    [InlineData("short1A")]       // too short
    [InlineData("alllowercase1")] // no uppercase letter
    [InlineData("NoDigitsHere")]  // no digit
    public async Task Register_rejects_weak_passwords(string password)
    {
        var f = new AuthFixture();
        f.Roles.Items.Add(new Role { Name = RoleNames.AffectedPerson });

        var ex = await Assert.ThrowsAsync<ValidationFailedException>(() =>
            f.Service.RegisterAsync(new RegisterRequest("p@demo.local", password, "P")));

        Assert.True(ex.Errors.ContainsKey("password"));
        Assert.Empty(f.Users.Items);
    }

    [Fact]
    public async Task Register_rejects_an_email_that_is_already_used()
    {
        var f = new AuthFixture();
        f.Roles.Items.Add(new Role { Name = RoleNames.AffectedPerson });
        f.AddUser("dup@demo.local", GoodPassword, RoleNames.AffectedPerson, Array.Empty<string>());

        await Assert.ThrowsAsync<DomainException>(() =>
            f.Service.RegisterAsync(new RegisterRequest("dup@demo.local", "Str0ngPass", "Dup")));
    }
}
