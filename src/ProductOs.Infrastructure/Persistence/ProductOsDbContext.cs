using System.Linq.Expressions;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using ProductOs.Application.Abstractions;
using ProductOs.Domain.Common;
using ProductOs.Domain.Entities;

namespace ProductOs.Infrastructure.Persistence;

/// <summary>
/// EF Core context for the whole modular monolith (§6). Applies a global soft-delete filter,
/// scopes every <see cref="IWorkspaceScoped"/> entity to the active workspace, and stores enums as
/// strings so the database stays human-readable and resilient to enum reordering. Audit stamping +
/// change events are handled by <c>AuditInterceptor</c>.
/// </summary>
public class ProductOsDbContext(DbContextOptions<ProductOsDbContext> options, IWorkspaceContext workspace)
    : DbContext(options)
{
    private readonly IWorkspaceContext _workspace = workspace;

    /// <summary>
    /// The active workspace filter value, read live per query. Exposing it as an instance member
    /// (rather than baking a captured constant into the model) is what lets EF re-evaluate the
    /// workspace query filter for each request without rebuilding the cached model.
    /// </summary>
    private Guid? ActiveWorkspaceFilter => _workspace.ActiveWorkspaceId;

    // Workspaces — the top-level container (global; not itself workspace-scoped)
    public DbSet<Workspace> Workspaces => Set<Workspace>();

    // People
    public DbSet<Person> People => Set<Person>();
    public DbSet<Team> Teams => Set<Team>();
    public DbSet<TeamMember> TeamMembers => Set<TeamMember>();

    // Layer 1 — Strategic foundation
    public DbSet<Principle> Principles => Set<Principle>();
    public DbSet<Objective> Objectives => Set<Objective>();
    public DbSet<KeyResult> KeyResults => Set<KeyResult>();
    public DbSet<MarketFitStep> MarketFitSteps => Set<MarketFitStep>();

    // Narrative documents
    public DbSet<NarrativeDoc> NarrativeDocs => Set<NarrativeDoc>();
    public DbSet<NarrativeDocVersion> NarrativeDocVersions => Set<NarrativeDocVersion>();

    // Layer 2 — Discovery
    public DbSet<OpportunityAssessment> Opportunities => Set<OpportunityAssessment>();
    public DbSet<Prototype> Prototypes => Set<Prototype>();
    public DbSet<ReferenceCustomer> ReferenceCustomers => Set<ReferenceCustomer>();
    public DbSet<BacklogItem> BacklogItems => Set<BacklogItem>();

    // Layer 3 — Delivery
    public DbSet<Commitment> Commitments => Set<Commitment>();
    public DbSet<RoadmapItem> RoadmapItems => Set<RoadmapItem>();
    public DbSet<StoryMap> StoryMaps => Set<StoryMap>();
    public DbSet<StoryActivity> StoryActivities => Set<StoryActivity>();
    public DbSet<StoryStep> StorySteps => Set<StoryStep>();
    public DbSet<DoDCriterion> DoDCriteria => Set<DoDCriterion>();
    public DbSet<SourceOfTruthEntry> SourceOfTruth => Set<SourceOfTruthEntry>();

    // Layer 4 — Governance
    public DbSet<Stakeholder> Stakeholders => Set<Stakeholder>();
    public DbSet<Decision> Decisions => Set<Decision>();
    public DbSet<Adr> Adrs => Set<Adr>();
    public DbSet<Component> Components => Set<Component>();
    public DbSet<OwnershipAssignment> Ownership => Set<OwnershipAssignment>();
    public DbSet<DocLink> DocLinks => Set<DocLink>();
    public DbSet<Lesson> Lessons => Set<Lesson>();

    // Cross-cutting
    public DbSet<Tag> Tags => Set<Tag>();
    public DbSet<TaggedItem> TaggedItems => Set<TaggedItem>();
    public DbSet<Link> Links => Set<Link>();
    public DbSet<Comment> Comments => Set<Comment>();
    public DbSet<Attachment> Attachments => Set<Attachment>();
    public DbSet<ChangeEvent> ChangeEvents => Set<ChangeEvent>();
    public DbSet<Review> Reviews => Set<Review>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            var clr = entityType.ClrType;

            // Workspace-scoped entities get a combined soft-delete + active-workspace filter;
            // every other BaseEntity gets the plain soft-delete filter.
            if (typeof(IWorkspaceScoped).IsAssignableFrom(clr) && typeof(BaseEntity).IsAssignableFrom(clr))
            {
                ApplyWorkspaceFilterMethod
                    .MakeGenericMethod(clr)
                    .Invoke(this, [modelBuilder]);
            }
            else if (typeof(BaseEntity).IsAssignableFrom(clr))
            {
                var param = Expression.Parameter(clr, "e");
                var body = Expression.Not(Expression.Property(param, nameof(BaseEntity.IsDeleted)));
                modelBuilder.Entity(clr).HasQueryFilter(Expression.Lambda(body, param));
            }

            // Store enums as strings for readability.
            foreach (var prop in entityType.GetProperties())
            {
                var propClr = Nullable.GetUnderlyingType(prop.ClrType) ?? prop.ClrType;
                if (propClr.IsEnum)
                    modelBuilder.Entity(clr).Property(prop.Name).HasConversion<string>().HasMaxLength(40);
            }
        }

        // Helpful indexes for the hottest lookups.
        modelBuilder.Entity<Link>().HasIndex(l => new { l.FromType, l.FromId });
        modelBuilder.Entity<Link>().HasIndex(l => new { l.ToType, l.ToId });
        modelBuilder.Entity<ChangeEvent>().HasIndex(c => new { c.EntityType, c.EntityId });
        modelBuilder.Entity<Comment>().HasIndex(c => new { c.EntityType, c.EntityId });
        modelBuilder.Entity<Person>().HasIndex(p => p.Email);

        ApplySqliteCompatibility(modelBuilder);
    }

    private static readonly MethodInfo ApplyWorkspaceFilterMethod =
        typeof(ProductOsDbContext).GetMethod(nameof(ApplyWorkspaceFilter),
            BindingFlags.Instance | BindingFlags.NonPublic)!;

    /// <summary>
    /// Combined soft-delete + active-workspace query filter. When no workspace is active
    /// (<see cref="ActiveWorkspaceFilter"/> is null) the workspace predicate is short-circuited, so
    /// global/admin/seed/test paths see every workspace's rows. Uses the instance-member pattern so
    /// EF re-evaluates <see cref="ActiveWorkspaceFilter"/> per query instead of caching a constant.
    /// </summary>
    private void ApplyWorkspaceFilter<T>(ModelBuilder modelBuilder) where T : BaseEntity, IWorkspaceScoped =>
        modelBuilder.Entity<T>().HasQueryFilter(
            e => !e.IsDeleted && (ActiveWorkspaceFilter == null || e.WorkspaceId == ActiveWorkspaceFilter));

    /// <summary>
    /// The SQLite provider (used only by the integration-test harness) can't translate
    /// <see cref="DateTimeOffset"/> in ORDER BY / comparison clauses, so we store those values as a
    /// sortable binary <c>long</c> when running on SQLite. This is a no-op under Npgsql, so
    /// production Postgres keeps native <c>timestamptz</c> storage and human-readable timestamps.
    /// </summary>
    private void ApplySqliteCompatibility(ModelBuilder modelBuilder)
    {
        if (Database.ProviderName != "Microsoft.EntityFrameworkCore.Sqlite")
            return;

        var converter = new DateTimeOffsetToBinaryConverter();
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            foreach (var prop in entityType.GetProperties())
                if (prop.ClrType == typeof(DateTimeOffset) || prop.ClrType == typeof(DateTimeOffset?))
                    prop.SetValueConverter(converter);
    }
}
