using HumanitarianPlatform.Domain;

namespace HumanitarianPlatform.Application.Donations;

/// <summary>
/// Simple, explainable rules that send an unusual donation to a person for review. They never block or delete
/// a donation: a flagged gift waits, with the reason shown, until someone clears or rejects it.
/// </summary>
public static class DonationScreening
{
    public const decimal LargeAmount = 10000m;
    public const int ManyDonationsInADay = 5;

    public static string? Check(Donation donation, IEnumerable<Donation> sameDonorLastDay)
    {
        var reasons = new List<string>();
        var recent = sameDonorLastDay.Where(d => d.Id != donation.Id).ToList();

        if (donation.Type == DonationType.Monetary && donation.Amount >= LargeAmount)
            reasons.Add($"Large single donation (at or above {LargeAmount:N0}).");

        if (donation.Type == DonationType.Monetary &&
            recent.Any(d => d.Type == DonationType.Monetary && d.Amount == donation.Amount))
            reasons.Add("Same amount from the same donor in the last 24 hours: possible duplicate.");

        if (recent.Count + 1 >= ManyDonationsInADay)
            reasons.Add($"{recent.Count + 1} donations from one donor in 24 hours.");

        return reasons.Count == 0 ? null : string.Join(" ", reasons);
    }
}
