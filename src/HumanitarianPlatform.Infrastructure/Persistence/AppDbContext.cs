using HumanitarianPlatform.Domain;
using HumanitarianPlatform.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace HumanitarianPlatform.Infrastructure.Persistence;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Organisation> Organisations => Set<Organisation>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<CrisisEvent> CrisisEvents => Set<CrisisEvent>();
    public DbSet<OperationalArea> OperationalAreas => Set<OperationalArea>();
    public DbSet<AssistanceRequest> AssistanceRequests => Set<AssistanceRequest>();
    public DbSet<RequestHistory> RequestHistories => Set<RequestHistory>();
    public DbSet<AiRecommendation> AiRecommendations => Set<AiRecommendation>();
    public DbSet<HumanDecision> HumanDecisions => Set<HumanDecision>();
    public DbSet<Shelter> Shelters => Set<Shelter>();
    public DbSet<ShelterAllocation> ShelterAllocations => Set<ShelterAllocation>();
    public DbSet<ResourceType> ResourceTypes => Set<ResourceType>();
    public DbSet<ResourceInventory> ResourceInventories => Set<ResourceInventory>();
    public DbSet<ResourceAllocation> ResourceAllocations => Set<ResourceAllocation>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();
    public DbSet<Volunteer> Volunteers => Set<Volunteer>();
    public DbSet<VolunteerTask> VolunteerTasks => Set<VolunteerTask>();
    public DbSet<Donor> Donors => Set<Donor>();
    public DbSet<Campaign> Campaigns => Set<Campaign>();
    public DbSet<Donation> Donations => Set<Donation>();
    public DbSet<Expenditure> Expenditures => Set<Expenditure>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        // Identity / RBAC
        b.Entity<UserRole>().HasKey(x => new { x.UserId, x.RoleId });
        b.Entity<RolePermission>().HasKey(x => new { x.RoleId, x.PermissionId });
        b.Entity<User>(e =>
        {
            e.Property(x => x.Email).HasMaxLength(256);
            e.HasIndex(x => x.Email).IsUnique();
            e.HasOne(x => x.Organisation).WithMany().HasForeignKey(x => x.OrganisationId);
        });
        b.Entity<Role>(e => { e.Property(x => x.Name).HasMaxLength(100); e.HasIndex(x => x.Name).IsUnique(); });
        b.Entity<Permission>(e => { e.Property(x => x.Name).HasMaxLength(100); e.HasIndex(x => x.Name).IsUnique(); });

        // Crisis
        b.Entity<CrisisEvent>().HasMany(x => x.Areas).WithOne().HasForeignKey(a => a.CrisisEventId);

        // Requests
        b.Entity<AssistanceRequest>(e =>
        {
            e.Property(x => x.RowVersion).IsRowVersion();
            e.Property(x => x.Description).HasMaxLength(4000);
            e.HasIndex(x => new { x.CrisisEventId, x.Status });
            e.HasOne<CrisisEvent>().WithMany().HasForeignKey(x => x.CrisisEventId);
            e.HasOne<OperationalArea>().WithMany().HasForeignKey(x => x.OperationalAreaId);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.RequesterUserId);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.AssignedToUserId);
            e.HasOne<AssistanceRequest>().WithMany().HasForeignKey(x => x.DuplicateOfRequestId);
            e.HasMany(x => x.History).WithOne().HasForeignKey(h => h.RequestId);
        });

        // AI governance: every recommendation and every human decision is kept
        b.Entity<AiRecommendation>(e =>
        {
            e.Property(x => x.Confidence).HasPrecision(4, 3);
            e.HasOne<AssistanceRequest>().WithMany().HasForeignKey(x => x.RequestId);
            e.HasMany(x => x.Decisions).WithOne().HasForeignKey(d => d.RecommendationId);
        });
        b.Entity<HumanDecision>().HasOne<User>().WithMany().HasForeignKey(x => x.DecidedByUserId);

        // Shelters
        b.Entity<Shelter>(e =>
        {
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne<Organisation>().WithMany().HasForeignKey(x => x.OrganisationId);
            e.HasOne<CrisisEvent>().WithMany().HasForeignKey(x => x.CrisisEventId);
        });
        b.Entity<ShelterAllocation>(e =>
        {
            e.HasOne<Shelter>().WithMany().HasForeignKey(x => x.ShelterId);
            e.HasOne<AssistanceRequest>().WithMany().HasForeignKey(x => x.RequestId);
        });

        // Resources
        b.Entity<ResourceInventory>(e =>
        {
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne<Organisation>().WithMany().HasForeignKey(x => x.OrganisationId);
            e.HasOne<ResourceType>().WithMany().HasForeignKey(x => x.ResourceTypeId);
        });
        b.Entity<ResourceAllocation>(e =>
        {
            e.HasOne<AssistanceRequest>().WithMany().HasForeignKey(x => x.RequestId);
            e.HasOne<ResourceInventory>().WithMany().HasForeignKey(x => x.InventoryId);
        });

        // Messaging: the unique DedupKey is what prevents duplicate notifications
        b.Entity<Notification>(e =>
        {
            e.Property(x => x.DedupKey).HasMaxLength(200);
            e.HasIndex(x => x.DedupKey).IsUnique();
            e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
        });
        b.Entity<OutboxMessage>().HasIndex(x => new { x.ProcessedAtUtc, x.NextAttemptAtUtc });

        // Volunteers
        b.Entity<Volunteer>(e =>
        {
            e.Property(x => x.FullName).HasMaxLength(120);
            e.Property(x => x.Email).HasMaxLength(256);
            e.Property(x => x.Phone).HasMaxLength(40);
            e.HasOne<Organisation>().WithMany().HasForeignKey(x => x.OrganisationId);
        });
        b.Entity<VolunteerTask>(e =>
        {
            e.Property(x => x.RowVersion).IsRowVersion();
            e.Property(x => x.Title).HasMaxLength(150);
            e.Property(x => x.Description).HasMaxLength(2000);
            e.Property(x => x.ResponseNote).HasMaxLength(500);
            e.Property(x => x.CompletionNotes).HasMaxLength(1000);
            e.Property(x => x.HoursWorked).HasPrecision(6, 2);
            e.HasIndex(x => x.Status);
            e.HasOne<Volunteer>().WithMany().HasForeignKey(x => x.AssignedVolunteerId);
        });

        // Donations
        b.Entity<Donor>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(120);
            e.Property(x => x.Email).HasMaxLength(256);
            e.HasIndex(x => x.Email);
        });
        b.Entity<Campaign>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(150);
            e.Property(x => x.Description).HasMaxLength(2000);
            e.Property(x => x.GoalAmount).HasPrecision(18, 2);
        });
        b.Entity<Donation>(e =>
        {
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.MaterialDescription).HasMaxLength(300);
            e.Property(x => x.FlagReason).HasMaxLength(500);
            e.Property(x => x.ReviewNote).HasMaxLength(500);
            e.HasIndex(x => new { x.DonorId, x.ReceivedAtUtc });
            e.HasIndex(x => x.Status);
            e.HasOne<Donor>().WithMany().HasForeignKey(x => x.DonorId);
            e.HasOne<Campaign>().WithMany().HasForeignKey(x => x.CampaignId);
        });
        b.Entity<Expenditure>(e =>
        {
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.Description).HasMaxLength(300);
            e.HasOne<Campaign>().WithMany().HasForeignKey(x => x.CampaignId);
        });

        // Audit
        b.Entity<AuditEvent>(e =>
        {
            e.Property(x => x.EntityType).HasMaxLength(100);
            e.Property(x => x.EntityId).HasMaxLength(100);
            e.HasIndex(x => new { x.EntityType, x.EntityId });
            e.HasIndex(x => x.OccurredAtUtc);
        });

        // Ids are generated by the application (Guid.NewGuid). Telling EF so makes it insert new children
        // added to a tracked parent (e.g. request.History.Add(...)) instead of trying to update them.
        foreach (var type in b.Model.GetEntityTypes().Where(t => typeof(Entity).IsAssignableFrom(t.ClrType)).ToList())
            b.Entity(type.ClrType).Property(nameof(Entity.Id)).ValueGeneratedNever();

        // No cascading deletes: requests, decisions and audit data are never removed implicitly.
        foreach (var fk in b.Model.GetEntityTypes().SelectMany(t => t.GetForeignKeys()))
            fk.DeleteBehavior = DeleteBehavior.Restrict;
    }
}
