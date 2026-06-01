// RQ.8 — DbContext for the durable render queue (schema `rq`).
// Used via AddDbContextFactory so that the singleton EfRenderJobStore +
// SqlRenderReadinessGate can spin a fresh context per call without scope drama.
using Microsoft.EntityFrameworkCore;

namespace CinematicRenderService.Data;

public sealed class RqDbContext : DbContext
{
    public const string SchemaName = "rq";

    public RqDbContext(DbContextOptions<RqDbContext> options) : base(options) { }

    public DbSet<RenderJobRow> RenderJobs => Set<RenderJobRow>();
    public DbSet<RenderJobOutcomeRow> RenderJobOutcomes => Set<RenderJobOutcomeRow>();
    public DbSet<RenderBatchOutboxRow> RenderBatchOutbox => Set<RenderBatchOutboxRow>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.HasDefaultSchema(SchemaName);

        b.Entity<RenderJobRow>(e =>
        {
            e.ToTable("RenderJobs", SchemaName);
            e.HasIndex(x => x.Key).IsUnique();          // idempotency by canonical key
            e.HasIndex(x => x.BatchId);                  // hot path: GetOutcomesForBatchAsync sister
            e.HasIndex(x => new { x.JobId, x.Language });
        });

        b.Entity<RenderJobOutcomeRow>(e =>
        {
            e.ToTable("RenderJobOutcomes", SchemaName);
            e.HasIndex(x => x.BatchId);                  // hot path: gate's resolved-count query
            e.HasIndex(x => x.RenderJobId);
            e.HasIndex(x => x.JobId);
        });

        b.Entity<RenderBatchOutboxRow>(e =>
        {
            e.ToTable("RenderBatchOutbox", SchemaName);
            e.HasIndex(x => x.JobId);
            e.HasIndex(x => x.Fired);                    // hot path: operator dashboards filter unfired
        });
    }
}
