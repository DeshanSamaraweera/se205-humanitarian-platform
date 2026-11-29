using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Application.Common;
using HumanitarianPlatform.Domain;
using HumanitarianPlatform.Domain.Common;
using HumanitarianPlatform.Domain.Security;

namespace HumanitarianPlatform.Application.Shelters;

public record ShelterDto(Guid Id, string Name, int Capacity, int Occupancy, int Available, double Latitude,
    double Longitude, IReadOnlyList<string> Facilities, bool IsActive);

public record SaveShelterDto(string Name, int Capacity, double Latitude, double Longitude,
    IReadOnlyList<string>? Facilities, bool IsActive = true);

/// <summary>Register and maintain shelters. The no-over-allocation rule itself lives on the Shelter entity.</summary>
public class ShelterService
{
    private readonly IRepository<Shelter> _shelters;
    private readonly IRepository<User> _users;
    private readonly IRepository<Organisation> _organisations;
    private readonly ICurrentUser _currentUser;
    private readonly IAuditLogger _audit;
    private readonly IUnitOfWork _uow;

    public ShelterService(IRepository<Shelter> shelters, IRepository<User> users,
        IRepository<Organisation> organisations, ICurrentUser currentUser, IAuditLogger audit, IUnitOfWork uow)
    {
        _shelters = shelters;
        _users = users;
        _organisations = organisations;
        _currentUser = currentUser;
        _audit = audit;
        _uow = uow;
    }

    public async Task<IReadOnlyList<ShelterDto>> ListAsync(CancellationToken ct = default)
    {
        RequireManage();
        return (await _shelters.ListAsync(null, ct)).OrderBy(s => s.Name).Select(ToDto).ToList();
    }

    /// <summary>Open shelters with their free places, for any signed-in person (the "safe places" page).</summary>
    public async Task<IReadOnlyList<ShelterDto>> ListPublicAsync(CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated) throw new UnauthorizedAccessException("Sign in to see shelters.");
        return (await _shelters.ListAsync(s => s.IsActive, ct)).OrderBy(s => s.Name).Select(ToDto).ToList();
    }

    public async Task<ShelterDto> CreateAsync(SaveShelterDto dto, CancellationToken ct = default)
    {
        RequireManage();
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException("Sign in first.");
        var facilities = Validate(dto);

        var organisationId = await CurrentOrganisation.ResolveAsync(_users, _organisations, _currentUser, ct);
        var shelter = new Shelter(organisationId, dto.Name, dto.Capacity, dto.Latitude, dto.Longitude, facilities)
        {
            IsActive = dto.IsActive
        };

        await _shelters.AddAsync(shelter, ct);
        await _audit.LogAsync("shelter.created", nameof(Shelter), shelter.Id.ToString(),
            new { shelter.Name, shelter.Capacity }, userId, ct);
        await _uow.SaveChangesAsync(ct);
        return ToDto(shelter);
    }

    public async Task<ShelterDto> UpdateAsync(Guid id, SaveShelterDto dto, CancellationToken ct = default)
    {
        RequireManage();
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException("Sign in first.");
        var facilities = Validate(dto);

        var shelter = await _shelters.GetByIdAsync(id, ct) ?? throw new KeyNotFoundException("Shelter not found.");
        if (!dto.IsActive && shelter.Occupancy > 0)
            throw new DomainException($"{shelter.Occupancy} people are placed here. Release them before closing this shelter.");

        shelter.UpdateDetails(dto.Name, dto.Capacity, dto.Latitude, dto.Longitude);
        shelter.Facilities = facilities;
        shelter.IsActive = dto.IsActive;

        await _audit.LogAsync("shelter.updated", nameof(Shelter), shelter.Id.ToString(),
            new { shelter.Name, shelter.Capacity, shelter.IsActive }, userId, ct);
        await _uow.SaveChangesAsync(ct);
        return ToDto(shelter);
    }

    private void RequireManage()
    {
        if (!_currentUser.HasPermission(Permissions.SheltersManage))
            throw new UnauthorizedAccessException("You do not have permission to manage shelters.");
    }

    private static ShelterFacilities Validate(SaveShelterDto dto)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(dto.Name)) errors["name"] = new[] { "Enter a name." };
        else if (dto.Name.Trim().Length > 120) errors["name"] = new[] { "Keep the name under 120 characters." };
        if (dto.Capacity is < 1 or > 100000) errors["capacity"] = new[] { "Capacity must be between 1 and 100000." };
        if (dto.Latitude is < -90 or > 90) errors["latitude"] = new[] { "Latitude must be between -90 and 90." };
        if (dto.Longitude is < -180 or > 180) errors["longitude"] = new[] { "Longitude must be between -180 and 180." };

        var flags = ShelterFacilities.None;
        foreach (var name in dto.Facilities ?? Array.Empty<string>())
        {
            if (Enum.TryParse<ShelterFacilities>(name, ignoreCase: true, out var flag) && flag != ShelterFacilities.None)
                flags |= flag;
            else
                errors["facilities"] = new[] { $"'{name}' is not a known facility." };
        }

        if (errors.Count > 0) throw new ValidationFailedException(errors);
        return flags;
    }

    private static ShelterDto ToDto(Shelter s) => new(s.Id, s.Name, s.Capacity, s.Occupancy, s.Available, s.Latitude,
        s.Longitude,
        Enum.GetValues<ShelterFacilities>().Where(f => f != ShelterFacilities.None && s.Facilities.HasFlag(f))
            .Select(f => f.ToString()).ToList(),
        s.IsActive);
}
