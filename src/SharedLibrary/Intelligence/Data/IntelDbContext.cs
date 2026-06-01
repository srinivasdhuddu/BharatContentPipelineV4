// INTEL.6 — IntelDbContext (design-time-only until AI.x).
//
// Every INTEL entity (5 gaps × 1-2 tables) lives in this context.  Locked
// schema name: `intel`.  Owned by IntelligenceService when that service
// spawns at AI.0 — at which point the EntityTypeConfiguration moves into
// `IntelligenceService/Data/IntelDbContext.cs` and the file in this folder
// is deleted.  Single-writer rule (ADR-0010) is preserved by the move.
//
// Exception logged in `docs/runbooks/single-writer-exceptions.md`.

using Microsoft.EntityFrameworkCore;
using SharedLibrary.Intelligence.Decisions;
using SharedLibrary.Intelligence.Feedback;
using SharedLibrary.Intelligence.Identity;
using SharedLibrary.Intelligence.Planning;
using SharedLibrary.Intelligence.Priority;

namespace SharedLibrary.Intelligence.Data;

public sealed class IntelDbContext(DbContextOptions<IntelDbContext> options) : DbContext(options)
{
    public const string SchemaName = "intel";

    public DbSet<CharacterIdentityEntity> CharacterIdentities => Set<CharacterIdentityEntity>();
    public DbSet<IdentityValidationEntity> IdentityValidationResults => Set<IdentityValidationEntity>();
    public DbSet<SceneRenderPlanEntity> SceneRenderPlans => Set<SceneRenderPlanEntity>();
    public DbSet<DecisionTrainingExampleEntity> DecisionTrainingExamples => Set<DecisionTrainingExampleEntity>();
    public DbSet<DecisionPredictionEntity> DecisionPredictions => Set<DecisionPredictionEntity>();
    public DbSet<LabFeedbackEventEntity> LabFeedbackEvents => Set<LabFeedbackEventEntity>();
    public DbSet<AssetPriorityNodeEntity> AssetPriorityNodes => Set<AssetPriorityNodeEntity>();
    public DbSet<AssetReadinessEntryEntity> AssetReadinessEntries => Set<AssetReadinessEntryEntity>();

    protected override void OnModelCreating(ModelBuilder mb)
    {
        mb.HasDefaultSchema(SchemaName);

        mb.Entity<CharacterIdentityEntity>(b =>
        {
            b.HasKey(e => e.Id);
            b.HasIndex(e => e.CharacterName).IsUnique();
            b.Property(e => e.CharacterName).HasMaxLength(200).IsRequired();
            b.Property(e => e.CostumeProfile).HasMaxLength(2000).IsRequired();
            b.Property(e => e.StyleHash).HasMaxLength(80).IsRequired();
            b.Property(e => e.FaceEmbeddingJson).IsRequired();
            b.Property(e => e.BodyProportionsJson).IsRequired();
        });

        mb.Entity<IdentityValidationEntity>(b =>
        {
            b.HasKey(e => e.Id);
            b.HasIndex(e => new { e.AnchorId, e.EvaluatedAtUtc });
            b.Property(e => e.Verdict).HasConversion<string>().HasMaxLength(40);
        });

        mb.Entity<SceneRenderPlanEntity>(b =>
        {
            b.HasKey(e => e.Id);
            b.HasIndex(e => new { e.JobId, e.SceneNumber }).IsUnique();
            b.Property(e => e.ChosenMode).HasConversion<string>().HasMaxLength(40);
            b.Property(e => e.RationaleJson).IsRequired();
        });

        mb.Entity<DecisionTrainingExampleEntity>(b =>
        {
            b.HasKey(e => e.Id);
            b.HasIndex(e => new { e.Head, e.JobId, e.SceneNumber });
            b.Property(e => e.Head).HasConversion<string>().HasMaxLength(40);
            b.Property(e => e.FeaturesJson).IsRequired();
            b.Property(e => e.Source).HasMaxLength(120).IsRequired();
        });

        mb.Entity<DecisionPredictionEntity>(b =>
        {
            b.HasKey(e => e.Id);
            b.HasIndex(e => new { e.Head, e.JobId, e.PredictedAtUtc });
            b.Property(e => e.Head).HasConversion<string>().HasMaxLength(40);
            b.Property(e => e.Source).HasMaxLength(120).IsRequired();
        });

        mb.Entity<LabFeedbackEventEntity>(b =>
        {
            b.HasKey(e => e.Id);
            b.HasIndex(e => new { e.JobId, e.CapturedAtUtc });
            b.Property(e => e.Kind).HasConversion<string>().HasMaxLength(40);
            b.Property(e => e.PayloadJson).IsRequired();
            b.Property(e => e.AuthorPrincipal).HasMaxLength(200).IsRequired();
        });

        mb.Entity<AssetPriorityNodeEntity>(b =>
        {
            b.HasKey(e => e.Id);
            b.HasIndex(e => new { e.JobId, e.AssetKey }).IsUnique();
            b.Property(e => e.Tier).HasConversion<string>().HasMaxLength(20);
            b.Property(e => e.AssetKey).HasMaxLength(200).IsRequired();
            b.Property(e => e.DependsOnJson).IsRequired();
        });

        mb.Entity<AssetReadinessEntryEntity>(b =>
        {
            b.HasKey(e => e.Id);
            b.HasIndex(e => new { e.JobId, e.AssetKey });
            b.Property(e => e.Tier).HasConversion<string>().HasMaxLength(20);
            b.Property(e => e.AssetKey).HasMaxLength(200).IsRequired();
        });
    }
}
