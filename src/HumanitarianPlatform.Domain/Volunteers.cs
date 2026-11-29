using HumanitarianPlatform.Domain.Common;

namespace HumanitarianPlatform.Domain;

[Flags]
public enum VolunteerSkills
{
    None = 0, FirstAid = 1, Driving = 2, Cooking = 4, Translation = 8, Logistics = 16, Counselling = 32, Construction = 64
}

[Flags]
public enum WeekDays
{
    None = 0, Monday = 1, Tuesday = 2, Wednesday = 4, Thursday = 8, Friday = 16, Saturday = 32, Sunday = 64
}

public enum VolunteerTaskStatus { Open, Assigned, Accepted, Completed, Cancelled }

/// <summary>A volunteer's profile: skills, the days they can help and where they are based.</summary>
public class Volunteer : Entity
{
    protected Volunteer() { }

    public Volunteer(Guid organisationId, string fullName, string? email, string? phone, VolunteerSkills skills,
        WeekDays availableDays, double? latitude, double? longitude)
    {
        OrganisationId = organisationId;
        UpdateProfile(fullName, email, phone, skills, availableDays, latitude, longitude);
    }

    public Guid OrganisationId { get; private set; }
    public string FullName { get; private set; } = "";
    public string? Email { get; private set; }
    public string? Phone { get; private set; }
    public VolunteerSkills Skills { get; private set; }
    public WeekDays AvailableDays { get; private set; }
    public double? Latitude { get; private set; }
    public double? Longitude { get; private set; }
    /// <summary>False while the volunteer is not taking assignments (away, resting, withdrawn).</summary>
    public bool IsActive { get; set; } = true;
    public bool IsVerified { get; private set; }
    public DateTime? VerifiedAtUtc { get; private set; }
    public Guid? VerifiedByUserId { get; private set; }

    public void UpdateProfile(string fullName, string? email, string? phone, VolunteerSkills skills,
        WeekDays availableDays, double? latitude, double? longitude)
    {
        if (string.IsNullOrWhiteSpace(fullName)) throw new DomainException("A volunteer needs a name.");

        FullName = fullName.Trim();
        Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
        Phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();
        Skills = skills;
        AvailableDays = availableDays;
        Latitude = latitude;
        Longitude = longitude;
    }

    /// <summary>Only verified volunteers can be given tasks.</summary>
    public void Verify(Guid byUserId)
    {
        if (IsVerified) throw new DomainException($"{FullName} is already verified.");

        IsVerified = true;
        VerifiedAtUtc = DateTime.UtcNow;
        VerifiedByUserId = byUserId;
    }
}

/// <summary>
/// A job for one volunteer: Open, then Assigned, then Accepted, then Completed. A decline puts it back to Open.
/// The state rules live here, so no screen or API call can skip a step.
/// </summary>
public class VolunteerTask : Entity
{
    protected VolunteerTask() { }

    public VolunteerTask(string title, string description, VolunteerSkills requiredSkills, Guid createdByUserId,
        double? latitude, double? longitude, DateTime? dueAtUtc)
    {
        if (string.IsNullOrWhiteSpace(title)) throw new DomainException("A task needs a title.");

        Title = title.Trim();
        Description = description?.Trim() ?? "";
        RequiredSkills = requiredSkills;
        CreatedByUserId = createdByUserId;
        Latitude = latitude;
        Longitude = longitude;
        DueAtUtc = dueAtUtc;
    }

    public string Title { get; private set; } = "";
    public string Description { get; private set; } = "";
    public VolunteerSkills RequiredSkills { get; private set; }
    public double? Latitude { get; private set; }
    public double? Longitude { get; private set; }
    public DateTime? DueAtUtc { get; private set; }
    public Guid CreatedByUserId { get; private set; }
    public VolunteerTaskStatus Status { get; private set; } = VolunteerTaskStatus.Open;
    public Guid? AssignedVolunteerId { get; private set; }
    public DateTime? AssignedAtUtc { get; private set; }
    public DateTime? AcceptedAtUtc { get; private set; }
    public string? ResponseNote { get; private set; }
    public DateTime? CompletedAtUtc { get; private set; }
    public decimal? HoursWorked { get; private set; }
    public string? CompletionNotes { get; private set; }
    /// <summary>Two coordinators cannot assign the same task to two volunteers at once.</summary>
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public void Assign(Volunteer volunteer)
    {
        if (Status != VolunteerTaskStatus.Open) throw Wrong("assigned");
        if (!volunteer.IsVerified) throw new DomainException($"{volunteer.FullName} has not been verified yet.");
        if (!volunteer.IsActive) throw new DomainException($"{volunteer.FullName} is not taking assignments right now.");

        AssignedVolunteerId = volunteer.Id;
        AssignedAtUtc = DateTime.UtcNow;
        ResponseNote = null;
        Status = VolunteerTaskStatus.Assigned;
    }

    /// <summary>The volunteer's answer. Accepting moves on; declining frees the task for someone else.</summary>
    public void RecordResponse(bool accepted, string? note)
    {
        if (Status != VolunteerTaskStatus.Assigned) throw Wrong("answered");

        ResponseNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (accepted)
        {
            AcceptedAtUtc = DateTime.UtcNow;
            Status = VolunteerTaskStatus.Accepted;
        }
        else
        {
            AssignedVolunteerId = null;
            AssignedAtUtc = null;
            Status = VolunteerTaskStatus.Open;
        }
    }

    public void Complete(decimal hours, string? notes)
    {
        if (Status != VolunteerTaskStatus.Accepted) throw Wrong("completed");
        if (hours <= 0 || hours > 240) throw new DomainException("Hours worked must be more than 0 and at most 240.");

        HoursWorked = Math.Round(hours, 2);
        CompletionNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        CompletedAtUtc = DateTime.UtcNow;
        Status = VolunteerTaskStatus.Completed;
    }

    public void Cancel()
    {
        if (Status is VolunteerTaskStatus.Completed or VolunteerTaskStatus.Cancelled) throw Wrong("cancelled");
        Status = VolunteerTaskStatus.Cancelled;
    }

    private DomainException Wrong(string verb) => new($"This task is {Status}, so it cannot be {verb} now.");
}
