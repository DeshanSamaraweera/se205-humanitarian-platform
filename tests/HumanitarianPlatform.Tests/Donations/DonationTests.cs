using HumanitarianPlatform.Application.Common;
using HumanitarianPlatform.Application.Donations;
using HumanitarianPlatform.Domain;
using HumanitarianPlatform.Domain.Common;
using HumanitarianPlatform.Domain.Security;
using HumanitarianPlatform.Tests.Support;

namespace HumanitarianPlatform.Tests.Donations;

internal class DonationFixture
{
    public InMemoryRepository<Donation> Donations { get; } = new();
    public InMemoryRepository<Donor> Donors { get; } = new();
    public InMemoryRepository<Campaign> Campaigns { get; } = new();
    public InMemoryRepository<Expenditure> Expenditures { get; } = new();
    public FakeAuditLogger Audit { get; } = new();
    public FakeUnitOfWork Uow { get; } = new();
    public Guid UserId { get; } = Guid.NewGuid();

    public DonationService NewService(params string[] permissions)
        => new(Donations, Donors, Campaigns, Expenditures, new FakeCurrentUser(permissions) { UserId = UserId }, Audit, Uow);

    public DonationService Officer() => NewService(Permissions.DonationsManage);

    public static RecordDonationDto Money(decimal amount, Guid? campaignId = null, string donor = "Global Fund", string email = "fund@example.org")
        => new(donor, email, campaignId, DonationType.Monetary, DonationCategory.Food, amount, null, null);
}

public class DonationServiceTests
{
    [Fact]
    public async Task Donation_screens_need_the_donations_manage_permission()
    {
        var f = new DonationFixture();

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            f.NewService(Permissions.ReportsView).GetSummaryAsync());
    }

    [Fact]
    public async Task An_ordinary_donation_is_recorded_counted_and_audited()
    {
        var f = new DonationFixture();
        var service = f.Officer();
        var campaign = await service.CreateCampaignAsync(new CreateCampaignDto("Flood fund", null, 1000m, null));

        var donation = await service.RecordAsync(DonationFixture.Money(250m, campaign.Id));
        var summary = await service.GetSummaryAsync();

        Assert.Equal(DonationStatus.Recorded, donation.Status);
        Assert.Equal("Flood fund", donation.CampaignName);
        Assert.Equal(250m, summary.TotalRaised);
        Assert.Equal(25, summary.Campaigns.Single().PercentOfGoal);
        Assert.Contains(f.Audit.Events, e => e.Action == "donation.recorded");
    }

    [Fact]
    public async Task A_large_donation_is_flagged_and_only_counts_once_a_person_clears_it()
    {
        var f = new DonationFixture();
        var service = f.Officer();

        var donation = await service.RecordAsync(DonationFixture.Money(12000m));
        var before = await service.GetSummaryAsync();
        await service.ReviewAsync(donation.Id, new ReviewDonationDto(true, "Confirmed with the donor"));
        var after = await service.GetSummaryAsync();

        Assert.Equal(DonationStatus.FlaggedForReview, donation.Status);
        Assert.Contains("Large single donation", donation.FlagReason);
        Assert.Equal(0m, before.TotalRaised);
        Assert.Equal(1, before.AwaitingReview);
        Assert.Equal(12000m, after.TotalRaised);
        Assert.Equal(0, after.AwaitingReview);
    }

    [Fact]
    public async Task The_same_amount_from_the_same_donor_twice_in_a_day_is_flagged_as_a_possible_duplicate()
    {
        var f = new DonationFixture();
        var service = f.Officer();

        var first = await service.RecordAsync(DonationFixture.Money(100m));
        var second = await service.RecordAsync(DonationFixture.Money(100m));

        Assert.Equal(DonationStatus.Recorded, first.Status);
        Assert.Equal(DonationStatus.FlaggedForReview, second.Status);
        Assert.Contains("duplicate", second.FlagReason);
        Assert.Single(f.Donors.Items); // one donor, found again by email
    }

    [Fact]
    public async Task Rejecting_a_flagged_donation_needs_a_reason_and_keeps_it_out_of_the_funds()
    {
        var f = new DonationFixture();
        var service = f.Officer();
        var donation = await service.RecordAsync(DonationFixture.Money(15000m));

        await Assert.ThrowsAsync<DomainException>(() => service.ReviewAsync(donation.Id, new ReviewDonationDto(false, " ")));
        var rejected = await service.ReviewAsync(donation.Id, new ReviewDonationDto(false, "Could not verify the source"));

        Assert.Equal(DonationStatus.Rejected, rejected.Status);
        Assert.Equal(0m, (await service.GetSummaryAsync()).TotalRaised);
        await Assert.ThrowsAsync<DomainException>(() => service.ReviewAsync(donation.Id, new ReviewDonationDto(true, null)));
    }

    [Fact]
    public async Task Spending_is_capped_at_the_money_the_campaign_holds()
    {
        var f = new DonationFixture();
        var service = f.Officer();
        var campaign = await service.CreateCampaignAsync(new CreateCampaignDto("Flood fund", null, 5000m, null));
        await service.RecordAsync(DonationFixture.Money(1000m, campaign.Id));

        var summary = await service.AddExpenditureAsync(campaign.Id!.Value,
            new AddExpenditureDto(400m, DonationCategory.Food, "Rice and dhal"));
        var tooMuch = () => service.AddExpenditureAsync(campaign.Id!.Value,
            new AddExpenditureDto(700m, DonationCategory.Water, "Bottled water"));

        Assert.Equal(600m, summary.Balance);
        await Assert.ThrowsAsync<DomainException>(tooMuch);
    }

    [Fact]
    public async Task A_closed_campaign_does_not_accept_donations()
    {
        var f = new DonationFixture();
        var service = f.Officer();
        var campaign = await service.CreateCampaignAsync(new CreateCampaignDto("Old appeal", null, 100m, null));
        f.Campaigns.Items.Single().IsActive = false;

        var error = await Assert.ThrowsAsync<ValidationFailedException>(() =>
            service.RecordAsync(DonationFixture.Money(10m, campaign.Id)));

        Assert.True(error.Errors.ContainsKey("campaignid"));
    }

    [Fact]
    public async Task A_gift_of_goods_needs_a_description_and_a_quantity_and_is_not_money()
    {
        var f = new DonationFixture();
        var service = f.Officer();

        await Assert.ThrowsAsync<ValidationFailedException>(() => service.RecordAsync(
            new RecordDonationDto("A. Donor", null, null, DonationType.Material, DonationCategory.Shelter, 0, "", 0)));

        var tents = await service.RecordAsync(
            new RecordDonationDto("A. Donor", null, null, DonationType.Material, DonationCategory.Shelter, 0, "Family tents", 12));
        var summary = await service.GetSummaryAsync();

        Assert.Equal(12, tents.Quantity);
        Assert.Equal(0m, summary.TotalRaised);
        Assert.Equal(1, summary.MaterialDonations);
    }
}

public class DonationScreeningTests
{
    private static Donation Money(decimal amount, Guid donor)
        => new(donor, null, DonationType.Monetary, DonationCategory.General, amount, null, null, Guid.NewGuid());

    [Fact]
    public void An_ordinary_first_donation_is_not_flagged()
        => Assert.Null(DonationScreening.Check(Money(50m, Guid.NewGuid()), Array.Empty<Donation>()));

    [Fact]
    public void Five_donations_from_one_donor_in_a_day_are_flagged()
    {
        var donor = Guid.NewGuid();
        var earlier = new[] { Money(10m, donor), Money(20m, donor), Money(30m, donor), Money(40m, donor) };

        var reason = DonationScreening.Check(Money(50m, donor), earlier);

        Assert.Contains("5 donations", reason);
    }
}
