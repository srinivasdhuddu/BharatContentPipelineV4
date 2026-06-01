using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SharedLibrary.Models;
using SharedLibrary.Models.Database;
using SharedLibrary.Enums;

namespace OrchestratorService.Data;

public class PipelineDbContext : DbContext
{
    public PipelineDbContext(DbContextOptions<PipelineDbContext> options) : base(options) { }

    // ══════════════════════════════════════════════════════════════════════════
    // CORE TABLES
    // ══════════════════════════════════════════════════════════════════════════
    
    public DbSet<PipelineJob>     Jobs     { get; set; }
    public DbSet<Script>          Scripts  { get; set; }
    public DbSet<LanguageVariant> Variants { get; set; }
    
    // ══════════════════════════════════════════════════════════════════════════
    // NEW PIPELINE TRACKING TABLES
    // ══════════════════════════════════════════════════════════════════════════
    
    public DbSet<LanguageJobEntity> LanguageJobs { get; set; }
    public DbSet<StageExecutionEntity> StageExecutions { get; set; }
    public DbSet<ScriptVersionEntity> ScriptVersions { get; set; }
    public DbSet<TranslationVersionEntity> TranslationVersions { get; set; }
    public DbSet<LanguageJobOutputEntity> LanguageJobOutputs { get; set; }
    public DbSet<CostTrackingEntity> CostTracking { get; set; }
    public DbSet<ProvenanceEntryEntity> ProvenanceEntries { get; set; }
    public DbSet<ReviewResultEntity> ReviewResults { get; set; }

    // V3.1 — event-sourced orchestrator
    public DbSet<JobEventEntity> JobEvents { get; set; }

    // Phase H — cognitive plane learning loop persistence
    public DbSet<JobOutcomeEntity> JobOutcomes { get; set; }

    // Innovation 4.1 — Replay Vault: persist JobCognitivePlan snapshots for outcome enrichment.
    public DbSet<JobCognitivePlanEntity> JobCognitivePlans { get; set; }

    // Innovation 4.2 — Cinematic DNA Fingerprint: fingerprint → MP4 cache.
    public DbSet<RenderOutputCacheEntity> RenderOutputCache { get; set; }
    
    // ══════════════════════════════════════════════════════════════════════════
    // REFERENCE TABLES
    // ══════════════════════════════════════════════════════════════════════════
    
    public DbSet<MusicTrack>      MusicTracks { get; set; }
    public DbSet<Character>       Characters { get; set; }
    public DbSet<ActivityLog>     ActivityLogs { get; set; }
    public DbSet<DashboardStats>  DashboardStats { get; set; }

    protected override void OnModelCreating(ModelBuilder mb)
    {
        // ── PipelineJob Configuration ──────────────────────────────────────────
        mb.Entity<PipelineJob>(e =>
        {
            e.ToTable("Jobs");
            e.HasKey(j => j.Id);
            e.Property(j => j.Topic).HasMaxLength(300).IsRequired();
            e.Property(j => j.ToneStyle).HasMaxLength(500);

            // Store CharacterReferences as JSON
            e.Property(j => j.CharacterReferences)
             .HasConversion(
                 v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                 v => JsonSerializer.Deserialize<List<CharacterReference>>(v, (JsonSerializerOptions?)null) ?? new List<CharacterReference>());

            e.Property(j => j.SceneImagesByVariant)
             .HasConversion(
                 v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                 v => JsonSerializer.Deserialize<Dictionary<int, List<SceneImageResult>>>(v, (JsonSerializerOptions?)null) ?? new Dictionary<int, List<SceneImageResult>>());

            e.Property(j => j.DubbedVideoUrls)
             .HasConversion(
                 v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                 v => JsonSerializer.Deserialize<Dictionary<string, string>>(v, (JsonSerializerOptions?)null) ?? new Dictionary<string, string>());

            e.HasOne(j => j.Script)
             .WithOne()
             .HasForeignKey<Script>(s => s.JobId)
             .OnDelete(DeleteBehavior.Cascade);

            e.HasMany(j => j.LanguageVariants)
             .WithOne()
             .HasForeignKey(v => v.JobId)
             .OnDelete(DeleteBehavior.Cascade);

            e.HasIndex(j => j.Status);
            e.HasIndex(j => j.CreatedAt).IsDescending();
            e.HasIndex(j => j.Niche);
        });
        mb.Entity<Script>(e =>
        {
            e.ToTable("Scripts");
            e.HasKey(s => s.Id);
            e.Property(s => s.Title).HasMaxLength(200).IsRequired();
            e.Property(s => s.ThumbnailText).HasMaxLength(200);
            e.Property(s => s.DurationEstimate).HasMaxLength(50);
            
            e.Property(s => s.Tags).HasConversion(
                v => string.Join(',', v),
                v => v.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList());
            e.Property(s => s.SEOKeywords).HasConversion(
                v => string.Join(',', v),
                v => v.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList());
            
            e.HasIndex(s => s.JobId);
        });

        // ── LanguageVariant Configuration ──────────────────────────────────────
        mb.Entity<LanguageVariant>(e =>
        {
            e.ToTable("LanguageVariants");
            e.HasKey(v => v.Id);
            e.Property(v => v.TranslatedTitle).HasMaxLength(200);
            e.Property(v => v.AudioFilePath).HasMaxLength(500);
            e.Property(v => v.AudioUrl).HasMaxLength(500);
            e.Property(v => v.VideoFilePath).HasMaxLength(500);
            e.Property(v => v.VideoUrl).HasMaxLength(500);
            e.Property(v => v.ThumbnailPath).HasMaxLength(500);
            e.Property(v => v.YouTubeVideoId).HasMaxLength(50);
            
            e.Property(v => v.TranslatedTags).HasConversion(
                v => string.Join(',', v),
                v => v.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList());
            
            e.HasIndex(v => v.JobId);
            e.HasIndex(v => v.Status);
            e.HasIndex(v => v.Language);
        });

        // ── MusicTrack Configuration ───────────────────────────────────────────
        mb.Entity<MusicTrack>(e =>
        {
            e.ToTable("MusicTracks");
            e.HasKey(m => m.Id);
            e.Property(m => m.Name).HasMaxLength(200).IsRequired();
            e.Property(m => m.Artist).HasMaxLength(200);
            e.Property(m => m.FilePath).HasMaxLength(500).IsRequired();
            e.Property(m => m.FileUrl).HasMaxLength(500);
            e.Property(m => m.Mood).HasMaxLength(100);
            e.Property(m => m.Genre).HasMaxLength(100);
            e.Property(m => m.CompatibleNiches).HasMaxLength(500);
            
            e.HasIndex(m => m.Mood);
            e.HasIndex(m => m.Genre);
        });

        // ── Character Configuration ────────────────────────────────────────────
        mb.Entity<Character>(e =>
        {
            e.ToTable("Characters");
            e.HasKey(c => c.Id);
            e.Property(c => c.Name).HasMaxLength(200).IsRequired();
            e.Property(c => c.ReferenceImageUrl).HasMaxLength(500);
            e.Property(c => c.LocalFilePath).HasMaxLength(500);
            
            e.HasIndex(c => c.Name);
        });

        // ── ActivityLog Configuration ──────────────────────────────────────────
        mb.Entity<ActivityLog>(e =>
        {
            e.ToTable("ActivityLogs");
            e.HasKey(a => a.Id);
            e.Property(a => a.Id).ValueGeneratedOnAdd();
            e.Property(a => a.ActivityType).HasMaxLength(100).IsRequired();
            
            e.HasIndex(a => a.JobId);
            e.HasIndex(a => a.CreatedAt).IsDescending();
            e.HasIndex(a => a.ActivityType);
        });

        // ── DashboardStats Configuration ───────────────────────────────────────
        mb.Entity<DashboardStats>(e =>
        {
            e.ToTable("DashboardStats");
            e.HasKey(d => d.Id);
        });

        // ══════════════════════════════════════════════════════════════════════════
        // NEW PIPELINE TRACKING ENTITIES
        // ══════════════════════════════════════════════════════════════════════════

        // ── LanguageJobEntity Configuration ────────────────────────────────────
        mb.Entity<LanguageJobEntity>(e =>
        {
            e.ToTable("LanguageJobs");
            e.HasKey(lj => lj.Id);
            
            e.Property(lj => lj.LanguageCode).HasMaxLength(10).IsRequired();
            e.Property(lj => lj.CurrentRetryStage).HasMaxLength(50);
            e.Property(lj => lj.LastErrorMessage).HasMaxLength(2000);
            e.Property(lj => lj.LastErrorCode).HasMaxLength(50);
            e.Property(lj => lj.YouTubeVideoId).HasMaxLength(50);
            e.Property(lj => lj.YouTubeUrl).HasMaxLength(500);
            
            // Indexes
            e.HasIndex(lj => lj.JobId);
            e.HasIndex(lj => lj.Language);
            e.HasIndex(lj => new { lj.JobId, lj.Language }).IsUnique();
            e.HasIndex(lj => lj.NextRetryAt);
            
            // Relationships
            e.HasOne(lj => lj.Job)
             .WithMany()
             .HasForeignKey(lj => lj.JobId)
             .OnDelete(DeleteBehavior.Cascade);
            
            e.HasMany(lj => lj.StageExecutions)
             .WithOne(se => se.LanguageJob)
             .HasForeignKey(se => se.LanguageJobId)
             .OnDelete(DeleteBehavior.Cascade);
            
            e.HasMany(lj => lj.TranslationVersions)
             .WithOne(tv => tv.LanguageJob)
             .HasForeignKey(tv => tv.LanguageJobId)
             .OnDelete(DeleteBehavior.Cascade);
            
            e.HasMany(lj => lj.CostEntries)
             .WithOne(ct => ct.LanguageJob)
             .HasForeignKey(ct => ct.LanguageJobId)
             .OnDelete(DeleteBehavior.Cascade);
            
            // Ignore computed properties
            e.Ignore(lj => lj.HasFailures);
            e.Ignore(lj => lj.IsComplete);
            e.Ignore(lj => lj.IsProcessing);
            e.Ignore(lj => lj.ProgressPercent);
        });

        // ── StageExecutionEntity Configuration ────────────────────────────────
        mb.Entity<StageExecutionEntity>(e =>
        {
            e.ToTable("StageExecutions");
            e.HasKey(se => se.Id);
            
            e.Property(se => se.Stage).HasMaxLength(50).IsRequired();
            e.Property(se => se.ErrorCode).HasMaxLength(50);
            e.Property(se => se.ErrorMessage).HasMaxLength(2000);
            e.Property(se => se.ServiceName).HasMaxLength(100);
            e.Property(se => se.ApiEndpoint).HasMaxLength(500);
            e.Property(se => se.RequestSummary).HasMaxLength(1000);
            e.Property(se => se.ResponseSummary).HasMaxLength(1000);
            e.Property(se => se.RetryReason).HasMaxLength(500);
            e.Property(se => se.CostUsd).HasPrecision(10, 4);
            
            // Indexes
            e.HasIndex(se => se.LanguageJobId);
            e.HasIndex(se => new { se.LanguageJobId, se.Stage });
            e.HasIndex(se => se.StartedAt);
            e.HasIndex(se => se.Status);
        });

        // ── ScriptVersionEntity Configuration ─────────────────────────────────
        mb.Entity<ScriptVersionEntity>(e =>
        {
            e.ToTable("ScriptVersions");
            e.HasKey(sv => sv.Id);
            
            e.Property(sv => sv.Title).HasMaxLength(500).IsRequired();
            e.Property(sv => sv.ThumbnailText).HasMaxLength(200);
            e.Property(sv => sv.SeoKeywords).HasMaxLength(1000);
            e.Property(sv => sv.Tags).HasMaxLength(1000);
            e.Property(sv => sv.CreatedBy).HasMaxLength(100);
            e.Property(sv => sv.ChangeReason).HasMaxLength(500);
            e.Property(sv => sv.AiModel).HasMaxLength(50);
            e.Property(sv => sv.GenerationCostUsd).HasPrecision(10, 4);
            
            // Indexes
            e.HasIndex(sv => sv.JobId);
            e.HasIndex(sv => new { sv.JobId, sv.VersionNumber });
            e.HasIndex(sv => sv.IsActive);
            
            // Relationships
            e.HasOne(sv => sv.Job)
             .WithMany()
             .HasForeignKey(sv => sv.JobId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        // ── TranslationVersionEntity Configuration ────────────────────────────
        mb.Entity<TranslationVersionEntity>(e =>
        {
            e.ToTable("TranslationVersions");
            e.HasKey(tv => tv.Id);
            
            e.Property(tv => tv.TranslatedTitle).HasMaxLength(500);
            e.Property(tv => tv.TranslatedTags).HasMaxLength(1000);
            e.Property(tv => tv.TranslatedThumbnailText).HasMaxLength(200);
            e.Property(tv => tv.CreatedBy).HasMaxLength(100);
            e.Property(tv => tv.ChangeReason).HasMaxLength(500);
            e.Property(tv => tv.TranslationService).HasMaxLength(50);
            e.Property(tv => tv.TranslationCostUsd).HasPrecision(10, 4);
            
            // Indexes
            e.HasIndex(tv => tv.LanguageJobId);
            e.HasIndex(tv => tv.ScriptVersionId);
            e.HasIndex(tv => new { tv.LanguageJobId, tv.VersionNumber });
            e.HasIndex(tv => tv.IsActive);
            
            // Relationships
            e.HasOne(tv => tv.ScriptVersion)
             .WithMany()
             .HasForeignKey(tv => tv.ScriptVersionId)
             .OnDelete(DeleteBehavior.Restrict);
        });

        // ── LanguageJobOutputEntity Configuration ─────────────────────────────
        mb.Entity<LanguageJobOutputEntity>(e =>
        {
            e.ToTable("LanguageJobOutputs");
            e.HasKey(o => o.Id);
            
            e.Property(o => o.Title).HasMaxLength(500);
            e.Property(o => o.YouTubeCategoryId).HasMaxLength(20);
            e.Property(o => o.PrivacyStatus).HasMaxLength(20);
            e.Property(o => o.VoiceFilePath).HasMaxLength(1000);
            e.Property(o => o.VoiceUrl).HasMaxLength(1000);
            e.Property(o => o.VoiceId).HasMaxLength(100);
            e.Property(o => o.VideoFilePath).HasMaxLength(1000);
            e.Property(o => o.VideoUrl).HasMaxLength(1000);
            e.Property(o => o.VideoResolution).HasMaxLength(20);
            e.Property(o => o.ThumbnailFilePath).HasMaxLength(1000);
            e.Property(o => o.ThumbnailUrl).HasMaxLength(1000);
            e.Property(o => o.ThumbnailText).HasMaxLength(200);
            
            // Indexes
            e.HasIndex(o => o.LanguageJobId);
            e.HasIndex(o => new { o.LanguageJobId, o.VersionNumber });
            e.HasIndex(o => o.IsActive);
            
            // Relationships
            e.HasOne(o => o.LanguageJob)
             .WithMany(lj => lj.Outputs)
             .HasForeignKey(o => o.LanguageJobId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        // ── CostTrackingEntity Configuration ──────────────────────────────────
        mb.Entity<CostTrackingEntity>(e =>
        {
            e.ToTable("CostTracking");
            e.HasKey(ct => ct.Id);
            
            e.Property(ct => ct.ScriptCostUsd).HasPrecision(10, 4);
            e.Property(ct => ct.TranslationCostUsd).HasPrecision(10, 4);
            e.Property(ct => ct.VoiceCostUsd).HasPrecision(10, 4);
            e.Property(ct => ct.VideoCostUsd).HasPrecision(10, 4);
            e.Property(ct => ct.StorageCostUsd).HasPrecision(10, 4);
            e.Property(ct => ct.OtherCostUsd).HasPrecision(10, 4);
            e.Property(ct => ct.TotalEstimatedUsd).HasPrecision(10, 4);
            e.Property(ct => ct.TotalActualUsd).HasPrecision(10, 4);
            e.Property(ct => ct.RetryCostUsd).HasPrecision(10, 4);
            
            // Indexes
            e.HasIndex(ct => ct.LanguageJobId);
        });

        // ── ProvenanceEntryEntity Configuration ───────────────────────────────
        mb.Entity<ProvenanceEntryEntity>(e =>
        {
            e.ToTable("ProvenanceEntries");
            e.HasKey(pe => pe.Id);
            
            e.Property(pe => pe.LanguageCode).HasMaxLength(10);
            e.Property(pe => pe.Stage).HasMaxLength(50).IsRequired();
            e.Property(pe => pe.Action).HasMaxLength(100).IsRequired();
            e.Property(pe => pe.Description).HasMaxLength(1000);
            e.Property(pe => pe.FieldModified).HasMaxLength(100);
            e.Property(pe => pe.UserId).HasMaxLength(100);
            e.Property(pe => pe.UserName).HasMaxLength(200);
            e.Property(pe => pe.IpAddress).HasMaxLength(50);
            e.Property(pe => pe.UserAgent).HasMaxLength(500);
            e.Property(pe => pe.SignatureHash).HasMaxLength(256);
            
            // Indexes
            e.HasIndex(pe => pe.JobId);
            e.HasIndex(pe => pe.LanguageJobId);
            e.HasIndex(pe => pe.Action);
            e.HasIndex(pe => pe.CreatedAt);
            e.HasIndex(pe => new { pe.JobId, pe.Action });
            
            // Relationships
            e.HasOne(pe => pe.Job)
             .WithMany()
             .HasForeignKey(pe => pe.JobId)
             .OnDelete(DeleteBehavior.Cascade);
            
            e.HasOne(pe => pe.LanguageJob)
             .WithMany()
             .HasForeignKey(pe => pe.LanguageJobId)
             .OnDelete(DeleteBehavior.Restrict);
        });

        // ── ReviewResultEntity Configuration ──────────────────────────────────
        mb.Entity<ReviewResultEntity>(e =>
        {
            e.ToTable("ReviewResults");
            e.HasKey(rr => rr.Id);
            
            e.Property(rr => rr.ApprovedBy).HasMaxLength(100);
            e.Property(rr => rr.RejectionReason).HasMaxLength(1000);
            
            // Indexes
            e.HasIndex(rr => rr.LanguageJobId);
            e.HasIndex(rr => rr.OverallResult);
            e.HasIndex(rr => rr.IsApprovedForUpload);
            
            // Relationships
            e.HasOne(rr => rr.LanguageJob)
             .WithMany()
             .HasForeignKey(rr => rr.LanguageJobId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        // ── JobEventEntity Configuration (V3.1 event-sourced orchestrator) ────
        mb.Entity<JobEventEntity>(e =>
        {
            e.ToTable("JobEvents");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedOnAdd();

            e.Property(x => x.Type).HasMaxLength(64).IsRequired();
            e.Property(x => x.PayloadJson).HasMaxLength(-1).IsRequired();  // nvarchar(max)

            // Append-only safety: (JobId, Sequence) must be unique.
            e.HasIndex(x => new { x.JobId, x.Sequence }).IsUnique();
            e.HasIndex(x => x.JobId);
            e.HasIndex(x => x.CreatedAt);
        });

        // ── JobOutcomeEntity Configuration (Phase H: learning loop persistence) ─
        mb.Entity<JobOutcomeEntity>(e =>
        {
            e.ToTable("JobOutcomes");
            e.HasKey(x => x.JobId);

            e.Property(x => x.Intent).HasConversion<int>();
            e.Property(x => x.FinalStage).HasConversion<int>();
            // Innovation 4.4 — typed failure reason persisted as int. Defaults Unknown=0.
            e.Property(x => x.FailureReason).HasConversion<int>();

            // Lists → JSON columns (matches existing pattern for Jobs.SceneImagesByVariant).
            e.Property(x => x.EnginesUsed)
                .HasConversion(
                    v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                    v => JsonSerializer.Deserialize<List<string>>(v, (JsonSerializerOptions?)null) ?? new List<string>());
            e.Property(x => x.EnginesFailed)
                .HasConversion(
                    v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                    v => JsonSerializer.Deserialize<List<string>>(v, (JsonSerializerOptions?)null) ?? new List<string>());

            // Refresher hits (CompletedAtUtc DESC) every 60s; intent index for slicing.
            e.HasIndex(x => x.CompletedAtUtc).IsDescending();
            e.HasIndex(x => x.Intent);
        });

        // ── JobCognitivePlanEntity Configuration (Innovation 4.1: Replay Vault) ─
        mb.Entity<JobCognitivePlanEntity>(e =>
        {
            e.ToTable("JobCognitivePlans");
            e.HasKey(x => x.JobId);

            e.Property(x => x.ScriptHash).HasMaxLength(128).IsRequired();
            e.Property(x => x.Intent).HasConversion<int>();
            e.Property(x => x.Fingerprint).HasMaxLength(64);

            e.Property(x => x.EnginesPlanned)
                .HasConversion(
                    v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                    v => JsonSerializer.Deserialize<List<string>>(v, (JsonSerializerOptions?)null) ?? new List<string>());

            e.HasIndex(x => x.ScriptHash);
            e.HasIndex(x => x.PlannedAtUtc).IsDescending();
            e.HasIndex(x => x.Fingerprint);
        });

        // ── RenderOutputCacheEntity Configuration (Innovation 4.2: Cinematic DNA Fingerprint) ─
        mb.Entity<RenderOutputCacheEntity>(e =>
        {
            e.ToTable("RenderOutputCache");
            e.HasKey(x => x.Fingerprint);

            // 64-char lowercase hex SHA-256.
            e.Property(x => x.Fingerprint).HasMaxLength(64).IsRequired();
            e.Property(x => x.ScriptHash).HasMaxLength(128).IsRequired();
            e.Property(x => x.Intent).HasConversion<int>();
            e.Property(x => x.DominantMode).HasConversion<int>();

            // Indexes for analytics queries: "show me cached jobs by intent / mode / recency".
            e.HasIndex(x => x.SourceJobId);
            e.HasIndex(x => x.ScriptHash);
            e.HasIndex(x => x.CompletedAtUtc).IsDescending();
        });
    }
}
