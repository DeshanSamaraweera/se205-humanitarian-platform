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
}

public class OperationalArea : Entity
{
    public Guid CrisisEventId { get; set; }
    public string Name { get; set; } = "";
    public double CentreLatitude { get; set; }
    public double CentreLongitude { get; set; }
    public double RadiusKm { get; set; }
}
