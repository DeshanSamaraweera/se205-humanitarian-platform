namespace HumanitarianPlatform.Domain.Security;

public static class RoleNames
{
    public const string AffectedPerson = "AffectedPerson";
    public const string EmergencyCoordinator = "EmergencyCoordinator";
    public const string CaseManager = "CaseManager";
    public const string LogisticsManager = "LogisticsManager";
    public const string ShelterAdministrator = "ShelterAdministrator";
    public const string VolunteerCoordinator = "VolunteerCoordinator";
    public const string DonorOfficer = "DonorOfficer";
    public const string PartnerOfficer = "PartnerOfficer";
    public const string SystemAdministrator = "SystemAdministrator";

    public static readonly string[] All =
    {
        AffectedPerson, EmergencyCoordinator, CaseManager, LogisticsManager, ShelterAdministrator,
        VolunteerCoordinator, DonorOfficer, PartnerOfficer, SystemAdministrator
    };
}

/// <summary>Permissions become JWT claims and ASP.NET Core authorisation policies (see Program.cs).</summary>
public static class Permissions
{
    public const string RequestsCreate = "requests.create";
    public const string RequestsReview = "requests.review";
    public const string AiDecide = "ai.decide";
    /// <summary>Only roles holding this may decide critical-urgency AI recommendations.</summary>
    public const string AiDecideCritical = "ai.decide.critical";
    public const string ResourcesManage = "resources.manage";
    public const string ResourcesAllocate = "resources.allocate";
    public const string SheltersManage = "shelters.manage";
    public const string VolunteersManage = "volunteers.manage";
    public const string DonationsManage = "donations.manage";
    public const string ReportsView = "reports.view";
    public const string AuditRead = "audit.read";
    public const string UsersManage = "users.manage";
    public const string CrisesManage = "crises.manage";

    // Declared before ByRole on purpose: static initialisers run in textual order.
    public static readonly string[] All =
    {
        RequestsCreate, RequestsReview, AiDecide, AiDecideCritical, ResourcesManage, ResourcesAllocate,
        SheltersManage, VolunteersManage, DonationsManage, ReportsView, AuditRead, UsersManage, CrisesManage
    };

    public static readonly IReadOnlyDictionary<string, string[]> ByRole = new Dictionary<string, string[]>
    {
        [RoleNames.AffectedPerson]       = new[] { RequestsCreate },
        [RoleNames.EmergencyCoordinator] = new[] { RequestsReview, AiDecide, AiDecideCritical, ResourcesAllocate, ReportsView, AuditRead, CrisesManage },
        [RoleNames.CaseManager]          = new[] { RequestsReview, AiDecide, ReportsView },
        [RoleNames.LogisticsManager]     = new[] { ResourcesManage, ResourcesAllocate, ReportsView },
        [RoleNames.ShelterAdministrator] = new[] { SheltersManage, ReportsView },
        [RoleNames.VolunteerCoordinator] = new[] { VolunteersManage, ReportsView },
        [RoleNames.DonorOfficer]         = new[] { DonationsManage, ReportsView },
        [RoleNames.PartnerOfficer]       = new[] { ResourcesManage, ReportsView },
        [RoleNames.SystemAdministrator]  = All,
    };
}
