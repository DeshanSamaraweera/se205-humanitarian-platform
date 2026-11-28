using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Application.Allocation;
using HumanitarianPlatform.Domain;

namespace HumanitarianPlatform.Tests.Allocation;

public class NeedsCalculatorTests
{
    [Fact]
    public void Food_is_one_pack_per_person_and_water_is_three_litres_per_person()
    {
        Assert.Equal(11, NeedsCalculator.For(RequestCategory.Food, 11)!.Quantity);
        Assert.Equal(12, NeedsCalculator.For(RequestCategory.Water, 4)!.Quantity);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(4, 1)]
    [InlineData(5, 2)]
    [InlineData(9, 3)]
    public void Medicine_is_one_kit_for_every_four_people_rounded_up(int people, int kits)
    {
        Assert.Equal(kits, NeedsCalculator.For(RequestCategory.Medicine, people)!.Quantity);
    }

    [Fact]
    public void Transport_needs_one_vehicle_and_shelter_and_other_have_no_stock_rule()
    {
        var transport = NeedsCalculator.For(RequestCategory.Transport, 30)!;
        Assert.Equal(ResourceCategory.Vehicle, transport.Category);
        Assert.Equal(1, transport.Quantity);
        Assert.Null(NeedsCalculator.For(RequestCategory.Shelter, 6));
        Assert.Null(NeedsCalculator.For(RequestCategory.Other, 6));
    }
}

public class AllocationStrategyTests
{
    private static AllocationCandidate Candidate(int available, double km = 0) => new(Guid.NewGuid(), Guid.NewGuid(), available, km);

    private static AllocationContext Context(UrgencyLevel urgency, int needed, AllocationCandidate[] candidates,
        params CompetingDemand[] competing)
        => new(Guid.NewGuid(), urgency, needed, candidates, competing);

    private static CompetingDemand Demand(UrgencyLevel urgency, int quantity) => new(Guid.NewGuid(), urgency, quantity);

    [Fact]
    public void One_location_that_can_cover_the_need_is_preferred_over_splitting()
    {
        var near = Candidate(5, 1);
        var far = Candidate(50, 10);

        var proposal = new MultiConstraintAllocationStrategy().Propose(Context(UrgencyLevel.High, 20, new[] { near, far }));

        var line = Assert.Single(proposal.Lines);
        Assert.Equal(far.InventoryId, line.InventoryId);
        Assert.Equal(20, line.Quantity);
        Assert.Equal(0, proposal.Shortfall);
    }

    [Fact]
    public void When_no_single_location_is_enough_the_need_is_split_nearest_first()
    {
        var near = Candidate(8, 1);
        var far = Candidate(6, 5);

        var proposal = new MultiConstraintAllocationStrategy().Propose(Context(UrgencyLevel.High, 12, new[] { far, near }));

        Assert.Equal(2, proposal.Lines.Count);
        Assert.Equal((near.InventoryId, 8), (proposal.Lines[0].InventoryId, proposal.Lines[0].Quantity));
        Assert.Equal((far.InventoryId, 4), (proposal.Lines[1].InventoryId, proposal.Lines[1].Quantity));
        Assert.Equal(0, proposal.Shortfall);
    }

    [Fact]
    public void Not_enough_stock_gives_a_partial_proposal_and_names_the_shortfall()
    {
        var proposal = new MultiConstraintAllocationStrategy().Propose(Context(UrgencyLevel.High, 30, new[] { Candidate(10), Candidate(5) }));

        Assert.Equal(15, proposal.Lines.Sum(l => l.Quantity));
        Assert.Equal(15, proposal.Shortfall);
        Assert.Contains("Short by 15", proposal.Rationale);
    }

    [Fact]
    public void Stock_is_kept_for_more_urgent_requests_that_are_waiting()
    {
        var proposal = new MultiConstraintAllocationStrategy().Propose(Context(UrgencyLevel.Medium, 50, new[] { Candidate(120) },
            Demand(UrgencyLevel.High, 50), Demand(UrgencyLevel.Critical, 50)));

        Assert.Equal(20, proposal.Lines.Sum(l => l.Quantity));
        Assert.Equal(30, proposal.Shortfall);
        Assert.Contains("kept for more urgent", proposal.Rationale);
    }

    [Fact]
    public void A_critical_request_may_use_everything()
    {
        var proposal = new MultiConstraintAllocationStrategy().Propose(Context(UrgencyLevel.Critical, 50, new[] { Candidate(60) },
            Demand(UrgencyLevel.Critical, 50)));

        Assert.Equal(50, proposal.Lines.Sum(l => l.Quantity));
        Assert.Equal(0, proposal.Shortfall);
    }

    [Fact]
    public void Waiting_requests_of_the_same_or_lower_urgency_do_not_hold_stock_back()
    {
        var proposal = new MultiConstraintAllocationStrategy().Propose(Context(UrgencyLevel.High, 50, new[] { Candidate(60) },
            Demand(UrgencyLevel.High, 50), Demand(UrgencyLevel.Low, 50)));

        Assert.Equal(50, proposal.Lines.Sum(l => l.Quantity));
    }

    [Fact]
    public void The_nearest_first_baseline_ignores_urgency_and_other_requests()
    {
        var context = Context(UrgencyLevel.Medium, 50, new[] { Candidate(120) },
            Demand(UrgencyLevel.High, 50), Demand(UrgencyLevel.Critical, 50));

        var baseline = new NearestFirstAllocationStrategy().Propose(context);
        var multi = new MultiConstraintAllocationStrategy().Propose(context);

        Assert.Equal(50, baseline.Lines.Sum(l => l.Quantity));
        Assert.Equal(20, multi.Lines.Sum(l => l.Quantity));
    }
}

public class ShelterPlacementTests
{
    private static ShelterOption Option(string name, int available, double lat = 0)
        => new(Guid.NewGuid(), name, lat, 0, 100, available, new[] { "Water" });

    [Fact]
    public void The_nearest_shelter_with_room_for_everyone_is_recommended()
    {
        var plan = ShelterPlacement.Plan(6, 0, 0, new[] { Option("Far hall", 50, 0.5), Option("Small hall", 3, 0.0), Option("Near hall", 10, 0.1) });

        Assert.Equal("Near hall", plan.Recommended!.Name);
        Assert.Equal(0, plan.Shortfall);
    }

    [Fact]
    public void A_household_is_not_split_so_no_room_means_no_recommendation()
    {
        var plan = ShelterPlacement.Plan(6, null, null, new[] { Option("A", 4), Option("B", 5) });

        Assert.Null(plan.Recommended);
        Assert.Equal(6, plan.Shortfall);
    }
}
