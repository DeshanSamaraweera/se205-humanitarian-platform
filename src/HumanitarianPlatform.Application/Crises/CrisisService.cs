using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Application.Common;
using HumanitarianPlatform.Domain;
using HumanitarianPlatform.Domain.Common;
using HumanitarianPlatform.Domain.Security;

namespace HumanitarianPlatform.Application.Crises;

public record AreaDto(Guid Id, string Name, double CentreLatitude, double CentreLongitude, double RadiusKm);

public record CrisisDto(Guid Id, string Name, CrisisType Type, CrisisStatus Status, DateTime CreatedAtUtc,
    DateTime? ClosedAtUtc, IReadOnlyList<AreaDto> Areas);

public record CreateCrisisDto(string Name, CrisisType Type, bool Activate = false);
public record ChangeCrisisStatusDto(CrisisStatus Status);
public record AddAreaDto(string Name, double CentreLatitude, double CentreLongitude, double RadiusKm);

/// <summary>
/// Crisis responses and the operational areas inside them. New help requests attach to the most recently
/// created Active crisis, so activating, stabilising and closing a response changes where requests go.
/// </summary>
public class CrisisService
{
    private readonly IRepository<CrisisEvent> _crises;
    private readonly IRepository<OperationalArea> _areas;
    private readonly ICurrentUser _currentUser;
    private readonly IAuditLogger _audit;
    private readonly IUnitOfWork _uow;

    public CrisisService(IRepository<CrisisEvent> crises, IRepository<OperationalArea> areas, ICurrentUser currentUser,
        IAuditLogger audit, IUnitOfWork uow)
    {
        _crises = crises;
        _areas = areas;
        _currentUser = currentUser;
        _audit = audit;
        _uow = uow;
    }

    public async Task<IReadOnlyList<CrisisDto>> ListAsync(CancellationToken ct = default)
    {
        RequireManage();
        var areas = await _areas.ListAsync(null, ct);
        return (await _crises.ListAsync(null, ct))
            .OrderBy(c => c.Status == CrisisStatus.Closed ? 1 : 0)
            .ThenByDescending(c => c.CreatedAtUtc)
            .Select(c => ToDto(c, areas.Where(a => a.CrisisEventId == c.Id)))
            .ToList();
    }

    public async Task<CrisisDto> CreateAsync(CreateCrisisDto dto, CancellationToken ct = default)
    {
        RequireManage();
        var userId = RequireUser();

        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(dto.Name)) errors["name"] = new[] { "Enter a name." };
        else if (dto.Name.Trim().Length > 150) errors["name"] = new[] { "Keep the name under 150 characters." };
        if (!Enum.IsDefined(dto.Type)) errors["type"] = new[] { "Choose a crisis type." };
        if (errors.Count > 0) throw new ValidationFailedException(errors);

        var crisis = new CrisisEvent
        {
            Name = dto.Name.Trim(),
            Type = dto.Type,
            Status = dto.Activate ? CrisisStatus.Active : CrisisStatus.Planned,
            CreatedByUserId = userId
        };
        await _crises.AddAsync(crisis, ct);
        await _audit.LogAsync("crisis.created", nameof(CrisisEvent), crisis.Id.ToString(),
            new { crisis.Name, status = crisis.Status.ToString() }, userId, ct);
        await _uow.SaveChangesAsync(ct);
        return ToDto(crisis, Array.Empty<OperationalArea>());
    }

    public async Task<CrisisDto> ChangeStatusAsync(Guid id, ChangeCrisisStatusDto dto, CancellationToken ct = default)
    {
        RequireManage();
        var userId = RequireUser();
        var crisis = await _crises.GetByIdAsync(id, ct) ?? throw new KeyNotFoundException("Crisis not found.");

        var before = crisis.Status;
        crisis.MoveTo(dto.Status);
        await _audit.LogAsync("crisis.status_changed", nameof(CrisisEvent), crisis.Id.ToString(),
            new { from = before.ToString(), to = crisis.Status.ToString() }, userId, ct);
        await _uow.SaveChangesAsync(ct);
        return ToDto(crisis, await _areas.ListAsync(a => a.CrisisEventId == id, ct));
    }

    public async Task<CrisisDto> AddAreaAsync(Guid crisisId, AddAreaDto dto, CancellationToken ct = default)
    {
        RequireManage();
        var userId = RequireUser();

        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(dto.Name)) errors["name"] = new[] { "Enter a name." };
        else if (dto.Name.Trim().Length > 150) errors["name"] = new[] { "Keep the name under 150 characters." };
        if (dto.CentreLatitude is < -90 or > 90) errors["centrelatitude"] = new[] { "Latitude must be between -90 and 90." };
        if (dto.CentreLongitude is < -180 or > 180) errors["centrelongitude"] = new[] { "Longitude must be between -180 and 180." };
        if (dto.RadiusKm is < 0.1 or > 500) errors["radiuskm"] = new[] { "The radius must be between 0.1 and 500 km." };
        if (errors.Count > 0) throw new ValidationFailedException(errors);

        var crisis = await _crises.GetByIdAsync(crisisId, ct) ?? throw new KeyNotFoundException("Crisis not found.");
        if (crisis.Status == CrisisStatus.Closed) throw new DomainException("This crisis is closed, so areas cannot be added.");

        var area = new OperationalArea
        {
            CrisisEventId = crisisId,
            Name = dto.Name.Trim(),
            CentreLatitude = dto.CentreLatitude,
            CentreLongitude = dto.CentreLongitude,
            RadiusKm = dto.RadiusKm
        };
        await _areas.AddAsync(area, ct);
        await _audit.LogAsync("crisis.area_added", nameof(CrisisEvent), crisis.Id.ToString(), new { area.Name, area.RadiusKm }, userId, ct);
        await _uow.SaveChangesAsync(ct);
        return ToDto(crisis, await _areas.ListAsync(a => a.CrisisEventId == crisisId, ct));
    }

    private void RequireManage()
    {
        if (!_currentUser.HasPermission(Permissions.CrisesManage))
            throw new UnauthorizedAccessException("You do not have permission to manage crisis events.");
    }

    private Guid RequireUser() => _currentUser.UserId ?? throw new UnauthorizedAccessException("Sign in first.");

    private static CrisisDto ToDto(CrisisEvent c, IEnumerable<OperationalArea> areas)
        => new(c.Id, c.Name, c.Type, c.Status, c.CreatedAtUtc, c.ClosedAtUtc,
            areas.OrderBy(a => a.Name).Select(a => new AreaDto(a.Id, a.Name, a.CentreLatitude, a.CentreLongitude, a.RadiusKm)).ToList());
}
