using System;
using Microsoft.EntityFrameworkCore;

namespace SharedLibrary.Data.Placeholders;

// =============================================================================
//  DATA.4 placeholder — AiDbContext
//
//  ⚠️  Provisional location.  Relocates to
//      src/AssetIntelligenceService/Data/AiDbContext.cs at AI.0.
//      Per ADR-0001 + ADR-0010 a service's DbContext lives inside its
//      owning project — but AssetIntelligenceService doesn't exist yet.
//      Holding the model here so DATA.10 (single-owner schema test) has a
//      target to validate, and so the schema map (docs/data-model.md §1) is
//      not just prose.
//
//  Schema:  ai
//  Tables:  ai.AssetManifests
//           ai.AssetResolutions
//           ai.AssetRegistry
//           ai.GenerationStats
// =============================================================================

public sealed class AiDbContext : DbContext
{
    public AiDbContext(DbContextOptions<AiDbContext> options) : base(options) { }

    public DbSet<AssetManifestEntity>   AssetManifests   => Set<AssetManifestEntity>();
    public DbSet<AssetResolutionEntity> AssetResolutions => Set<AssetResolutionEntity>();
    public DbSet<AssetRegistryEntity>   AssetRegistry    => Set<AssetRegistryEntity>();
    public DbSet<GenerationStatEntity>  GenerationStats  => Set<GenerationStatEntity>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.HasDefaultSchema("ai");

        b.Entity<AssetManifestEntity>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.JobId);
            e.Property(x => x.PlanJson).HasColumnType("nvarchar(max)");
        });

        b.Entity<AssetResolutionEntity>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.JobId, x.AssetKey });
            e.Property(x => x.AssetKey).HasMaxLength(256).IsRequired();
            e.Property(x => x.ResolutionStrategy).HasMaxLength(32).IsRequired();
        });

        b.Entity<AssetRegistryEntity>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.CanonicalName).IsUnique();
            e.Property(x => x.CanonicalName).HasMaxLength(256).IsRequired();
            e.Property(x => x.AssetKind).HasMaxLength(32).IsRequired();
        });

        b.Entity<GenerationStatEntity>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.JobId, x.AssetKind });
        });
    }
}

public sealed class AssetManifestEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid JobId { get; set; }
    public string PlanJson { get; set; } = "{}";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class AssetResolutionEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid JobId { get; set; }
    public string AssetKey { get; set; } = string.Empty;
    public string ResolutionStrategy { get; set; } = "Reuse"; // Reuse | TuneExisting | GenerateNew
    public Guid? RegistryId { get; set; }
    public double? ClipScore { get; set; }
    public DateTime ResolvedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class AssetRegistryEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string CanonicalName { get; set; } = string.Empty;
    public string AssetKind { get; set; } = string.Empty;
    public int LatestVersion { get; set; } = 1;
    public string? GlobalPath { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class GenerationStatEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid JobId { get; set; }
    public string AssetKind { get; set; } = string.Empty;
    public int Attempts { get; set; }
    public int Successes { get; set; }
    public double? AverageLatencySeconds { get; set; }
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}
