using IntelligenceService.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace IntelligenceService.Data;

/// <summary>
/// Isolated DbContext for IntelligenceService. Owns the <c>intel</c> schema inside
/// the shared <c>BharatPipelineV3</c> database. Single writer per ADR-0010.
/// </summary>
/// <remarks>
/// <para>
/// Schema is created on startup via the raw-SQL <c>BNOS01_Initial.sql</c> migration
/// (matches LabService convention) — this keeps Commit 2 free of <c>dotnet ef</c>
/// tooling dependence while preserving the migration name discipline mandated by
/// master-spec §E ("every Add-Migration is named BNOS{NN}_{Description}").
/// </para>
/// <para>
/// Tests use the InMemory provider, which ignores <c>HasDefaultSchema</c>; the
/// production SQL Server provider honours it.
/// </para>
/// </remarks>
public class IntelDbContext : DbContext
{
    public IntelDbContext(DbContextOptions<IntelDbContext> opts) : base(opts) { }

    public DbSet<NarrativePlanEntity>     NarrativePlans     => Set<NarrativePlanEntity>();
    public DbSet<NarrativeNodeEntity>     NarrativeNodes     => Set<NarrativeNodeEntity>();
    public DbSet<NarrativeEdgeEntity>     NarrativeEdges     => Set<NarrativeEdgeEntity>();
    public DbSet<ScriptSceneEntity>       ScriptScenes       => Set<ScriptSceneEntity>();
    public DbSet<BeatEntity>              Beats              => Set<BeatEntity>();
    public DbSet<CharacterIdentityEntity> CharacterIdentities => Set<CharacterIdentityEntity>();
    public DbSet<ScriptCharacterEntity>   ScriptCharacters   => Set<ScriptCharacterEntity>();
    public DbSet<NarrativeMutationEntity> NarrativeMutations => Set<NarrativeMutationEntity>();
    public DbSet<AuditTrailEntryEntity>   AuditTrailEntries  => Set<AuditTrailEntryEntity>();

    // BNOS Commit 7b — full intel schema (ADR-0010 single-writer).
    public DbSet<ShotEntity>                      Shots                      => Set<ShotEntity>();
    public DbSet<ConversationGraphEntity>         ConversationGraphs         => Set<ConversationGraphEntity>();
    public DbSet<AssetPriorityNodeEntity>         AssetPriorityNodes         => Set<AssetPriorityNodeEntity>();
    public DbSet<AssetReadinessScheduleEntity>    AssetReadinessSchedules    => Set<AssetReadinessScheduleEntity>();
    public DbSet<LabFeedbackEventEntity>          LabFeedbackEvents          => Set<LabFeedbackEventEntity>();
    public DbSet<DecisionTrainingExampleEntity>   DecisionTrainingExamples   => Set<DecisionTrainingExampleEntity>();
    public DbSet<DecisionPredictionEntity>        DecisionPredictions        => Set<DecisionPredictionEntity>();
    public DbSet<SceneRenderPlanEntity>           SceneRenderPlans           => Set<SceneRenderPlanEntity>();

    // BNOS Commit 8b — objective post-render scores (BNOS03).
    public DbSet<MeasuredArtifactScoreEntity>     MeasuredArtifactScores     => Set<MeasuredArtifactScoreEntity>();

    // BNOS Commit 13 — locked plan-level intent (BNOS04 — closes critic gap G1).
    public DbSet<IntentConstraintsEntity>         IntentConstraints          => Set<IntentConstraintsEntity>();

    // BNOS Commit 14 — audience trajectory traces (BNOS05 — closes critic gap G2).
    public DbSet<AudienceTraceEntity>             AudienceTraces             => Set<AudienceTraceEntity>();

    // BNOS Commit 15 — narrative memory threads (BNOS06 — closes critic gap G3).
    public DbSet<MemoryThreadEntity>              MemoryThreads              => Set<MemoryThreadEntity>();

    // BNOS Commit 16b — causal edges from CausalPropagator (BNOS07 — closes critic gap G4).
    public DbSet<CausalEdgeEntity>                CausalEdges                => Set<CausalEdgeEntity>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        b.HasDefaultSchema("intel");

        b.Entity<NarrativePlanEntity>(e =>
        {
            e.HasIndex(x => x.JobId);
            e.HasIndex(x => x.ContentHash);
            e.Property(x => x.Title).HasMaxLength(300);
            e.Property(x => x.Language).HasMaxLength(50);
            e.Property(x => x.ContentHash).HasMaxLength(128);
        });

        b.Entity<NarrativeNodeEntity>(e =>
        {
            e.HasIndex(x => new { x.NarrativePlanId, x.NodeKey }).IsUnique();
            e.Property(x => x.NodeKey).HasMaxLength(200);
            e.Property(x => x.Emotion).HasMaxLength(80);
            e.Property(x => x.CharactersCsv).HasMaxLength(1000);
        });

        b.Entity<NarrativeEdgeEntity>(e =>
        {
            e.HasIndex(x => new { x.NarrativePlanId, x.FromNodeKey, x.ToNodeKey }).IsUnique();
            e.Property(x => x.FromNodeKey).HasMaxLength(200);
            e.Property(x => x.ToNodeKey).HasMaxLength(200);
            e.Property(x => x.Rule).HasMaxLength(200);
        });

        b.Entity<ScriptSceneEntity>(e =>
        {
            e.HasIndex(x => new { x.NarrativePlanId, x.SceneKey }).IsUnique();
            e.HasIndex(x => new { x.NarrativePlanId, x.OrderInPlan });
            e.Property(x => x.SceneKey).HasMaxLength(200);
            e.Property(x => x.Title).HasMaxLength(300);
            e.Property(x => x.Emotion).HasMaxLength(80);
            e.Property(x => x.CharactersCsv).HasMaxLength(1000);
            e.Property(x => x.NarrativeNodeKey).HasMaxLength(200);
        });

        b.Entity<BeatEntity>(e =>
        {
            e.HasIndex(x => new { x.ScriptSceneId, x.BeatKey }).IsUnique();
            e.HasIndex(x => new { x.ScriptSceneId, x.OrderInScene });
            e.Property(x => x.BeatKey).HasMaxLength(200);
            e.Property(x => x.Emotion).HasMaxLength(80);
            e.Property(x => x.CharactersCsv).HasMaxLength(1000);
            e.Property(x => x.NarrativeNodeKey).HasMaxLength(200);
        });

        b.Entity<CharacterIdentityEntity>(e =>
        {
            e.HasIndex(x => x.CharacterKey).IsUnique();
            e.Property(x => x.CharacterKey).HasMaxLength(200);
            e.Property(x => x.DisplayName).HasMaxLength(300);
            e.Property(x => x.StyleHash).HasMaxLength(128);
        });

        b.Entity<ScriptCharacterEntity>(e =>
        {
            e.HasIndex(x => new { x.NarrativePlanId, x.CharacterKey }).IsUnique();
            e.Property(x => x.CharacterKey).HasMaxLength(200);
        });

        b.Entity<NarrativeMutationEntity>(e =>
        {
            e.HasIndex(x => x.NarrativePlanId);
            e.Property(x => x.TriggeringValidatorLabel).HasMaxLength(200);
            e.Property(x => x.Strategy).HasMaxLength(200);
        });

        b.Entity<AuditTrailEntryEntity>(e =>
        {
            e.HasIndex(x => x.Operation);
            e.HasIndex(x => x.AggregateId);
            e.Property(x => x.Operation).HasMaxLength(200);
            e.Property(x => x.Actor).HasMaxLength(200);
            e.Property(x => x.CorrelationId).HasMaxLength(128);
        });

        // ── BNOS Commit 7b — full intel schema ───────────────────────

        b.Entity<ShotEntity>(e =>
        {
            e.HasIndex(x => new { x.NarrativePlanId, x.ShotKey }).IsUnique();
            e.HasIndex(x => new { x.BeatId, x.OrderInBeat });
            e.Property(x => x.ShotKey).HasMaxLength(200);
            e.Property(x => x.StyleProfileName).HasMaxLength(200);
        });

        b.Entity<ConversationGraphEntity>(e =>
        {
            e.HasIndex(x => new { x.NarrativePlanId, x.GraphKey }).IsUnique();
            e.HasIndex(x => x.BeatId);
            e.Property(x => x.GraphKey).HasMaxLength(200);
        });

        b.Entity<AssetPriorityNodeEntity>(e =>
        {
            e.HasIndex(x => new { x.NarrativePlanId, x.AssetKey }).IsUnique();
            e.HasIndex(x => x.Tier);
            e.Property(x => x.AssetKey).HasMaxLength(300);
        });

        b.Entity<AssetReadinessScheduleEntity>(e =>
        {
            e.HasIndex(x => new { x.NarrativePlanId, x.AssetKey }).IsUnique();
            e.Property(x => x.AssetKey).HasMaxLength(300);
        });

        b.Entity<LabFeedbackEventEntity>(e =>
        {
            e.HasIndex(x => x.JobId);
            e.HasIndex(x => x.ScorerName);
            e.Property(x => x.ScorerName).HasMaxLength(80);
        });

        b.Entity<DecisionTrainingExampleEntity>(e =>
        {
            e.HasIndex(x => x.Source);
            e.Property(x => x.Source).HasMaxLength(80);
        });

        b.Entity<DecisionPredictionEntity>(e =>
        {
            e.HasIndex(x => x.FeatureHash).IsUnique();
            e.Property(x => x.FeatureHash).HasMaxLength(128);
            e.Property(x => x.Prediction).HasMaxLength(500);
        });

        b.Entity<SceneRenderPlanEntity>(e =>
        {
            e.HasIndex(x => new { x.NarrativePlanId, x.SceneKey }).IsUnique();
            e.HasIndex(x => x.PriorityTier);
            e.Property(x => x.SceneKey).HasMaxLength(200);
            e.Property(x => x.RenderEngine).HasMaxLength(80);
        });

        // CharacterIdentities — additive columns (Commit 7b).
        b.Entity<CharacterIdentityEntity>(e =>
        {
            e.Property(x => x.VoicePresetId).HasMaxLength(200);
            // AppearanceJson / BehaviourTagsJson default to NVARCHAR(MAX) on SQL Server.
        });

        // ── BNOS Commit 8b — measured artifact scores (BNOS03) ───────
        b.Entity<MeasuredArtifactScoreEntity>(e =>
        {
            e.HasIndex(x => x.JobId);
            e.HasIndex(x => x.NarrativePlanId);
            e.HasIndex(x => x.ScorerName);
            e.HasIndex(x => new { x.JobId, x.ScorerName });
            e.Property(x => x.ArtifactKey).HasMaxLength(300);
            e.Property(x => x.ScorerName).HasMaxLength(80);
        });

        // ── BNOS Commit 13 — intent constraints (BNOS04) ─────────────
        b.Entity<IntentConstraintsEntity>(e =>
        {
            e.HasIndex(x => x.NarrativePlanId);
            e.Property(x => x.Theme).HasMaxLength(300);
            e.Property(x => x.CoreConflict).HasMaxLength(500);
        });

        // ── BNOS Commit 14 — audience traces (BNOS05) ─────────────────
        b.Entity<AudienceTraceEntity>(e =>
        {
            e.HasIndex(x => x.NarrativePlanId);
            e.HasIndex(x => x.JobId);
            e.HasIndex(x => new { x.NarrativePlanId, x.StepIndex });
            e.Property(x => x.SimulatorName).HasMaxLength(80);
        });

        // ── BNOS Commit 15 — narrative memory threads (BNOS06) ───────────
        b.Entity<MemoryThreadEntity>(e =>
        {
            e.HasIndex(x => x.NarrativePlanId);
            e.HasIndex(x => x.JobId);
            e.HasIndex(x => new { x.NarrativePlanId, x.Name });
            e.Property(x => x.Name).HasMaxLength(120);
            e.Property(x => x.SetupNodeId).HasMaxLength(120);
            e.Property(x => x.PayoffNodeId).HasMaxLength(120);
        });

        // ── BNOS Commit 16b — causal edges (BNOS07) ──────────────────────
        b.Entity<CausalEdgeEntity>(e =>
        {
            e.HasIndex(x => x.NarrativePlanId);
            e.HasIndex(x => x.JobId);
            e.HasIndex(x => new { x.NarrativePlanId, x.NodeId });
            e.Property(x => x.NodeId).HasMaxLength(120);
            e.Property(x => x.SourceEntityId).HasMaxLength(120);
            e.Property(x => x.RuleName).HasMaxLength(120);
            e.Property(x => x.TargetEntityId).HasMaxLength(120);
        });
    }
}