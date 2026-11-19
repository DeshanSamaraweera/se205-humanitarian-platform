namespace HumanitarianPlatform.Domain;

public enum OrganisationType { Government, Ngo, Donor, Medical, Logistics, Other }
public enum CrisisType { Flood, Landslide, Earthquake, Storm, DiseaseOutbreak, Displacement, Other }
public enum CrisisStatus { Planned, Active, Stabilising, Closed }
public enum RequestCategory { Food, Water, Medicine, Shelter, Transport, Accessibility, Other }
public enum UrgencyLevel { Low = 1, Medium = 2, High = 3, Critical = 4 }
public enum RequestStatus { Submitted, AwaitingReview, Approved, Assigned, InProgress, Fulfilled, Closed, Rejected, MergedDuplicate }
public enum RecommendationKind { Classification, Priority, Duplicate, ResourceMatch, ShelterMatch, VolunteerMatch, Anomaly }
public enum DecisionAction { Approved, Modified, Rejected, Deferred }
public enum ResourceCategory { Food, Water, Medicine, Vehicle, Personnel, Other }
public enum AllocationStatus { Reserved, Dispatched, Delivered, Cancelled }
public enum NotificationChannel { Email, Sms, Push, InApp }
public enum NotificationStatus { Pending, Sent, Failed, Skipped }

[Flags]
public enum ShelterFacilities
{
    None = 0, Medical = 1, Water = 2, Power = 4, WheelchairAccess = 8, Kitchen = 16, Sanitation = 32
}
