using HumanitarianPlatform.Domain.Common;

namespace HumanitarianPlatform.Domain;

public class ResourceType : Entity
{
    public string Name { get; set; } = "";
    public ResourceCategory Category { get; set; }
    public string Unit { get; set; } = "unit";
}

/// <summary>Stock of one resource type held by one organisation at one location.</summary>
public class ResourceInventory : Entity
{
    protected ResourceInventory() { }

    public ResourceInventory(Guid organisationId, Guid resourceTypeId, string locationName,
        double latitude, double longitude, int quantityOnHand, int reorderLevel)
    {
        if (quantityOnHand < 0) throw new DomainException("Quantity cannot be negative.");

        OrganisationId = organisationId;
        ResourceTypeId = resourceTypeId;
        LocationName = locationName;
        Latitude = latitude;
        Longitude = longitude;
        QuantityOnHand = quantityOnHand;
        ReorderLevel = reorderLevel;
    }

    public Guid OrganisationId { get; private set; }
    public Guid ResourceTypeId { get; private set; }
    public string LocationName { get; private set; } = "";
    public double Latitude { get; private set; }
    public double Longitude { get; private set; }
    public int QuantityOnHand { get; private set; }
    public int QuantityReserved { get; private set; }
    public int ReorderLevel { get; set; }
    /// <summary>Optimistic concurrency token: competing urgent requests cannot double-book the same stock.</summary>
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public int Available => QuantityOnHand - QuantityReserved;
    public bool IsBelowReorderLevel => Available <= ReorderLevel;

    /// <summary>Reserves stock. Returns false (and changes nothing) if not enough is available.</summary>
    public bool TryReserve(int quantity)
    {
        if (quantity <= 0) throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be positive.");
        if (quantity > Available) return false;

        QuantityReserved += quantity;
        return true;
    }

    public void ReleaseReservation(int quantity)
    {
        if (quantity <= 0) throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be positive.");
        QuantityReserved = Math.Max(0, QuantityReserved - quantity);
    }

    public void ConfirmDispatch(int quantity)
    {
        if (quantity <= 0 || quantity > QuantityReserved)
            throw new DomainException("Cannot dispatch more than is reserved.");

        QuantityReserved -= quantity;
        QuantityOnHand -= quantity;
    }

    public void Replenish(int quantity)
    {
        if (quantity <= 0) throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be positive.");
        QuantityOnHand += quantity;
    }
}

public class ResourceAllocation : Entity
{
    protected ResourceAllocation() { }

    public ResourceAllocation(Guid requestId, Guid inventoryId, int quantity, Guid allocatedByUserId)
    {
        if (quantity <= 0) throw new DomainException("Quantity must be positive.");

        RequestId = requestId;
        InventoryId = inventoryId;
        Quantity = quantity;
        AllocatedByUserId = allocatedByUserId;
    }

    public Guid RequestId { get; private set; }
    public Guid InventoryId { get; private set; }
    public int Quantity { get; private set; }
    public AllocationStatus Status { get; private set; } = AllocationStatus.Reserved;
    public Guid AllocatedByUserId { get; private set; }
    public DateTime? DispatchedAtUtc { get; private set; }
    public DateTime? DeliveredAtUtc { get; private set; }

    public void MarkDispatched()
    {
        if (Status != AllocationStatus.Reserved)
            throw new DomainException("Only a reserved allocation can be dispatched.");
        Status = AllocationStatus.Dispatched;
        DispatchedAtUtc = DateTime.UtcNow;
    }

    public void MarkDelivered()
    {
        if (Status != AllocationStatus.Dispatched)
            throw new DomainException("Only a dispatched allocation can be delivered.");
        Status = AllocationStatus.Delivered;
        DeliveredAtUtc = DateTime.UtcNow;
    }

    public void Cancel()
    {
        if (Status != AllocationStatus.Reserved)
            throw new DomainException("Only a reserved allocation can be cancelled.");
        Status = AllocationStatus.Cancelled;
    }
}
