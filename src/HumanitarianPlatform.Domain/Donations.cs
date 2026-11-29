using HumanitarianPlatform.Domain.Common;

namespace HumanitarianPlatform.Domain;

public enum DonationType { Monetary, Material }
public enum DonationCategory { General, Food, Water, Medicine, Shelter, Logistics }
public enum DonationStatus { Recorded, FlaggedForReview, Cleared, Rejected }

public class Donor : Entity
{
    protected Donor() { }

    public Donor(string name, string? email)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new DomainException("A donor needs a name.");
        Name = name.Trim();
        Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
    }

    public string Name { get; private set; } = "";
    public string? Email { get; private set; }
}

public class Campaign : Entity
{
    protected Campaign() { }

    public Campaign(string name, string? description, decimal goalAmount, DateTime? endsOnUtc)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new DomainException("A campaign needs a name.");
        if (goalAmount <= 0) throw new DomainException("The goal must be more than zero.");

        Name = name.Trim();
        Description = description?.Trim();
        GoalAmount = goalAmount;
        EndsOnUtc = endsOnUtc;
    }

    public string Name { get; private set; } = "";
    public string? Description { get; private set; }
    public decimal GoalAmount { get; private set; }
    public DateTime? EndsOnUtc { get; private set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>
/// A gift of money or goods. A donation the screening rules find unusual starts as FlaggedForReview; a person
/// then clears or rejects it. Flagged and rejected gifts do not count as funds that can be spent.
/// </summary>
public class Donation : Entity
{
    protected Donation() { }

    public Donation(Guid donorId, Guid? campaignId, DonationType type, DonationCategory category, decimal amount,
        string? materialDescription, int? quantity, Guid recordedByUserId)
    {
        if (type == DonationType.Monetary)
        {
            if (amount <= 0) throw new DomainException("A money donation must be more than zero.");
        }
        else
        {
            if (string.IsNullOrWhiteSpace(materialDescription)) throw new DomainException("Describe the goods donated.");
            if (quantity is null or < 1) throw new DomainException("Quantity must be at least 1.");
        }

        DonorId = donorId;
        CampaignId = campaignId;
        Type = type;
        Category = category;
        Amount = type == DonationType.Monetary ? Math.Round(amount, 2) : 0;
        MaterialDescription = type == DonationType.Material ? materialDescription!.Trim() : null;
        Quantity = type == DonationType.Material ? quantity : null;
        RecordedByUserId = recordedByUserId;
        ReceivedAtUtc = DateTime.UtcNow;
    }

    public Guid DonorId { get; private set; }
    public Guid? CampaignId { get; private set; }
    public DonationType Type { get; private set; }
    public DonationCategory Category { get; private set; }
    public decimal Amount { get; private set; }
    public string? MaterialDescription { get; private set; }
    public int? Quantity { get; private set; }
    public DonationStatus Status { get; private set; } = DonationStatus.Recorded;
    public string? FlagReason { get; private set; }
    public string? ReviewNote { get; private set; }
    public Guid? ReviewedByUserId { get; private set; }
    public DateTime? ReviewedAtUtc { get; private set; }
    public Guid RecordedByUserId { get; private set; }
    public DateTime ReceivedAtUtc { get; private set; }

    /// <summary>Money that counts towards a campaign's balance.</summary>
    public bool CountsAsFunds => Type == DonationType.Monetary && Status is DonationStatus.Recorded or DonationStatus.Cleared;

    public void Flag(string reason)
    {
        if (Status != DonationStatus.Recorded) throw new DomainException($"A {Status} donation cannot be flagged.");
        FlagReason = reason;
        Status = DonationStatus.FlaggedForReview;
    }

    public void Review(bool clear, string? note, Guid byUserId)
    {
        if (Status != DonationStatus.FlaggedForReview) throw new DomainException("Only a flagged donation can be reviewed.");
        if (!clear && string.IsNullOrWhiteSpace(note)) throw new DomainException("Say why you are rejecting this donation.");

        ReviewNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        ReviewedByUserId = byUserId;
        ReviewedAtUtc = DateTime.UtcNow;
        Status = clear ? DonationStatus.Cleared : DonationStatus.Rejected;
    }
}

/// <summary>Money spent from a campaign's funds.</summary>
public class Expenditure : Entity
{
    protected Expenditure() { }

    public Expenditure(Guid campaignId, DonationCategory category, decimal amount, string description, Guid recordedByUserId)
    {
        if (amount <= 0) throw new DomainException("An expenditure must be more than zero.");
        if (string.IsNullOrWhiteSpace(description)) throw new DomainException("Say what the money was spent on.");

        CampaignId = campaignId;
        Category = category;
        Amount = Math.Round(amount, 2);
        Description = description.Trim();
        RecordedByUserId = recordedByUserId;
    }

    public Guid CampaignId { get; private set; }
    public DonationCategory Category { get; private set; }
    public decimal Amount { get; private set; }
    public string Description { get; private set; } = "";
    public Guid RecordedByUserId { get; private set; }
}
