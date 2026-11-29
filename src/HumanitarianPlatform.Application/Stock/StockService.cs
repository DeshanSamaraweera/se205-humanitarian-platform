using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Application.Common;
using HumanitarianPlatform.Domain;
using HumanitarianPlatform.Domain.Security;

namespace HumanitarianPlatform.Application.Stock;

public record StockItemDto(Guid Id, Guid ResourceTypeId, string ResourceName, string Unit, string LocationName,
    double Latitude, double Longitude, int OnHand, int Reserved, int Available, int ReorderLevel, bool IsLow);

public record ResourceTypeDto(Guid Id, string Name, ResourceCategory Category, string Unit);

public record AddStockDto(Guid ResourceTypeId, string LocationName, double Latitude, double Longitude, int Quantity,
    int ReorderLevel);

public record ReplenishDto(int Quantity);

/// <summary>Stock locations and replenishment. Reservation rules stay on ResourceInventory.</summary>
public class StockService
{
    private readonly IRepository<ResourceInventory> _inventories;
    private readonly IRepository<ResourceType> _types;
    private readonly IRepository<User> _users;
    private readonly IRepository<Organisation> _organisations;
    private readonly ICurrentUser _currentUser;
    private readonly IAuditLogger _audit;
    private readonly IUnitOfWork _uow;

    public StockService(IRepository<ResourceInventory> inventories, IRepository<ResourceType> types,
        IRepository<User> users, IRepository<Organisation> organisations, ICurrentUser currentUser,
        IAuditLogger audit, IUnitOfWork uow)
    {
        _inventories = inventories;
        _types = types;
        _users = users;
        _organisations = organisations;
        _currentUser = currentUser;
        _audit = audit;
        _uow = uow;
    }

    public async Task<IReadOnlyList<StockItemDto>> ListAsync(CancellationToken ct = default)
    {
        RequireManage();
        var types = (await _types.ListAsync(null, ct)).ToDictionary(t => t.Id);
        return (await _inventories.ListAsync(null, ct))
            .Where(i => types.ContainsKey(i.ResourceTypeId))
            .Select(i => ToDto(i, types[i.ResourceTypeId]))
            .OrderBy(i => i.ResourceName).ThenBy(i => i.LocationName)
            .ToList();
    }

    public async Task<IReadOnlyList<ResourceTypeDto>> ListTypesAsync(CancellationToken ct = default)
    {
        RequireManage();
        return (await _types.ListAsync(null, ct)).OrderBy(t => t.Name)
            .Select(t => new ResourceTypeDto(t.Id, t.Name, t.Category, t.Unit)).ToList();
    }

    public async Task<StockItemDto> AddLocationAsync(AddStockDto dto, CancellationToken ct = default)
    {
        RequireManage();
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException("Sign in first.");

        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(dto.LocationName)) errors["locationname"] = new[] { "Enter a location name." };
        else if (dto.LocationName.Trim().Length > 120) errors["locationname"] = new[] { "Keep the name under 120 characters." };
        if (dto.Quantity is < 0 or > 1000000) errors["quantity"] = new[] { "Quantity must be between 0 and 1,000,000." };
        if (dto.ReorderLevel is < 0 or > 1000000) errors["reorderlevel"] = new[] { "Reorder level must be between 0 and 1,000,000." };
        if (dto.Latitude is < -90 or > 90) errors["latitude"] = new[] { "Latitude must be between -90 and 90." };
        if (dto.Longitude is < -180 or > 180) errors["longitude"] = new[] { "Longitude must be between -180 and 180." };
        var type = await _types.GetByIdAsync(dto.ResourceTypeId, ct);
        if (type is null) errors["resourcetypeid"] = new[] { "Choose a resource type." };
        if (errors.Count > 0) throw new ValidationFailedException(errors);

        var organisationId = await CurrentOrganisation.ResolveAsync(_users, _organisations, _currentUser, ct);
        var inventory = new ResourceInventory(organisationId, type!.Id, dto.LocationName.Trim(), dto.Latitude,
            dto.Longitude, dto.Quantity, dto.ReorderLevel);

        await _inventories.AddAsync(inventory, ct);
        await _audit.LogAsync("stock.added", nameof(ResourceInventory), inventory.Id.ToString(),
            new { type = type.Name, inventory.LocationName, dto.Quantity }, userId, ct);
        await _uow.SaveChangesAsync(ct);
        return ToDto(inventory, type);
    }

    public async Task<StockItemDto> ReplenishAsync(Guid id, ReplenishDto dto, CancellationToken ct = default)
    {
        RequireManage();
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException("Sign in first.");

        if (dto.Quantity is < 1 or > 1000000)
            throw new ValidationFailedException(new Dictionary<string, string[]>
            {
                ["quantity"] = new[] { "Quantity must be between 1 and 1,000,000." }
            });

        var inventory = await _inventories.GetByIdAsync(id, ct) ?? throw new KeyNotFoundException("Stock not found.");
        var type = await _types.GetByIdAsync(inventory.ResourceTypeId, ct) ?? throw new KeyNotFoundException("Resource type not found.");

        inventory.Replenish(dto.Quantity);
        await _audit.LogAsync("stock.replenished", nameof(ResourceInventory), inventory.Id.ToString(),
            new { added = dto.Quantity, onHand = inventory.QuantityOnHand }, userId, ct);
        await _uow.SaveChangesAsync(ct); // a stale row version surfaces as 409: refresh and try again
        return ToDto(inventory, type);
    }

    private void RequireManage()
    {
        if (!_currentUser.HasPermission(Permissions.ResourcesManage))
            throw new UnauthorizedAccessException("You do not have permission to manage stock.");
    }

    private static StockItemDto ToDto(ResourceInventory i, ResourceType t) => new(i.Id, t.Id, t.Name, t.Unit,
        i.LocationName, i.Latitude, i.Longitude, i.QuantityOnHand, i.QuantityReserved, i.Available, i.ReorderLevel,
        i.IsBelowReorderLevel);
}
