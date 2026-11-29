using HumanitarianPlatform.Domain.Common;

namespace HumanitarianPlatform.Domain;

public class CrisisEvent : Entity
{
    public string Name { get; set; } = "";
    public CrisisType Type { get; set; }
    public CrisisStatus Status { get; set; } = CrisisStatus.Active;
    public DateTime? ClosedAtUtc { get; set; }
    public Guid CreatedByUserId { get; set; }
    public ICollection<OperationalArea> Areas { get; set; } = new List<OperationalArea>();

    private static readonly Dictionary<CrisisStatus, CrisisStatus[]> Allowed = new()
    {
        [CrisisStatus.Planned] = new[] { CrisisStatus.Active, CrisisStatus.Closed },
        [CrisisStatus.Active] = new[] { CrisisStatus.Stabilising, CrisisStatus.Closed },
        [CrisisStatus.Stabilising] = new[] { CrisisStatus.Active, CrisisStatus.Closed },
        [CrisisStatus.Closed] = Array.Empty<CrisisStatus>()
    };

    /// <summary>Planned, Active, Stabilising, then Closed. A closed response cannot be reopened.</summary>
    public void MoveTo(CrisisStatus next)
    {
        if (!Allowed[Status].Contains(next))
            throw new Common.DomainException($"A {Status} crisis cannot move to {next}.");

        Status = next;
        if (next == CrisisStatus.Closed) ClosedAtUtc = DateTime.UtcNow;
    }
}

public class OperationalArea : Entity
{
    public Guid CrisisEventId { get; set; }
    public string Name { get; set; } = "";
    public double CentreLatitude { get; set; }
    public double CentreLongitude { get; set; }
    public double RadiusKm { get; set; }
}
