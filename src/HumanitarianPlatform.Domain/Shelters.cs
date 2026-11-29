using HumanitarianPlatform.Domain.Common;

namespace HumanitarianPlatform.Domain;

public class Shelter : Entity
{
    protected Shelter() { }

    public Shelter(Guid organisationId, string name, int capacity, double latitude, double longitude,
        ShelterFacilities facilities)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new DomainException("Shelter name is required.");
        if (capacity <= 0) throw new DomainException("Capacity must be positive.");

        OrganisationId = organisationId;
        Name = name.Trim();
        Capacity = capacity;
        Latitude = latitude;
        Longitude = longitude;
        Facilities = facilities;
    }

    public Guid OrganisationId { get; private set; }
    public Guid? CrisisEventId { get; set; }
    public string Name { get; private set; } = "";
    public double Latitude { get; private set; }
    public double Longitude { get; private set; }
    public int Capacity { get; private set; }
    public int Occupancy { get; private set; }
    public ShelterFacilities Facilities { get; set; }
    public bool IsActive { get; set; } = true;
    /// <summary>Optimistic concurrency token: two coordinators cannot both take the last bed.</summary>
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public int Available => Capacity - Occupancy;

    /// <summary>Changes the basic details. Capacity can never drop below the people already placed.</summary>
    public void UpdateDetails(string name, int capacity, double latitude, double longitude)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new DomainException("Shelter name is required.");
        if (capacity <= 0) throw new DomainException("Capacity must be positive.");
        if (capacity < Occupancy)
            throw new DomainException($"Capacity cannot be lower than the {Occupancy} people already placed here.");

        Name = name.Trim();
        Capacity = capacity;
        Latitude = latitude;
        Longitude = longitude;
    }

    /// <summary>Over-allocation is impossible: returns false and changes nothing if people do not fit.</summary>
    public bool TryAllocate(int people)
    {
        if (people <= 0) throw new ArgumentOutOfRangeException(nameof(people), "People must be positive.");
        if (!IsActive || people > Available) return false;

        Occupancy += people;
        return true;
    }

    public void Release(int people)
    {
        if (people <= 0) throw new ArgumentOutOfRangeException(nameof(people), "People must be positive.");
        Occupancy = Math.Max(0, Occupancy - people);
    }
}

public class ShelterAllocation : Entity
{
    protected ShelterAllocation() { }

    public ShelterAllocation(Guid shelterId, Guid requestId, int householdSize, Guid allocatedByUserId)
    {
        if (householdSize <= 0) throw new DomainException("Household size must be positive.");

        ShelterId = shelterId;
        RequestId = requestId;
        HouseholdSize = householdSize;
        AllocatedByUserId = allocatedByUserId;
    }

    public Guid ShelterId { get; private set; }
    public Guid RequestId { get; private set; }
    public int HouseholdSize { get; private set; }
    public Guid AllocatedByUserId { get; private set; }
    public DateTime? ReleasedAtUtc { get; private set; }

    public void MarkReleased() => ReleasedAtUtc = DateTime.UtcNow;
}
