using HumanitarianPlatform.Domain.Common;

namespace HumanitarianPlatform.Domain;

/// <summary>
/// A request for help. Requests are never deleted: duplicates are linked (DuplicateOfRequestId)
/// and every status change is written to History.
/// </summary>
public class AssistanceRequest : Entity
{
    // State machine: statuses that are not keys here (Closed, Rejected, MergedDuplicate) are terminal.
    private static readonly Dictionary<RequestStatus, RequestStatus[]> AllowedTransitions = new()
    {
        [RequestStatus.Submitted]      = new[] { RequestStatus.AwaitingReview, RequestStatus.Rejected },
        [RequestStatus.AwaitingReview] = new[] { RequestStatus.Approved, RequestStatus.Rejected, RequestStatus.MergedDuplicate },
        [RequestStatus.Approved]       = new[] { RequestStatus.Assigned, RequestStatus.Closed },
        [RequestStatus.Assigned]       = new[] { RequestStatus.InProgress, RequestStatus.Approved },
        [RequestStatus.InProgress]     = new[] { RequestStatus.Fulfilled, RequestStatus.Assigned },
        [RequestStatus.Fulfilled]      = new[] { RequestStatus.Closed },
    };

    protected AssistanceRequest() { }

    public AssistanceRequest(Guid crisisEventId, Guid requesterUserId, RequestCategory category,
        UrgencyLevel declaredUrgency, string description, double? latitude, double? longitude, string? addressText,
        int peopleAffected = 1)
    {
        if (string.IsNullOrWhiteSpace(description))
            throw new DomainException("A description is required.");
        if (peopleAffected < 1 || peopleAffected > 10000)
            throw new DomainException("People affected must be between 1 and 10,000.");

        CrisisEventId = crisisEventId;
        RequesterUserId = requesterUserId;
        Category = category;
        DeclaredUrgency = declaredUrgency;
        Description = description.Trim();
        Latitude = latitude;
        Longitude = longitude;
        AddressText = addressText;
        PeopleAffected = peopleAffected;
        Status = RequestStatus.Submitted;
        UpdatedAtUtc = CreatedAtUtc;
    }

    public Guid CrisisEventId { get; private set; }
    public Guid? OperationalAreaId { get; set; }
    public Guid RequesterUserId { get; private set; }
    public RequestCategory Category { get; set; }
    public UrgencyLevel DeclaredUrgency { get; private set; }
    /// <summary>Set only by a human decision, never directly by the AI.</summary>
    public UrgencyLevel? FinalUrgency { get; private set; }
    public string Description { get; private set; } = "";
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public string? AddressText { get; set; }
    public int PeopleAffected { get; private set; } = 1;
    public RequestStatus Status { get; private set; }
    public Guid? AssignedToUserId { get; private set; }
    public Guid? DuplicateOfRequestId { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
    public ICollection<RequestHistory> History { get; private set; } = new List<RequestHistory>();

    public void ChangeStatus(RequestStatus to, Guid byUserId, string? note = null)
    {
        if (!AllowedTransitions.TryGetValue(Status, out var allowed) || !allowed.Contains(to))
            throw new DomainException($"A request cannot move from {Status} to {to}.");

        History.Add(new RequestHistory(Id, Status, to, byUserId, note));
        Status = to;
        UpdatedAtUtc = DateTime.UtcNow;
    }

    public void SetFinalUrgency(UrgencyLevel urgency)
    {
        FinalUrgency = urgency;
        UpdatedAtUtc = DateTime.UtcNow;
    }

    public void AssignTo(Guid userId)
    {
        AssignedToUserId = userId;
        UpdatedAtUtc = DateTime.UtcNow;
    }

    public void MarkDuplicateOf(Guid originalRequestId, Guid byUserId)
    {
        if (originalRequestId == Id)
            throw new DomainException("A request cannot be a duplicate of itself.");

        ChangeStatus(RequestStatus.MergedDuplicate, byUserId, $"Merged as duplicate of {originalRequestId}.");
        DuplicateOfRequestId = originalRequestId;
    }
}

/// <summary>One row per status change. CreatedAtUtc is the time of the change.</summary>
public class RequestHistory : Entity
{
    protected RequestHistory() { }

    public RequestHistory(Guid requestId, RequestStatus fromStatus, RequestStatus toStatus, Guid changedByUserId, string? note)
    {
        RequestId = requestId;
        FromStatus = fromStatus;
        ToStatus = toStatus;
        ChangedByUserId = changedByUserId;
        Note = note;
    }

    public Guid RequestId { get; private set; }
    public RequestStatus FromStatus { get; private set; }
    public RequestStatus ToStatus { get; private set; }
    public Guid ChangedByUserId { get; private set; }
    public string? Note { get; private set; }
}
