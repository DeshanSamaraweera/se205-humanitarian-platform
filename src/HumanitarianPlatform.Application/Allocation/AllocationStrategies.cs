using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Domain;

namespace HumanitarianPlatform.Application.Allocation;

/// <summary>
/// Weighs several things at once, not only distance:
/// urgency (a critical request may use everything), other waiting requests (stock is kept for those that are
/// more urgent), quantity (one location is preferred over splitting) and distance (nearest first).
/// </summary>
public class MultiConstraintAllocationStrategy : IAllocationStrategy
{
    public string Name => "multi-constraint";

    public AllocationProposal Propose(AllocationContext context)
    {
        var total = context.Candidates.Sum(candidate => candidate.Available);
        var kept = context.Urgency == UrgencyLevel.Critical
            ? 0
            : context.CompetingDemands.Where(demand => demand.Urgency > context.Urgency).Sum(demand => demand.Quantity);
        var usable = Math.Max(0, total - kept);
        var target = Math.Min(context.QuantityNeeded, usable);

        var lines = new List<AllocationLine>();
        var notes = new List<string>();
        if (kept > 0) notes.Add($"{Math.Min(kept, total)} kept for more urgent requests that are waiting.");

        if (target > 0)
        {
            var nearestFirst = context.Candidates.OrderBy(c => c.DistanceKm).ThenByDescending(c => c.Available).ToList();
            var single = nearestFirst.FirstOrDefault(c => c.Available >= target);
            if (single is not null)
            {
                lines.Add(new AllocationLine(single.InventoryId, target));
                notes.Add("All from one location, to keep delivery simple.");
            }
            else
            {
                var left = target;
                foreach (var candidate in nearestFirst)
                {
                    if (left == 0) break;
                    var take = Math.Min(left, candidate.Available);
                    lines.Add(new AllocationLine(candidate.InventoryId, take));
                    left -= take;
                }
                notes.Add($"Split across {lines.Count} locations, nearest first.");
            }
        }

        var shortfall = context.QuantityNeeded - lines.Sum(line => line.Quantity);
        var summary = shortfall > 0 ? $"Short by {shortfall}." : "Fully covered.";
        return new AllocationProposal(lines, shortfall, string.Join(" ", notes.Prepend(summary)));
    }
}

/// <summary>The simple baseline: nearest location first, ignoring urgency and other requests. Kept to compare against.</summary>
public class NearestFirstAllocationStrategy : IAllocationStrategy
{
    public string Name => "nearest-first";

    public AllocationProposal Propose(AllocationContext context)
    {
        var lines = new List<AllocationLine>();
        var left = context.QuantityNeeded;

        foreach (var candidate in context.Candidates.OrderBy(c => c.DistanceKm))
        {
            if (left == 0) break;
            var take = Math.Min(left, candidate.Available);
            if (take <= 0) continue;
            lines.Add(new AllocationLine(candidate.InventoryId, take));
            left -= take;
        }

        return new AllocationProposal(lines, left, left > 0 ? $"Short by {left}. Nearest first." : "Fully covered. Nearest first.");
    }
}
