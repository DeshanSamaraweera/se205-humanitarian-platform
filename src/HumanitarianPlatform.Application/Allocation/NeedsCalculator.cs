using HumanitarianPlatform.Domain;

namespace HumanitarianPlatform.Application.Allocation;

/// <summary>
/// Planning assumptions that turn a request into a quantity of stock. They are deliberately simple and written
/// down here so they can be reviewed and changed in one place.
/// </summary>
public static class NeedsCalculator
{
    public static ResourceNeed? For(RequestCategory category, int people) => category switch
    {
        RequestCategory.Food => new ResourceNeed(ResourceCategory.Food, "Food packs", people, "pack", "1 pack per person"),
        RequestCategory.Water => new ResourceNeed(ResourceCategory.Water, "Drinking water", people * 3, "litre", "3 litres per person"),
        RequestCategory.Medicine => new ResourceNeed(ResourceCategory.Medicine, "Medical kits", (people + 3) / 4, "kit", "1 kit for every 4 people"),
        RequestCategory.Transport => new ResourceNeed(ResourceCategory.Vehicle, "Vehicle", 1, "vehicle", "one vehicle per request"),
        RequestCategory.Accessibility => new ResourceNeed(ResourceCategory.Vehicle, "Vehicle", 1, "vehicle", "1 vehicle for mobility support"),
        _ => null // Shelter is a placement, and Other has no stock rule
    };
}
