using HumanitarianPlatform.Application.Allocation;
using HumanitarianPlatform.Application.Common;
using HumanitarianPlatform.Domain;
using HumanitarianPlatform.Domain.Common;
using HumanitarianPlatform.Domain.Security;
using HumanitarianPlatform.Tests.Support;

namespace HumanitarianPlatform.Tests.Allocation;

public class AllocationServiceTests
{
    private const string Allocate = Permissions.ResourcesAllocate;

    private static AllocateDto Lines(ResourceInventory inventory, int quantity)
        => new(new[] { new AllocationLineDto(inventory.Id, quantity) });

    [Fact]
    public async Task Allocating_the_full_need_reserves_stock_assigns_the_request_and_queues_a_notification()
    {
        var f = new AllocationFixture();
        var depot = f.AddStock(ResourceCategory.Food, "Central depot", 100);
        var request = f.AddApproved(RequestCategory.Food, UrgencyLevel.High, 11);

        await f.NewAllocationService(Allocate).AllocateAsync(request.Id, Lines(depot, 11));

        Assert.Equal(RequestStatus.Assigned, request.Status);
        Assert.Equal(11, depot.QuantityReserved);
        Assert.Equal(11, Assert.Single(f.Allocations.Items).Quantity);
        var message = Assert.Single(f.Outbox.Items);
        Assert.Equal(OutboxTypes.RequestNotification, message.Type);
        Assert.Contains("Assigned", message.PayloadJson);
        Assert.Equal("request.allocated", Assert.Single(f.Audit.Events).Action);
    }

    [Fact]
    public async Task A_partial_allocation_keeps_the_request_approved_and_reports_what_is_still_needed()
    {
        var f = new AllocationFixture();
        var depot = f.AddStock(ResourceCategory.Food, "Central depot", 5);
        var request = f.AddApproved(RequestCategory.Food, UrgencyLevel.High, 11);

        var plan = await f.NewAllocationService(Allocate).AllocateAsync(request.Id, Lines(depot, 5));

        Assert.Equal(RequestStatus.Approved, request.Status);
        Assert.Equal(6, plan.Need!.Remaining);
        Assert.Empty(f.Outbox.Items);
    }

    [Fact]
    public async Task Taking_more_than_is_needed_is_refused()
    {
        var f = new AllocationFixture();
        var depot = f.AddStock(ResourceCategory.Food, "Central depot", 100);
        var request = f.AddApproved(RequestCategory.Food, UrgencyLevel.High, 11);

        await Assert.ThrowsAsync<DomainException>(() => f.NewAllocationService(Allocate).AllocateAsync(request.Id, Lines(depot, 12)));
        Assert.Equal(0, depot.QuantityReserved);
    }

    [Fact]
    public async Task Stock_taken_by_someone_else_in_the_meantime_is_refused()
    {
        var f = new AllocationFixture();
        var depot = f.AddStock(ResourceCategory.Food, "Central depot", 10);
        var request = f.AddApproved(RequestCategory.Food, UrgencyLevel.High, 11);
        depot.TryReserve(8); // another coordinator got there first

        await Assert.ThrowsAsync<DomainException>(() => f.NewAllocationService(Allocate).AllocateAsync(request.Id, Lines(depot, 5)));
        Assert.Empty(f.Allocations.Items);
    }

    [Fact]
    public async Task Only_approved_requests_can_be_allocated()
    {
        var f = new AllocationFixture();
        var depot = f.AddStock(ResourceCategory.Food, "Central depot", 100);
        var request = f.AddRequest(RequestCategory.Food, UrgencyLevel.High, "Four people need food today.");

        await Assert.ThrowsAsync<DomainException>(() => f.NewAllocationService(Allocate).AllocateAsync(request.Id, Lines(depot, 1)));
    }

    [Fact]
    public async Task Allocating_needs_the_allocate_permission()
    {
        var f = new AllocationFixture();
        var depot = f.AddStock(ResourceCategory.Food, "Central depot", 100);
        var request = f.AddApproved(RequestCategory.Food, UrgencyLevel.High, 11);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => f.NewAllocationService().AllocateAsync(request.Id, Lines(depot, 11)));
    }

    [Fact]
    public async Task The_plan_keeps_stock_for_more_urgent_waiting_requests()
    {
        var f = new AllocationFixture();
        f.AddStock(ResourceCategory.Medicine, "Warehouse", 120);
        var medium = f.AddApproved(RequestCategory.Medicine, UrgencyLevel.Medium, 200); // 50 kits each
        f.AddApproved(RequestCategory.Medicine, UrgencyLevel.High, 200);
        var critical = f.AddApproved(RequestCategory.Medicine, UrgencyLevel.Critical, 200);

        var service = f.NewAllocationService(Allocate);
        var mediumPlan = await service.GetPlanAsync(medium.Id);
        var criticalPlan = await service.GetPlanAsync(critical.Id);

        Assert.Equal(20, mediumPlan.Lines.Sum(l => l.Quantity));
        Assert.Equal(30, mediumPlan.Shortfall);
        Assert.Contains("kept for more urgent", mediumPlan.Rationale);
        Assert.Equal(50, criticalPlan.Lines.Sum(l => l.Quantity));
        Assert.Equal(0, criticalPlan.Shortfall);
    }

    [Fact]
    public async Task A_shelter_request_is_placed_in_a_shelter_with_room()
    {
        var f = new AllocationFixture();
        var hall = f.AddShelter("Community hall", 10);
        var request = f.AddApproved(RequestCategory.Shelter, UrgencyLevel.Medium, 6);

        await f.NewAllocationService(Allocate).AllocateAsync(request.Id, new AllocateDto(ShelterId: hall.Id));

        Assert.Equal(RequestStatus.Assigned, request.Status);
        Assert.Equal(6, hall.Occupancy);
        Assert.Single(f.Placements.Items);
    }

    [Fact]
    public async Task A_shelter_without_room_for_the_household_is_refused()
    {
        var f = new AllocationFixture();
        var hall = f.AddShelter("Small hall", 4);
        var request = f.AddApproved(RequestCategory.Shelter, UrgencyLevel.Medium, 6);

        await Assert.ThrowsAsync<DomainException>(() =>
            f.NewAllocationService(Allocate).AllocateAsync(request.Id, new AllocateDto(ShelterId: hall.Id)));
        Assert.Equal(0, hall.Occupancy);
    }

    [Fact]
    public async Task Dispatch_deliver_and_close_follow_the_request_to_the_end()
    {
        var f = new AllocationFixture();
        var depot = f.AddStock(ResourceCategory.Food, "Central depot", 100);
        var request = f.AddApproved(RequestCategory.Food, UrgencyLevel.High, 11);
        var service = f.NewAllocationService(Allocate);
        await service.AllocateAsync(request.Id, Lines(depot, 11));

        await service.AdvanceAsync(request.Id, FulfilmentStep.Dispatch);
        Assert.Equal(RequestStatus.InProgress, request.Status);
        Assert.Equal(89, depot.QuantityOnHand);
        Assert.Equal(0, depot.QuantityReserved);
        Assert.Equal(AllocationStatus.Dispatched, f.Allocations.Items[0].Status);

        await service.AdvanceAsync(request.Id, FulfilmentStep.Deliver);
        Assert.Equal(RequestStatus.Fulfilled, request.Status);
        Assert.Equal(AllocationStatus.Delivered, f.Allocations.Items[0].Status);
        Assert.Equal(2, f.Outbox.Items.Count); // assigned, then fulfilled

        await service.AdvanceAsync(request.Id, FulfilmentStep.Close);
        Assert.Equal(RequestStatus.Closed, request.Status);
    }

    [Fact]
    public async Task Closing_a_shelter_request_frees_the_places()
    {
        var f = new AllocationFixture();
        var hall = f.AddShelter("Community hall", 10);
        var request = f.AddApproved(RequestCategory.Shelter, UrgencyLevel.Medium, 6);
        var service = f.NewAllocationService(Allocate);
        await service.AllocateAsync(request.Id, new AllocateDto(ShelterId: hall.Id));

        await service.AdvanceAsync(request.Id, FulfilmentStep.Dispatch);
        await service.AdvanceAsync(request.Id, FulfilmentStep.Deliver);
        await service.AdvanceAsync(request.Id, FulfilmentStep.Close);

        Assert.Equal(0, hall.Occupancy);
        Assert.NotNull(f.Placements.Items[0].ReleasedAtUtc);
    }

    [Fact]
    public async Task Steps_must_happen_in_order()
    {
        var f = new AllocationFixture();
        var request = f.AddApproved(RequestCategory.Food, UrgencyLevel.High, 11);

        await Assert.ThrowsAsync<DomainException>(() => f.NewAllocationService(Allocate).AdvanceAsync(request.Id, FulfilmentStep.Deliver));
    }
}
