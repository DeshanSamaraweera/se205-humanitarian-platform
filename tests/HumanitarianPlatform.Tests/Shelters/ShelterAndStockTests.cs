using HumanitarianPlatform.Application.Common;
using HumanitarianPlatform.Application.Shelters;
using HumanitarianPlatform.Application.Stock;
using HumanitarianPlatform.Domain;
using HumanitarianPlatform.Domain.Common;
using HumanitarianPlatform.Domain.Security;
using HumanitarianPlatform.Tests.Support;

namespace HumanitarianPlatform.Tests.Shelters;

internal class ManagementFixture
{
    public InMemoryRepository<Shelter> Shelters { get; } = new();
    public InMemoryRepository<ResourceInventory> Inventories { get; } = new();
    public InMemoryRepository<ResourceType> Types { get; } = new();
    public InMemoryRepository<User> Users { get; } = new();
    public InMemoryRepository<Organisation> Organisations { get; } = new();
    public FakeAuditLogger Audit { get; } = new();
    public FakeUnitOfWork Uow { get; } = new();
    public Guid UserId { get; } = Guid.NewGuid();

    public ManagementFixture()
    {
        Organisations.Items.Add(new Organisation { Name = "Relief Aid Network" });
    }

    public ShelterService NewShelterService(params string[] permissions)
        => new(Shelters, Users, Organisations, new FakeCurrentUser(permissions) { UserId = UserId }, Audit, Uow);

    public StockService NewStockService(params string[] permissions)
        => new(Inventories, Types, Users, Organisations, new FakeCurrentUser(permissions) { UserId = UserId }, Audit, Uow);
}

public class ShelterServiceTests
{
    private static SaveShelterDto Valid(string name = "Hall A", int capacity = 100, bool active = true)
        => new(name, capacity, 6.9, 79.8, new[] { "Water", "Medical" }, active);

    [Fact]
    public async Task Creating_a_shelter_needs_the_shelters_manage_permission()
    {
        var f = new ManagementFixture();

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            f.NewShelterService(Permissions.ReportsView).CreateAsync(Valid()));
    }

    [Fact]
    public async Task A_new_shelter_is_saved_with_its_facilities_and_audited()
    {
        var f = new ManagementFixture();

        var created = await f.NewShelterService(Permissions.SheltersManage).CreateAsync(Valid());

        Assert.Equal(100, created.Available);
        Assert.Equal(new[] { "Medical", "Water" }, created.Facilities.OrderBy(x => x).ToArray());
        Assert.Contains(f.Audit.Events, e => e.Action == "shelter.created");
        Assert.Single(f.Shelters.Items);
    }

    [Fact]
    public async Task Bad_input_is_reported_per_field()
    {
        var f = new ManagementFixture();
        var bad = new SaveShelterDto("", 0, 120, 10, new[] { "Jacuzzi" });

        var error = await Assert.ThrowsAsync<ValidationFailedException>(() =>
            f.NewShelterService(Permissions.SheltersManage).CreateAsync(bad));

        Assert.True(error.Errors.ContainsKey("name"));
        Assert.True(error.Errors.ContainsKey("capacity"));
        Assert.True(error.Errors.ContainsKey("latitude"));
        Assert.True(error.Errors.ContainsKey("facilities"));
    }

    [Fact]
    public async Task Capacity_cannot_be_cut_below_the_people_already_placed()
    {
        var f = new ManagementFixture();
        var service = f.NewShelterService(Permissions.SheltersManage);
        var created = await service.CreateAsync(Valid(capacity: 50));
        f.Shelters.Items.Single().TryAllocate(30);

        await Assert.ThrowsAsync<DomainException>(() => service.UpdateAsync(created.Id, Valid(capacity: 20)));
        var raised = await service.UpdateAsync(created.Id, Valid(capacity: 80));

        Assert.Equal(50, raised.Available);
    }

    [Fact]
    public async Task A_shelter_with_people_in_it_cannot_be_closed()
    {
        var f = new ManagementFixture();
        var service = f.NewShelterService(Permissions.SheltersManage);
        var created = await service.CreateAsync(Valid());
        f.Shelters.Items.Single().TryAllocate(5);

        await Assert.ThrowsAsync<DomainException>(() => service.UpdateAsync(created.Id, Valid(active: false)));
    }

    [Fact]
    public async Task The_public_list_shows_open_shelters_only_to_signed_in_people()
    {
        var f = new ManagementFixture();
        var manager = f.NewShelterService(Permissions.SheltersManage);
        await manager.CreateAsync(Valid("Open hall"));
        var closed = await manager.CreateAsync(Valid("Closed hall"));
        await manager.UpdateAsync(closed.Id, Valid("Closed hall", active: false));

        var list = await f.NewShelterService(Permissions.RequestsCreate).ListPublicAsync();

        Assert.Equal("Open hall", list.Single().Name);
    }
}

public class StockServiceTests
{
    private static ResourceType AddType(ManagementFixture f)
    {
        var type = new ResourceType { Name = "Blanket", Category = ResourceCategory.Other, Unit = "piece" };
        f.Types.Items.Add(type);
        return type;
    }

    [Fact]
    public async Task Stock_screens_need_the_resources_manage_permission()
    {
        var f = new ManagementFixture();

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            f.NewStockService(Permissions.ReportsView).ListAsync());
    }

    [Fact]
    public async Task Stock_can_be_started_at_a_location_and_then_topped_up()
    {
        var f = new ManagementFixture();
        var type = AddType(f);
        var service = f.NewStockService(Permissions.ResourcesManage);

        var added = await service.AddLocationAsync(new AddStockDto(type.Id, "North depot", 6.9, 79.8, 40, 10));
        var topped = await service.ReplenishAsync(added.Id, new ReplenishDto(25));

        Assert.Equal(65, topped.OnHand);
        Assert.Equal(65, topped.Available);
        Assert.Contains(f.Audit.Events, e => e.Action == "stock.replenished");
    }

    [Fact]
    public async Task A_stock_location_for_an_unknown_resource_is_rejected()
    {
        var f = new ManagementFixture();

        var error = await Assert.ThrowsAsync<ValidationFailedException>(() =>
            f.NewStockService(Permissions.ResourcesManage)
                .AddLocationAsync(new AddStockDto(Guid.NewGuid(), "Depot", 6.9, 79.8, 5, 1)));

        Assert.True(error.Errors.ContainsKey("resourcetypeid"));
    }

    [Fact]
    public async Task Replenishing_needs_a_positive_quantity()
    {
        var f = new ManagementFixture();
        var type = AddType(f);
        var service = f.NewStockService(Permissions.ResourcesManage);
        var added = await service.AddLocationAsync(new AddStockDto(type.Id, "Depot", 6.9, 79.8, 5, 1));

        await Assert.ThrowsAsync<ValidationFailedException>(() => service.ReplenishAsync(added.Id, new ReplenishDto(0)));
    }
}
