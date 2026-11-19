using HumanitarianPlatform.Domain;

namespace HumanitarianPlatform.Tests.Domain;

public class ShelterTests
{
    private static Shelter NewShelter(int capacity) =>
        new(Guid.NewGuid(), "Community Hall", capacity, 0, 0, ShelterFacilities.Water);

    [Fact]
    public void Allocating_within_capacity_increases_occupancy()
    {
        var shelter = NewShelter(10);

        Assert.True(shelter.TryAllocate(4));
        Assert.Equal(4, shelter.Occupancy);
        Assert.Equal(6, shelter.Available);
    }

    [Fact]
    public void Over_allocation_is_rejected_and_occupancy_is_unchanged()
    {
        var shelter = NewShelter(5);
        shelter.TryAllocate(3);

        Assert.False(shelter.TryAllocate(3));
        Assert.Equal(3, shelter.Occupancy);
    }

    [Fact]
    public void Inactive_shelter_accepts_nobody()
    {
        var shelter = NewShelter(10);
        shelter.IsActive = false;

        Assert.False(shelter.TryAllocate(1));
    }
}

public class ResourceInventoryTests
{
    private static ResourceInventory NewStock(int onHand) =>
        new(Guid.NewGuid(), Guid.NewGuid(), "Central depot", 0, 0, onHand, reorderLevel: 5);

    [Fact]
    public void Reserving_reduces_available_stock()
    {
        var stock = NewStock(20);

        Assert.True(stock.TryReserve(8));
        Assert.Equal(12, stock.Available);
    }

    [Fact]
    public void Two_competing_requests_cannot_reserve_the_same_last_units()
    {
        var stock = NewStock(10);

        Assert.True(stock.TryReserve(7));   // first urgent request gets its units
        Assert.False(stock.TryReserve(7));  // second one is refused, never double-booked
        Assert.Equal(3, stock.Available);
    }

    [Fact]
    public void Dispatch_converts_a_reservation_into_a_stock_reduction()
    {
        var stock = NewStock(10);
        stock.TryReserve(4);

        stock.ConfirmDispatch(4);

        Assert.Equal(6, stock.QuantityOnHand);
        Assert.Equal(0, stock.QuantityReserved);
    }

    [Fact]
    public void Low_stock_is_flagged_for_replenishment()
    {
        var stock = NewStock(10);
        stock.TryReserve(6);

        Assert.True(stock.IsBelowReorderLevel);
    }
}
