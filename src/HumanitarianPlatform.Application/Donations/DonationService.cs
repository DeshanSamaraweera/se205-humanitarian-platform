using System.Globalization;
using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Application.Common;
using HumanitarianPlatform.Domain;
using HumanitarianPlatform.Domain.Common;
using HumanitarianPlatform.Domain.Security;

namespace HumanitarianPlatform.Application.Donations;

public record DonationDto(Guid Id, string DonorName, string? DonorEmail, Guid? CampaignId, string? CampaignName,
    DonationType Type, DonationCategory Category, decimal Amount, string? MaterialDescription, int? Quantity,
    DonationStatus Status, string? FlagReason, string? ReviewNote, DateTime ReceivedAtUtc);

public record RecordDonationDto(string DonorName, string? DonorEmail, Guid? CampaignId, DonationType Type,
    DonationCategory Category, decimal Amount, string? MaterialDescription, int? Quantity);

public record ReviewDonationDto(bool Clear, string? Note);
public record CreateCampaignDto(string Name, string? Description, decimal GoalAmount, DateTime? EndsOnUtc);
public record AddExpenditureDto(decimal Amount, DonationCategory Category, string Description);

public record CampaignSummaryDto(Guid? Id, string Name, bool IsActive, decimal Goal, decimal Raised, decimal Spent,
    decimal Balance, double PercentOfGoal, int Donors, int Donations, int AwaitingReview);

public record CategoryTotalDto(DonationCategory Category, decimal Raised, decimal Spent);

/// <summary>The transparency report: what came in, what went out and what is still held, per campaign.</summary>
public record DonationSummaryDto(decimal TotalRaised, decimal TotalSpent, decimal Balance, int AwaitingReview,
    int MaterialDonations, IReadOnlyList<CampaignSummaryDto> Campaigns, IReadOnlyList<CategoryTotalDto> ByCategory);

public class DonationService
{
    private readonly IRepository<Donation> _donations;
    private readonly IRepository<Donor> _donors;
    private readonly IRepository<Campaign> _campaigns;
    private readonly IRepository<Expenditure> _expenditures;
    private readonly ICurrentUser _currentUser;
    private readonly IAuditLogger _audit;
    private readonly IUnitOfWork _uow;

    public DonationService(IRepository<Donation> donations, IRepository<Donor> donors, IRepository<Campaign> campaigns,
        IRepository<Expenditure> expenditures, ICurrentUser currentUser, IAuditLogger audit, IUnitOfWork uow)
    {
        _donations = donations;
        _donors = donors;
        _campaigns = campaigns;
        _expenditures = expenditures;
        _currentUser = currentUser;
        _audit = audit;
        _uow = uow;
    }

    public async Task<IReadOnlyList<DonationDto>> ListAsync(int take, CancellationToken ct = default)
    {
        RequireManage();
        var donors = (await _donors.ListAsync(null, ct)).ToDictionary(d => d.Id);
        var campaigns = (await _campaigns.ListAsync(null, ct)).ToDictionary(c => c.Id);
        return (await _donations.ListAsync(null, ct))
            .OrderBy(d => d.Status == DonationStatus.FlaggedForReview ? 0 : 1)
            .ThenByDescending(d => d.ReceivedAtUtc)
            .Take(Math.Clamp(take, 1, 500))
            .Select(d => ToDto(d, donors, campaigns))
            .ToList();
    }

    public async Task<DonationDto> RecordAsync(RecordDonationDto dto, CancellationToken ct = default)
    {
        RequireManage();
        var userId = RequireUser();

        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(dto.DonorName)) errors["donorname"] = new[] { "Enter the donor's name." };
        else if (dto.DonorName.Trim().Length > 120) errors["donorname"] = new[] { "Keep the name under 120 characters." };
        if (!string.IsNullOrWhiteSpace(dto.DonorEmail) && (dto.DonorEmail.Length > 256 || !dto.DonorEmail.Contains('@')))
            errors["donoremail"] = new[] { "Enter a valid email address." };
        if (dto.Type == DonationType.Monetary)
        {
            if (dto.Amount is < 0.01m or > 10000000m) errors["amount"] = new[] { "Amount must be between 0.01 and 10,000,000." };
        }
        else
        {
            if (string.IsNullOrWhiteSpace(dto.MaterialDescription)) errors["materialdescription"] = new[] { "Describe the goods." };
            else if (dto.MaterialDescription.Length > 300) errors["materialdescription"] = new[] { "Keep the description under 300 characters." };
            if (dto.Quantity is null or < 1 or > 1000000) errors["quantity"] = new[] { "Quantity must be at least 1." };
        }

        Campaign? campaign = null;
        if (dto.CampaignId is { } campaignId)
        {
            campaign = await _campaigns.GetByIdAsync(campaignId, ct);
            if (campaign is null) errors["campaignid"] = new[] { "Choose a campaign from the list." };
            else if (!campaign.IsActive) errors["campaignid"] = new[] { "That campaign is closed." };
        }

        if (errors.Count > 0) throw new ValidationFailedException(errors);

        var donor = await FindOrCreateDonorAsync(dto.DonorName, dto.DonorEmail, ct);
        var donation = new Donation(donor.Id, campaign?.Id, dto.Type, dto.Category, dto.Amount, dto.MaterialDescription,
            dto.Quantity, userId);

        var since = DateTime.UtcNow.AddHours(-24);
        var recent = await _donations.ListAsync(d => d.DonorId == donor.Id && d.ReceivedAtUtc >= since, ct);
        var flag = DonationScreening.Check(donation, recent);
        if (flag is not null) donation.Flag(flag);

        await _donations.AddAsync(donation, ct);
        await _audit.LogAsync("donation.recorded", nameof(Donation), donation.Id.ToString(),
            new { donation.Type, donation.Amount, status = donation.Status.ToString() }, userId, ct);
        await _uow.SaveChangesAsync(ct);

        return ToDto(donation, new Dictionary<Guid, Donor> { [donor.Id] = donor },
            campaign is null ? new Dictionary<Guid, Campaign>() : new Dictionary<Guid, Campaign> { [campaign.Id] = campaign });
    }

    public async Task<DonationDto> ReviewAsync(Guid id, ReviewDonationDto dto, CancellationToken ct = default)
    {
        RequireManage();
        var userId = RequireUser();
        var donation = await _donations.GetByIdAsync(id, ct) ?? throw new KeyNotFoundException("Donation not found.");

        donation.Review(dto.Clear, dto.Note, userId);
        await _audit.LogAsync(dto.Clear ? "donation.cleared" : "donation.rejected", nameof(Donation), donation.Id.ToString(),
            new { dto.Note }, userId, ct);
        await _uow.SaveChangesAsync(ct);

        var donors = (await _donors.ListAsync(null, ct)).ToDictionary(d => d.Id);
        var campaigns = (await _campaigns.ListAsync(null, ct)).ToDictionary(c => c.Id);
        return ToDto(donation, donors, campaigns);
    }

    public async Task<CampaignSummaryDto> CreateCampaignAsync(CreateCampaignDto dto, CancellationToken ct = default)
    {
        RequireManage();
        var userId = RequireUser();

        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(dto.Name)) errors["name"] = new[] { "Enter a name." };
        else if (dto.Name.Trim().Length > 150) errors["name"] = new[] { "Keep the name under 150 characters." };
        if (dto.Description is { Length: > 2000 }) errors["description"] = new[] { "Keep the description under 2000 characters." };
        if (dto.GoalAmount is < 1m or > 1000000000m) errors["goalamount"] = new[] { "The goal must be between 1 and 1,000,000,000." };
        if (errors.Count > 0) throw new ValidationFailedException(errors);

        var campaign = new Campaign(dto.Name, dto.Description, dto.GoalAmount, dto.EndsOnUtc);
        await _campaigns.AddAsync(campaign, ct);
        await _audit.LogAsync("campaign.created", nameof(Campaign), campaign.Id.ToString(), new { campaign.Name, campaign.GoalAmount }, userId, ct);
        await _uow.SaveChangesAsync(ct);

        return DonationReport.Build(new[] { campaign }, Array.Empty<Donation>(), Array.Empty<Expenditure>()).Campaigns.First();
    }

    /// <summary>Money out is capped at the money that is in: spending more than a campaign holds is refused.</summary>
    public async Task<DonationSummaryDto> AddExpenditureAsync(Guid campaignId, AddExpenditureDto dto, CancellationToken ct = default)
    {
        RequireManage();
        var userId = RequireUser();

        var errors = new Dictionary<string, string[]>();
        if (dto.Amount is < 0.01m or > 1000000000m) errors["amount"] = new[] { "Amount must be between 0.01 and 1,000,000,000." };
        if (string.IsNullOrWhiteSpace(dto.Description)) errors["description"] = new[] { "Say what the money was spent on." };
        else if (dto.Description.Length > 300) errors["description"] = new[] { "Keep the description under 300 characters." };
        if (errors.Count > 0) throw new ValidationFailedException(errors);

        var campaign = await _campaigns.GetByIdAsync(campaignId, ct) ?? throw new KeyNotFoundException("Campaign not found.");
        var donations = await _donations.ListAsync(d => d.CampaignId == campaignId, ct);
        var spent = await _expenditures.ListAsync(e => e.CampaignId == campaignId, ct);

        var balance = donations.Where(d => d.CountsAsFunds).Sum(d => d.Amount) - spent.Sum(e => e.Amount);
        if (dto.Amount > balance)
            throw new DomainException($"Only {balance.ToString("N2", CultureInfo.InvariantCulture)} is available in {campaign.Name}. Record the donation first, or clear any flagged ones.");

        var expenditure = new Expenditure(campaign.Id, dto.Category, dto.Amount, dto.Description, userId);
        await _expenditures.AddAsync(expenditure, ct);
        await _audit.LogAsync("campaign.expenditure", nameof(Campaign), campaign.Id.ToString(),
            new { dto.Amount, dto.Category }, userId, ct);
        await _uow.SaveChangesAsync(ct);

        return await GetSummaryAsync(ct);
    }

    public async Task<DonationSummaryDto> GetSummaryAsync(CancellationToken ct = default)
    {
        RequireManage();
        return DonationReport.Build(await _campaigns.ListAsync(null, ct), await _donations.ListAsync(null, ct),
            await _expenditures.ListAsync(null, ct));
    }

    private async Task<Donor> FindOrCreateDonorAsync(string name, string? email, CancellationToken ct)
    {
        var cleanEmail = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
        var existing = (await _donors.ListAsync(null, ct)).FirstOrDefault(d => cleanEmail is not null
            ? string.Equals(d.Email, cleanEmail, StringComparison.OrdinalIgnoreCase)
            : d.Email is null && string.Equals(d.Name, name.Trim(), StringComparison.OrdinalIgnoreCase));
        if (existing is not null) return existing;

        var donor = new Donor(name, cleanEmail);
        await _donors.AddAsync(donor, ct);
        return donor;
    }

    private void RequireManage()
    {
        if (!_currentUser.HasPermission(Permissions.DonationsManage))
            throw new UnauthorizedAccessException("You do not have permission to manage donations.");
    }

    private Guid RequireUser() => _currentUser.UserId ?? throw new UnauthorizedAccessException("Sign in first.");

    private static DonationDto ToDto(Donation d, IReadOnlyDictionary<Guid, Donor> donors, IReadOnlyDictionary<Guid, Campaign> campaigns)
        => new(d.Id, donors.TryGetValue(d.DonorId, out var donor) ? donor.Name : "Unknown donor", donor?.Email,
            d.CampaignId, d.CampaignId is { } c && campaigns.TryGetValue(c, out var campaign) ? campaign.Name : null,
            d.Type, d.Category, d.Amount, d.MaterialDescription, d.Quantity, d.Status, d.FlagReason, d.ReviewNote,
            d.ReceivedAtUtc);
}

/// <summary>The sums behind the transparency report, kept apart from the database so they can be tested.</summary>
public static class DonationReport
{
    public static DonationSummaryDto Build(IEnumerable<Campaign> campaigns, IEnumerable<Donation> donations,
        IEnumerable<Expenditure> expenditures)
    {
        var allDonations = donations.ToList();
        var allSpend = expenditures.ToList();
        var rows = new List<CampaignSummaryDto>();

        foreach (var campaign in campaigns.OrderBy(c => c.Name))
            rows.Add(Row(campaign.Id, campaign.Name, campaign.IsActive, campaign.GoalAmount,
                allDonations.Where(d => d.CampaignId == campaign.Id).ToList(),
                allSpend.Where(e => e.CampaignId == campaign.Id).ToList()));

        var general = allDonations.Where(d => d.CampaignId is null).ToList();
        if (general.Count > 0) rows.Add(Row(null, "No campaign", true, 0, general, new List<Expenditure>()));

        var raised = allDonations.Where(d => d.CountsAsFunds).Sum(d => d.Amount);
        var spent = allSpend.Sum(e => e.Amount);

        var byCategory = Enum.GetValues<DonationCategory>()
            .Select(category => new CategoryTotalDto(category,
                allDonations.Where(d => d.CountsAsFunds && d.Category == category).Sum(d => d.Amount),
                allSpend.Where(e => e.Category == category).Sum(e => e.Amount)))
            .Where(c => c.Raised > 0 || c.Spent > 0)
            .ToList();

        return new DonationSummaryDto(raised, spent, raised - spent,
            allDonations.Count(d => d.Status == DonationStatus.FlaggedForReview),
            allDonations.Count(d => d.Type == DonationType.Material && d.Status != DonationStatus.Rejected),
            rows, byCategory);
    }

    private static CampaignSummaryDto Row(Guid? id, string name, bool active, decimal goal, List<Donation> donations,
        List<Expenditure> spending)
    {
        var raised = donations.Where(d => d.CountsAsFunds).Sum(d => d.Amount);
        var spent = spending.Sum(e => e.Amount);
        return new CampaignSummaryDto(id, name, active, goal, raised, spent, raised - spent,
            goal <= 0 ? 0 : Math.Round((double)(raised / goal) * 100, 1),
            donations.Select(d => d.DonorId).Distinct().Count(), donations.Count,
            donations.Count(d => d.Status == DonationStatus.FlaggedForReview));
    }
}
