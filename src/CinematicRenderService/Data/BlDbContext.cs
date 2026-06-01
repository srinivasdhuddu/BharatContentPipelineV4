// BL.10 — DbContext for the durable Blender-job audit (schema `bl`).
// Sister of RqDbContext.  Used via AddDbContextFactory so the singleton
// EfBlenderJobAuditStore can spin a fresh DbContext per call without
// scope-coupling to the BackgroundService.
using Microsoft.EntityFrameworkCore;

namespace CinematicRenderService.Data;

public sealed class BlDbContext : DbContext
{
    public const string SchemaName = "bl";

    public BlDbContext(DbContextOptions<BlDbContext> options) : base(options) { }

    public DbSet<BlenderJobRow> BlenderJobs => Set<BlenderJobRow>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.HasDefaultSchema(SchemaName);

        b.Entity<BlenderJobRow>(e =>
        {
            e.ToTable("BlenderJobs", SchemaName);

            // Compound business key — uniqueness on (JobId, SceneNumber) so a
            // duplicate Submit on the same scene throws cleanly at the DB layer
            // rather than racing through the registry.  SceneNumber NULL is a
            // valid distinct value (job-level submission with no scene split).
            e.HasIndex(x => new { x.JobId, x.SceneNumber }).IsUnique();

            // Hot path: recovery hosted service polls Pending rows on startup.
            e.HasIndex(x => x.Status);
        });
    }
}
