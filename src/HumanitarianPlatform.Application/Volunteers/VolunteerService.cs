using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Application.Common;
using HumanitarianPlatform.Domain;
using HumanitarianPlatform.Domain.Security;

namespace HumanitarianPlatform.Application.Volunteers;

public record VolunteerDto(Guid Id, string FullName, string? Email, string? Phone, IReadOnlyList<string> Skills,
    IReadOnlyList<string> AvailableDays, double? Latitude, double? Longitude, bool IsActive, bool IsVerified,
    DateTime? VerifiedAtUtc, int TasksCompleted, decimal HoursCompleted);

public record SaveVolunteerDto(string FullName, string? Email, string? Phone, IReadOnlyList<string>? Skills,
    IReadOnlyList<string>? AvailableDays, double? Latitude, double? Longitude, bool IsActive = true);

public record VolunteerTaskDto(Guid Id, string Title, string Description, IReadOnlyList<string> RequiredSkills,
    VolunteerTaskStatus Status, Guid? AssignedVolunteerId, string? AssignedVolunteerName, double? Latitude,
    double? Longitude, DateTime? DueAtUtc, string? ResponseNote, decimal? HoursWorked, string? CompletionNotes,
    DateTime CreatedAtUtc);

public record CreateTaskDto(string Title, string? Description, IReadOnlyList<string>? RequiredSkills, double? Latitude,
    double? Longitude, DateTime? DueAtUtc);

public record AssignTaskDto(Guid VolunteerId);
public record RespondDto(bool Accepted, string? Note);
public record CompleteTaskDto(decimal Hours, string? Notes);

/// <summary>Volunteer profiles, tasks and the steps between them. Each change is audited.</summary>
public class VolunteerService
{
    private readonly IRepository<Volunteer> _volunteers;
    private readonly IRepository<VolunteerTask> _tasks;
    private readonly IRepository<User> _users;
    private readonly IRepository<Organisation> _organisations;
    private readonly ICurrentUser _currentUser;
    private readonly IAuditLogger _audit;
    private readonly IUnitOfWork _uow;

    public VolunteerService(IRepository<Volunteer> volunteers, IRepository<VolunteerTask> tasks,
        IRepository<User> users, IRepository<Organisation> organisations, ICurrentUser currentUser,
        IAuditLogger audit, IUnitOfWork uow)
    {
        _volunteers = volunteers;
        _tasks = tasks;
        _users = users;
        _organisations = organisations;
        _currentUser = currentUser;
        _audit = audit;
        _uow = uow;
    }

    public async Task<IReadOnlyList<VolunteerDto>> ListVolunteersAsync(CancellationToken ct = default)
    {
        RequireManage();
        var tasks = await _tasks.ListAsync(null, ct);
        return (await _volunteers.ListAsync(null, ct)).OrderBy(v => v.FullName).Select(v => ToDto(v, tasks)).ToList();
    }

    public async Task<VolunteerDto> RegisterAsync(SaveVolunteerDto dto, CancellationToken ct = default)
    {
        RequireManage();
        var userId = RequireUser();
        var (skills, days) = Validate(dto);

        var organisationId = await CurrentOrganisation.ResolveAsync(_users, _organisations, _currentUser, ct);
        var volunteer = new Volunteer(organisationId, dto.FullName, dto.Email, dto.Phone, skills, days, dto.Latitude, dto.Longitude)
        {
            IsActive = dto.IsActive
        };

        await _volunteers.AddAsync(volunteer, ct);
        await _audit.LogAsync("volunteer.registered", nameof(Volunteer), volunteer.Id.ToString(),
            new { volunteer.FullName }, userId, ct);
        await _uow.SaveChangesAsync(ct);
        return ToDto(volunteer, Array.Empty<VolunteerTask>());
    }

    public async Task<VolunteerDto> UpdateAsync(Guid id, SaveVolunteerDto dto, CancellationToken ct = default)
    {
        RequireManage();
        var userId = RequireUser();
        var (skills, days) = Validate(dto);

        var volunteer = await _volunteers.GetByIdAsync(id, ct) ?? throw new KeyNotFoundException("Volunteer not found.");
        volunteer.UpdateProfile(dto.FullName, dto.Email, dto.Phone, skills, days, dto.Latitude, dto.Longitude);
        volunteer.IsActive = dto.IsActive;

        await _audit.LogAsync("volunteer.updated", nameof(Volunteer), volunteer.Id.ToString(),
            new { volunteer.FullName, volunteer.IsActive }, userId, ct);
        await _uow.SaveChangesAsync(ct);
        return ToDto(volunteer, await _tasks.ListAsync(null, ct));
    }

    public async Task<VolunteerDto> VerifyAsync(Guid id, CancellationToken ct = default)
    {
        RequireManage();
        var userId = RequireUser();
        var volunteer = await _volunteers.GetByIdAsync(id, ct) ?? throw new KeyNotFoundException("Volunteer not found.");

        volunteer.Verify(userId);
        await _audit.LogAsync("volunteer.verified", nameof(Volunteer), volunteer.Id.ToString(), null, userId, ct);
        await _uow.SaveChangesAsync(ct);
        return ToDto(volunteer, await _tasks.ListAsync(null, ct));
    }

    public async Task<IReadOnlyList<VolunteerTaskDto>> ListTasksAsync(CancellationToken ct = default)
    {
        RequireManage();
        var volunteers = (await _volunteers.ListAsync(null, ct)).ToDictionary(v => v.Id);
        return (await _tasks.ListAsync(null, ct))
            .OrderBy(t => t.Status == VolunteerTaskStatus.Completed || t.Status == VolunteerTaskStatus.Cancelled ? 1 : 0)
            .ThenByDescending(t => t.CreatedAtUtc)
            .Select(t => ToDto(t, volunteers))
            .ToList();
    }

    public async Task<VolunteerTaskDto> CreateTaskAsync(CreateTaskDto dto, CancellationToken ct = default)
    {
        RequireManage();
        var userId = RequireUser();

        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(dto.Title)) errors["title"] = new[] { "Enter a title." };
        else if (dto.Title.Trim().Length > 150) errors["title"] = new[] { "Keep the title under 150 characters." };
        if (dto.Description is { Length: > 2000 }) errors["description"] = new[] { "Keep the description under 2000 characters." };
        if (dto.Latitude is < -90 or > 90) errors["latitude"] = new[] { "Latitude must be between -90 and 90." };
        if (dto.Longitude is < -180 or > 180) errors["longitude"] = new[] { "Longitude must be between -180 and 180." };
        var skills = EnumFlags.Parse<VolunteerSkills>(dto.RequiredSkills, "requiredskills", errors);
        if (errors.Count > 0) throw new ValidationFailedException(errors);

        var task = new VolunteerTask(dto.Title, dto.Description ?? "", skills, userId, dto.Latitude, dto.Longitude, dto.DueAtUtc);
        await _tasks.AddAsync(task, ct);
        await _audit.LogAsync("volunteertask.created", nameof(VolunteerTask), task.Id.ToString(), new { task.Title }, userId, ct);
        await _uow.SaveChangesAsync(ct);
        return ToDto(task, new Dictionary<Guid, Volunteer>());
    }

    /// <summary>Suggested volunteers for an open task, best first. The coordinator still chooses.</summary>
    public async Task<IReadOnlyList<VolunteerMatchDto>> SuggestAsync(Guid taskId, CancellationToken ct = default)
    {
        RequireManage();
        var task = await _tasks.GetByIdAsync(taskId, ct) ?? throw new KeyNotFoundException("Task not found.");

        var busy = (await _tasks.ListAsync(t => t.Status == VolunteerTaskStatus.Assigned || t.Status == VolunteerTaskStatus.Accepted, ct))
            .Where(t => t.AssignedVolunteerId is not null)
            .Select(t => t.AssignedVolunteerId!.Value)
            .ToHashSet();

        return VolunteerMatcher.Rank(task, await _volunteers.ListAsync(null, ct), busy);
    }

    public Task<VolunteerTaskDto> AssignAsync(Guid taskId, AssignTaskDto dto, CancellationToken ct = default)
        => ChangeTaskAsync(taskId, "volunteertask.assigned", async (task, volunteers) =>
        {
            var volunteer = volunteers.GetValueOrDefault(dto.VolunteerId) ?? throw new KeyNotFoundException("Volunteer not found.");
            task.Assign(volunteer);
            return new { volunteer = volunteer.FullName };
        }, ct);

    public Task<VolunteerTaskDto> RespondAsync(Guid taskId, RespondDto dto, CancellationToken ct = default)
        => ChangeTaskAsync(taskId, dto.Accepted ? "volunteertask.accepted" : "volunteertask.declined", (task, _) =>
        {
            task.RecordResponse(dto.Accepted, dto.Note);
            return Task.FromResult<object>(new { dto.Accepted });
        }, ct);

    public Task<VolunteerTaskDto> CompleteAsync(Guid taskId, CompleteTaskDto dto, CancellationToken ct = default)
        => ChangeTaskAsync(taskId, "volunteertask.completed", (task, _) =>
        {
            task.Complete(dto.Hours, dto.Notes);
            return Task.FromResult<object>(new { hours = task.HoursWorked });
        }, ct);

    public Task<VolunteerTaskDto> CancelAsync(Guid taskId, CancellationToken ct = default)
        => ChangeTaskAsync(taskId, "volunteertask.cancelled", (task, _) =>
        {
            task.Cancel();
            return Task.FromResult<object>(new { });
        }, ct);

    private async Task<VolunteerTaskDto> ChangeTaskAsync(Guid taskId, string action,
        Func<VolunteerTask, Dictionary<Guid, Volunteer>, Task<object>> change, CancellationToken ct)
    {
        RequireManage();
        var userId = RequireUser();
        var task = await _tasks.GetByIdAsync(taskId, ct) ?? throw new KeyNotFoundException("Task not found.");
        var volunteers = (await _volunteers.ListAsync(null, ct)).ToDictionary(v => v.Id);

        var details = await change(task, volunteers);
        await _audit.LogAsync(action, nameof(VolunteerTask), task.Id.ToString(), details, userId, ct);
        await _uow.SaveChangesAsync(ct); // a stale row version surfaces as 409
        return ToDto(task, volunteers);
    }

    private void RequireManage()
    {
        if (!_currentUser.HasPermission(Permissions.VolunteersManage))
            throw new UnauthorizedAccessException("You do not have permission to manage volunteers.");
    }

    private Guid RequireUser() => _currentUser.UserId ?? throw new UnauthorizedAccessException("Sign in first.");

    private static (VolunteerSkills Skills, WeekDays Days) Validate(SaveVolunteerDto dto)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(dto.FullName)) errors["fullname"] = new[] { "Enter a name." };
        else if (dto.FullName.Trim().Length > 120) errors["fullname"] = new[] { "Keep the name under 120 characters." };
        if (!string.IsNullOrWhiteSpace(dto.Email) && (dto.Email.Length > 256 || !dto.Email.Contains('@')))
            errors["email"] = new[] { "Enter a valid email address." };
        if (dto.Phone is { Length: > 40 }) errors["phone"] = new[] { "Keep the phone number under 40 characters." };
        if (dto.Latitude is < -90 or > 90) errors["latitude"] = new[] { "Latitude must be between -90 and 90." };
        if (dto.Longitude is < -180 or > 180) errors["longitude"] = new[] { "Longitude must be between -180 and 180." };

        var skills = EnumFlags.Parse<VolunteerSkills>(dto.Skills, "skills", errors);
        var days = EnumFlags.Parse<WeekDays>(dto.AvailableDays, "availabledays", errors);
        if (errors.Count > 0) throw new ValidationFailedException(errors);
        return (skills, days);
    }

    private static VolunteerDto ToDto(Volunteer v, IReadOnlyList<VolunteerTask> tasks)
    {
        var done = tasks.Where(t => t.AssignedVolunteerId == v.Id && t.Status == VolunteerTaskStatus.Completed).ToList();
        return new VolunteerDto(v.Id, v.FullName, v.Email, v.Phone, EnumFlags.Names(v.Skills), EnumFlags.Names(v.AvailableDays),
            v.Latitude, v.Longitude, v.IsActive, v.IsVerified, v.VerifiedAtUtc, done.Count, done.Sum(t => t.HoursWorked ?? 0));
    }

    private static VolunteerTaskDto ToDto(VolunteerTask t, IReadOnlyDictionary<Guid, Volunteer> volunteers)
        => new(t.Id, t.Title, t.Description, EnumFlags.Names(t.RequiredSkills), t.Status, t.AssignedVolunteerId,
            t.AssignedVolunteerId is { } id && volunteers.TryGetValue(id, out var v) ? v.FullName : null,
            t.Latitude, t.Longitude, t.DueAtUtc, t.ResponseNote, t.HoursWorked, t.CompletionNotes, t.CreatedAtUtc);
}
