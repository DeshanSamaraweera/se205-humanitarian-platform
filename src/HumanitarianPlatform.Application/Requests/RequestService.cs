using System.Text.Json;
using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Application.Common;
using HumanitarianPlatform.Domain;
using HumanitarianPlatform.Domain.Common;
using HumanitarianPlatform.Domain.Security;

namespace HumanitarianPlatform.Application.Requests;

/// <summary>Submitting and reading requests for help.</summary>
public class RequestService
{
    private readonly IRepository<AssistanceRequest> _requests;
    private readonly IRepository<CrisisEvent> _crises;
    private readonly IRepository<OutboxMessage> _outbox;
    private readonly IRequestQueries _queries;
    private readonly IAuditLogger _audit;
    private readonly IUnitOfWork _uow;
    private readonly ICurrentUser _currentUser;

    public RequestService(IRepository<AssistanceRequest> requests, IRepository<CrisisEvent> crises,
        IRepository<OutboxMessage> outbox, IRequestQueries queries, IAuditLogger audit, IUnitOfWork uow,
        ICurrentUser currentUser)
    {
        _requests = requests;
        _crises = crises;
        _outbox = outbox;
        _queries = queries;
        _audit = audit;
        _uow = uow;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Saves the request, an outbox message and the audit record in one transaction. The assessment happens
    /// afterwards, in the background, so the person gets an answer straight away.
    /// </summary>
    public async Task<RequestSummaryDto> SubmitAsync(SubmitRequestDto dto, CancellationToken ct = default)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException("Sign in to ask for help.");
        Validate(dto);

        var crisis = (await _crises.ListAsync(c => c.Status == CrisisStatus.Active, ct))
            .OrderByDescending(c => c.CreatedAtUtc)
            .FirstOrDefault()
            ?? throw new DomainException("There is no active crisis response to attach this request to.");

        var request = new AssistanceRequest(crisis.Id, userId, dto.Category, dto.DeclaredUrgency, dto.Description,
            dto.Latitude, dto.Longitude, string.IsNullOrWhiteSpace(dto.AddressText) ? null : dto.AddressText.Trim(),
            dto.PeopleAffected);

        await _requests.AddAsync(request, ct);
        await _outbox.AddAsync(
            new OutboxMessage(OutboxTypes.RequestSubmitted, JsonSerializer.Serialize(new { requestId = request.Id })), ct);
        await _audit.LogAsync("request.submitted", nameof(AssistanceRequest), request.Id.ToString(),
            new { category = dto.Category.ToString(), urgency = dto.DeclaredUrgency.ToString(), dto.PeopleAffected },
            userId, ct);
        await _uow.SaveChangesAsync(ct);

        return new RequestSummaryDto(request.Id, request.Category, request.DeclaredUrgency, request.Status,
            request.Description, request.CreatedAtUtc);
    }

    public async Task<IReadOnlyList<RequestSummaryDto>> ListMineAsync(CancellationToken ct = default)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException("Sign in to see your requests.");
        return await _queries.ListByRequesterAsync(userId, ct);
    }

    /// <summary>The owner and reviewers can read a request. Everyone else gets "not found", so ids reveal nothing.</summary>
    public async Task<RequestDetailDto> GetAsync(Guid id, CancellationToken ct = default)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException("Sign in to see this request.");
        var canReview = _currentUser.HasPermission(Permissions.RequestsReview);
        var canAllocate = _currentUser.HasPermission(Permissions.ResourcesAllocate);

        var detail = await _queries.GetDetailAsync(id, ct);
        if (detail is null || (detail.RequesterUserId != userId && !canReview && !canAllocate))
            throw new KeyNotFoundException("Request not found.");

        // Reviewers see everything. Allocators see the request and its history, but not the AI assessment.
        // The person who asked for help sees the status only.
        if (canReview) return detail;
        if (canAllocate) return detail with { Recommendation = null };

        return detail with
        {
            Recommendation = null,
            History = detail.History.Select(entry => entry with { ByUserId = null, Note = null }).ToList()
        };
    }

    private static readonly RequestStatus[] ActiveStatuses =
    {
        RequestStatus.Approved, RequestStatus.Assigned, RequestStatus.InProgress, RequestStatus.Fulfilled
    };

    /// <summary>Approved requests that still need stock, dispatch, delivery or closing. For reviewers and allocators.</summary>
    public async Task<IReadOnlyList<StaffRequestDto>> ListActiveAsync(int take, CancellationToken ct = default)
    {
        if (!_currentUser.HasPermission(Permissions.RequestsReview) &&
            !_currentUser.HasPermission(Permissions.ResourcesAllocate))
            throw new UnauthorizedAccessException("You do not have permission to see the work list.");

        return await _queries.ListByStatusAsync(ActiveStatuses, Math.Clamp(take, 1, 200), ct);
    }

    public async Task<IReadOnlyList<ReviewQueueItemDto>> GetReviewQueueAsync(int take, CancellationToken ct = default)
    {
        if (!_currentUser.HasPermission(Permissions.RequestsReview))
            throw new UnauthorizedAccessException("You do not have permission to review requests.");

        return await _queries.GetReviewQueueAsync(Math.Clamp(take, 1, 200), ct);
    }

    private static void Validate(SubmitRequestDto dto)
    {
        var errors = new Dictionary<string, string[]>();

        if (!Enum.IsDefined(dto.Category)) errors["category"] = new[] { "Choose what kind of help you need." };
        if (!Enum.IsDefined(dto.DeclaredUrgency)) errors["declaredUrgency"] = new[] { "Choose how urgent it is." };

        var description = dto.Description?.Trim() ?? string.Empty;
        if (description.Length < 10 || description.Length > 4000)
            errors["description"] = new[] { "Describe what is needed in 10 to 4000 characters." };

        if (dto.PeopleAffected < 1 || dto.PeopleAffected > 10000)
            errors["peopleAffected"] = new[] { "Enter how many people are affected (1 to 10000)." };

        if ((dto.Latitude is null) != (dto.Longitude is null))
            errors["latitude"] = new[] { "Give both latitude and longitude, or neither." };
        else if (dto.Latitude is < -90 or > 90 || dto.Longitude is < -180 or > 180)
            errors["latitude"] = new[] { "Latitude must be between -90 and 90 and longitude between -180 and 180." };

        if (errors.Count > 0) throw new ValidationFailedException(errors);
    }
}
