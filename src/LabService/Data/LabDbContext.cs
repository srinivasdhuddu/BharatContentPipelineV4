using LabService.Models;
using Microsoft.EntityFrameworkCore;

namespace LabService.Data;

/// <summary>
/// Isolated DbContext for LabService — writes its own tables under the <c>lab</c>
/// schema inside the shared <c>BharatPipelineV3</c> database. Orchestrator owns
/// the <c>dbo</c> schema; LabService never writes there (it queries via raw SQL
/// when it needs read-only cross-service views).
/// </summary>
public class LabDbContext : DbContext
{
    public LabDbContext(DbContextOptions<LabDbContext> opts) : base(opts) { }

    public DbSet<AssetMetadataEntity> AssetMetadata => Set<AssetMetadataEntity>();
    public DbSet<SceneEditEntity>     SceneEdits    => Set<SceneEditEntity>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        b.HasDefaultSchema("lab");

        b.Entity<AssetMetadataEntity>(e =>
        {
            e.HasIndex(x => x.RelativePath).IsUnique();
            e.HasIndex(x => x.AssetKind);
            e.HasIndex(x => new { x.JobId, x.Language });
        });

        b.Entity<SceneEditEntity>(e =>
        {
            e.HasIndex(x => new { x.JobId, x.Language, x.SceneNumber, x.Version });
        });
    }
}
