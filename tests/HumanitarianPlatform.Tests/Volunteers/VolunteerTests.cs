using HumanitarianPlatform.Application.Common;
using HumanitarianPlatform.Application.Volunteers;
using HumanitarianPlatform.Domain;
using HumanitarianPlatform.Domain.Common;
using HumanitarianPlatform.Domain.Security;
using HumanitarianPlatform.Tests.Support;

namespace HumanitarianPlatform.Tests.Volunteers;

internal class VolunteerFixture
{
    public InMemoryRepository<Volunteer> Volunteers { get; } = new();
    public InMemoryRepository<VolunteerTask> Tasks { get; } = new();
    public InMemoryRepository<User> Users { get; } = new();
    public InMemoryRepository<Organisation> Organisations { get; } = new();
    public FakeAuditLogger Audit { get; } = new();
    public FakeUnitOfWork Uow { get; } = new();
    public Guid UserId { get; } = Guid.NewGuid();

    public VolunteerFixture() => Organisations.Items.Add(new Organisation { Name = "Relief Aid Network" });

    public VolunteerService NewService(params string[] permissions)
        => new(Volunteers, Tasks, Users, Organisations, new FakeCurrentUser(permissions) { UserId = UserId }, Audit, Uow);

    public VolunteerService Coordinator() => NewService(Permissions.VolunteersManage);

    public async Task<VolunteerDto> AddVerified(string name = "Amara", params string[] skills)
    {
        var service = Coordinator();
        var created = await service.RegisterAsync(new SaveVolunteerDto(name, null, null, skills,
            new[] { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday" }, null, null));
        return await service.VerifyAsync(created.Id);
    }
}

public class VolunteerServiceTests
{
    [Fact]
    public async Task Volunteer_screens_need_the_volunteers_manage_permission()
    {
        var f = new VolunteerFixture();

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            f.NewService(Permissions.ReportsView).ListVolunteersAsync());
    }

    [Fact]
    public async Task A_new_volunteer_keeps_their_skills_and_days_and_starts_unverified()
    {
        var f = new VolunteerFixture();

        var created = await f.Coordinator().RegisterAsync(new SaveVolunteerDto("Nimal", "n@example.org", null,
            new[] { "Driving", "FirstAid" }, new[] { "Saturday" }, 6.9, 79.8));

        Assert.False(created.IsVerified);
        Assert.Equal(new[] { "Driving", "FirstAid" }, created.Skills.OrderBy(s => s).ToArray());
        Assert.Equal(new[] { "Saturday" }, created.AvailableDays.ToArray());
        Assert.Contains(f.Audit.Events, e => e.Action == "volunteer.registered");
    }

    [Fact]
    public async Task Unknown_skills_and_bad_emails_are_reported_per_field()
    {
        var f = new VolunteerFixture();

        var error = await Assert.ThrowsAsync<ValidationFailedException>(() => f.Coordinator().RegisterAsync(
            new SaveVolunteerDto("", "not-an-email", null, new[] { "Juggling" }, null, null, null)));

        Assert.True(error.Errors.ContainsKey("fullname"));
        Assert.True(error.Errors.ContainsKey("email"));
        Assert.True(error.Errors.ContainsKey("skills"));
    }

    [Fact]
    public async Task A_volunteer_cannot_be_verified_twice()
    {
        var f = new VolunteerFixture();
        var volunteer = await f.AddVerified();

        await Assert.ThrowsAsync<DomainException>(() => f.Coordinator().VerifyAsync(volunteer.Id));
    }

    [Fact]
    public async Task An_unverified_volunteer_cannot_be_given_a_task()
    {
        var f = new VolunteerFixture();
        var service = f.Coordinator();
        var volunteer = await service.RegisterAsync(new SaveVolunteerDto("Joel", null, null, null, null, null, null));
        var task = await service.CreateTaskAsync(new CreateTaskDto("Carry sandbags", null, null, null, null, null));

        await Assert.ThrowsAsync<DomainException>(() => service.AssignAsync(task.Id, new AssignTaskDto(volunteer.Id)));
    }

    [Fact]
    public async Task A_task_goes_from_open_to_assigned_to_accepted_to_completed_and_hours_are_counted()
    {
        var f = new VolunteerFixture();
        var service = f.Coordinator();
        var volunteer = await f.AddVerified("Amara", "FirstAid");
        var task = await service.CreateTaskAsync(new CreateTaskDto("Check on residents", null, new[] { "FirstAid" }, null, null, null));

        var assigned = await service.AssignAsync(task.Id, new AssignTaskDto(volunteer.Id));
        var accepted = await service.RespondAsync(task.Id, new RespondDto(true, "On my way"));
        var done = await service.CompleteAsync(task.Id, new CompleteTaskDto(3.5m, "Six households visited"));

        Assert.Equal(VolunteerTaskStatus.Assigned, assigned.Status);
        Assert.Equal(VolunteerTaskStatus.Accepted, accepted.Status);
        Assert.Equal(VolunteerTaskStatus.Completed, done.Status);
        Assert.Equal("Amara", done.AssignedVolunteerName);

        var listed = (await service.ListVolunteersAsync()).Single();
        Assert.Equal(1, listed.TasksCompleted);
        Assert.Equal(3.5m, listed.HoursCompleted);
        Assert.Contains(f.Audit.Events, e => e.Action == "volunteertask.completed");
    }

    [Fact]
    public async Task Declining_a_task_reopens_it_for_someone_else()
    {
        var f = new VolunteerFixture();
        var service = f.Coordinator();
        var volunteer = await f.AddVerified();
        var task = await service.CreateTaskAsync(new CreateTaskDto("Deliver packs", null, null, null, null, null));
        await service.AssignAsync(task.Id, new AssignTaskDto(volunteer.Id));

        var declined = await service.RespondAsync(task.Id, new RespondDto(false, "Away this week"));

        Assert.Equal(VolunteerTaskStatus.Open, declined.Status);
        Assert.Null(declined.AssignedVolunteerId);
    }

    [Fact]
    public async Task A_task_cannot_be_completed_before_it_is_accepted_or_with_silly_hours()
    {
        var f = new VolunteerFixture();
        var service = f.Coordinator();
        var volunteer = await f.AddVerified();
        var task = await service.CreateTaskAsync(new CreateTaskDto("Cook meals", null, null, null, null, null));

        await Assert.ThrowsAsync<DomainException>(() => service.CompleteAsync(task.Id, new CompleteTaskDto(2, null)));

        await service.AssignAsync(task.Id, new AssignTaskDto(volunteer.Id));
        await service.RespondAsync(task.Id, new RespondDto(true, null));
        await Assert.ThrowsAsync<DomainException>(() => service.CompleteAsync(task.Id, new CompleteTaskDto(0, null)));
        await Assert.ThrowsAsync<DomainException>(() => service.CompleteAsync(task.Id, new CompleteTaskDto(500, null)));
    }

    [Fact]
    public async Task A_cancelled_task_cannot_be_assigned()
    {
        var f = new VolunteerFixture();
        var service = f.Coordinator();
        var volunteer = await f.AddVerified();
        var task = await service.CreateTaskAsync(new CreateTaskDto("Sort donations", null, null, null, null, null));

        await service.CancelAsync(task.Id);

        await Assert.ThrowsAsync<DomainException>(() => service.AssignAsync(task.Id, new AssignTaskDto(volunteer.Id)));
    }
}

public class VolunteerMatcherTests
{
    private static Volunteer NewVolunteer(string name, VolunteerSkills skills, double? lat = null, double? lng = null, bool verify = true)
    {
        var volunteer = new Volunteer(Guid.NewGuid(), name, null, null, skills,
            WeekDays.Monday | WeekDays.Tuesday | WeekDays.Wednesday | WeekDays.Thursday | WeekDays.Friday, lat, lng);
        if (verify) volunteer.Verify(Guid.NewGuid());
        return volunteer;
    }

    private static VolunteerTask NewTask(VolunteerSkills skills, double? lat = null, double? lng = null)
        => new("Deliver packs", "", skills, Guid.NewGuid(), lat, lng, null);

    [Fact]
    public void The_volunteer_with_the_skills_who_lives_closest_comes_first()
    {
        var task = NewTask(VolunteerSkills.Driving, 6.90, 79.85);
        var near = NewVolunteer("Near driver", VolunteerSkills.Driving, 6.91, 79.86);
        var far = NewVolunteer("Far driver", VolunteerSkills.Driving, 7.40, 80.30);
        var wrong = NewVolunteer("Cook", VolunteerSkills.Cooking, 6.90, 79.85);

        var ranked = VolunteerMatcher.Rank(task, new[] { wrong, far, near }, new HashSet<Guid>());

        Assert.Equal(new[] { "Near driver", "Far driver", "Cook" }, ranked.Select(m => m.FullName).ToArray());
        Assert.Contains("Driving", ranked.Last().MissingSkills);
        Assert.Contains("km away", ranked.First().Rationale);
    }

    [Fact]
    public void Unverified_and_inactive_volunteers_are_never_suggested()
    {
        var task = NewTask(VolunteerSkills.None);
        var unverified = NewVolunteer("Unverified", VolunteerSkills.None, verify: false);
        var resting = NewVolunteer("Resting", VolunteerSkills.None);
        resting.IsActive = false;
        var ready = NewVolunteer("Ready", VolunteerSkills.None);

        var ranked = VolunteerMatcher.Rank(task, new[] { unverified, resting, ready }, new HashSet<Guid>());

        Assert.Equal("Ready", ranked.Single().FullName);
    }

    [Fact]
    public void A_volunteer_who_already_has_an_active_task_scores_lower()
    {
        var task = NewTask(VolunteerSkills.None);
        var busy = NewVolunteer("Busy", VolunteerSkills.None);
        var free = NewVolunteer("Free", VolunteerSkills.None);

        var ranked = VolunteerMatcher.Rank(task, new[] { busy, free }, new HashSet<Guid> { busy.Id });

        Assert.Equal("Free", ranked.First().FullName);
        Assert.Equal(15, ranked.First().Score - ranked.Last().Score);
        Assert.Contains("active task", ranked.Last().Rationale);
    }
}
