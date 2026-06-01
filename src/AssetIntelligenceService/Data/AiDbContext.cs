// AI.0 — AiDbContext.  Schema name "ai".  Single-writer is AssetIntelligenceService
// (per ADR-0010).  Mirrors the IntelDbContext pattern (INTEL.6).

using Microsoft.EntityFrameworkCore;

namespace AssetIntelligenceService.Data;

public sealed class AiDbContext(DbContextOptions<AiDbContext> options) : DbContext(options)
{
    public const string SchemaName = "ai";

    public DbSet<AssetManifestEntity>     AssetManifests     => Set<AssetManifestEntity>();
    public DbSet<AssetItemEntity>         AssetItems         => Set<AssetItemEntity>();
    public DbSet<AssetResolutionEntity>   AssetResolutions   => Set<AssetResolutionEntity>();
    public DbSet<AssetRegistryEntity>     AssetRegistry      => Set<AssetRegistryEntity>();
    public DbSet<GenerationStatsEntity>   GenerationStats    => Set<GenerationStatsEntity>();

    // AL3 — Asset Library V1 metadata layer.
    public DbSet<AssetUsageEventEntity>          AssetUsageEvents          => Set<AssetUsageEventEntity>();
    public DbSet<AssetGenerationProposalEntity>  AssetGenerationProposals  => Set<AssetGenerationProposalEntity>();
    public DbSet<AssetPredictiveQueueEntity>     AssetPredictiveQueue      => Set<AssetPredictiveQueueEntity>();

    // ALS2-2 — Asset Library v2 store extensions.
    //   • AssetProvenance: net-new table (Stage-1 AL9 contract had no
    //     EF binding).  Single-writer is AssetIntelligenceService.
    //   • AssetBlobIndex: sha → canonical-path index for the V2
    //     IAssetBlobStore.  The bytes themselves live on the
    //     ${BHARAT_ASSETS} filesystem mount; this row only records
    //     the index entry so V2 IAssetBlobStore.Exists is a single
    //     fast row lookup.
    public DbSet<AssetProvenanceEntity>          AssetProvenance           => Set<AssetProvenanceEntity>();
    public DbSet<AssetBlobIndexEntity>           AssetBlobIndex            => Set<AssetBlobIndexEntity>();

    protected override void OnModelCreating(ModelBuilder mb)
    {
        mb.HasDefaultSchema(SchemaName);

        mb.Entity<AssetManifestEntity>(b =>
        {
            b.HasKey(e => e.Id);
            b.HasIndex(e => e.JobId);
            b.Property(e => e.PrimaryLanguage).HasMaxLength(40).IsRequired();
            b.Property(e => e.LanguagesJson).IsRequired();
            b.Property(e => e.Source).HasMaxLength(120).IsRequired();
        });

        mb.Entity<AssetItemEntity>(b =>
        {
            b.HasKey(e => e.Id);
            b.HasIndex(e => new { e.ManifestId, e.AssetItemKey }).IsUnique();
            b.Property(e => e.Kind).HasConversion<string>().HasMaxLength(40);
            b.Property(e => e.Name).HasMaxLength(200).IsRequired();
            b.Property(e => e.Nativity).HasMaxLength(40).IsRequired();
            b.Property(e => e.StyleHash).HasMaxLength(80).IsRequired();
            b.Property(e => e.RequiredBySceneNumbersJson).IsRequired();
            b.Property(e => e.AssetItemKey).HasMaxLength(400).IsRequired();
        });

        mb.Entity<AssetResolutionEntity>(b =>
        {
            b.HasKey(e => e.Id);
            b.HasIndex(e => new { e.JobId, e.AssetItemKey });
            b.Property(e => e.Verdict).HasConversion<string>().HasMaxLength(40);
            b.Property(e => e.AssetItemKey).HasMaxLength(400).IsRequired();
        });

        mb.Entity<AssetRegistryEntity>(b =>
        {
            b.HasKey(e => e.Id);
            b.HasIndex(e => new { e.Kind, e.Name, e.Nativity, e.StyleHash }).IsUnique();
            b.Property(e => e.Kind).HasConversion<string>().HasMaxLength(40);
            b.Property(e => e.Name).HasMaxLength(200).IsRequired();
            b.Property(e => e.Nativity).HasMaxLength(40).IsRequired();
            b.Property(e => e.StyleHash).HasMaxLength(80).IsRequired();
            b.Property(e => e.RelativePath).HasMaxLength(500).IsRequired();

            // AL3 columns.
            b.Property(e => e.KindEnum).HasDefaultValue(0);
            b.Property(e => e.NativityFamilyPath).HasMaxLength(256);
            b.Property(e => e.CanonicalPath).HasMaxLength(512);
            b.Property(e => e.PlaceholderFor).HasMaxLength(128);
            b.Property(e => e.SchemaVersion).HasDefaultValue(1);
            // Filtered index ClipEmbeddingJson IS NOT NULL is created by raw SQL
            // (AssetLibraryV1Migration); EF model omits it because filtered indexes
            // require provider-specific syntax we already keep in the migration.
        });

        mb.Entity<AssetUsageEventEntity>(b =>
        {
            b.HasKey(e => e.Id);
            b.HasIndex(e => new { e.AssetId, e.OccurredUtc });
            b.Property(e => e.StoryId).HasMaxLength(120).IsRequired();
            b.Property(e => e.Nativity).HasMaxLength(40).IsRequired();
            b.Property(e => e.Mood).HasMaxLength(80);
            b.Property(e => e.Verdict).HasMaxLength(40).IsRequired();
        });

        mb.Entity<AssetGenerationProposalEntity>(b =>
        {
            b.HasKey(e => e.Id);
            b.HasIndex(e => new { e.OperatorVerdict, e.ProposedUtc });
            b.Property(e => e.ProposedKind).HasMaxLength(40).IsRequired();
            b.Property(e => e.ProposedName).HasMaxLength(200).IsRequired();
            b.Property(e => e.ProposedNativity).HasMaxLength(40).IsRequired();
            b.Property(e => e.OperatorVerdict).HasMaxLength(20).IsRequired().HasDefaultValue("Pending");
            b.Property(e => e.EvidenceJson).IsRequired();
            b.Property(e => e.EvidenceUsageCount).HasDefaultValue(0);
        });

        mb.Entity<AssetPredictiveQueueEntity>(b =>
        {
            b.HasKey(e => e.Id);
            b.HasIndex(e => new { e.StartedUtc, e.Priority });
            b.Property(e => e.Name).HasMaxLength(200).IsRequired();
            b.Property(e => e.Nativity).HasMaxLength(40).IsRequired();
            b.Property(e => e.Priority).HasDefaultValue(0);
        });

        mb.Entity<GenerationStatsEntity>(b =>
        {
            b.HasKey(e => e.Id);
            b.HasIndex(e => new { e.Kind, e.Nativity }).IsUnique();
            b.Property(e => e.Kind).HasConversion<string>().HasMaxLength(40);
            b.Property(e => e.Nativity).HasMaxLength(40).IsRequired();
        });

        // ALS2-2 — Asset Library v2 store extensions.
        mb.Entity<AssetProvenanceEntity>(b =>
        {
            b.HasKey(e => e.AssetId);                    // one-shot per asset
            b.Property(e => e.Prompt).HasMaxLength(4000);
            b.Property(e => e.ModelId).HasMaxLength(200);
            b.Property(e => e.WeightsHash).HasMaxLength(80);
            b.Property(e => e.ParentAssetIdsJson).IsRequired();
            b.Property(e => e.ClipNeighbourIdsJson).IsRequired();
        });

        mb.Entity<AssetBlobIndexEntity>(b =>
        {
            b.HasKey(e => e.Sha256);
            b.Property(e => e.Sha256).HasMaxLength(64);
            b.Property(e => e.RelativePath).HasMaxLength(512).IsRequired();
        });
    }
}

public sealed class AssetManifestEntity
{
    public Guid     Id              { get; set; }
    public Guid     JobId           { get; set; }
    public string   PrimaryLanguage { get; set; } = "";
    public string   LanguagesJson   { get; set; } = "[]";
    public string   Source          { get; set; } = "";
    public DateTime PlannedAtUtc    { get; set; }
}

public sealed class AssetItemEntity
{
    public Guid    Id                          { get; set; }
    public Guid    ManifestId                  { get; set; }
    public string  Kind                        { get; set; } = "";
    public string  Name                        { get; set; } = "";
    public string  Nativity                    { get; set; } = "";
    public string  StyleHash                   { get; set; } = "";
    public string  AssetItemKey                { get; set; } = "";
    public string  RequiredBySceneNumbersJson  { get; set; } = "[]";
}

public sealed class AssetResolutionEntity
{
    public Guid     Id              { get; set; }
    public Guid     JobId           { get; set; }
    public Guid     ManifestId      { get; set; }
    public string   AssetItemKey    { get; set; } = "";
    public string   Verdict         { get; set; } = "";
    public Guid?    RegistryAssetId { get; set; }
    public Guid?    GenerationJobId { get; set; }
    public DateTime ResolvedAtUtc   { get; set; }
}

public sealed class AssetRegistryEntity
{
    public Guid     Id                  { get; set; }
    public string   Kind                { get; set; } = "";
    public string   Name                { get; set; } = "";
    public int      Version             { get; set; }
    public string   Nativity            { get; set; } = "";
    public string   StyleHash           { get; set; } = "";
    public string?  ClipEmbeddingJson   { get; set; }
    public float?   QualityScore        { get; set; }
    public string   RelativePath        { get; set; } = "";
    public DateTime CreatedAtUtc        { get; set; }

    // AL3 — Asset Library V1 metadata extensions.  All optional / defaulted so
    // pre-AL3 inserts (EfAssetRegistryStore.InsertAsync) still compile.
    public int      KindEnum            { get; set; }
    public string?  NativityFamilyPath  { get; set; }
    public string?  CulturalCueJson     { get; set; }
    public string?  CanonicalPath       { get; set; }
    public string?  StoryFitnessJson    { get; set; }
    public string?  ProvenanceJson      { get; set; }
    public string?  PlaceholderFor      { get; set; }
    public int      SchemaVersion       { get; set; } = 1;

    // ALS2-2 — content-address key for the V2 IAssetRegistry seam.
    // Nullable so existing AL3 rows (without a sha) keep validating.
    public string?  Sha256              { get; set; }

    // ALS2-2 — V2 AssetCandidate.Bcp47 (AL3 reused Nativity for the leaf).
    // Mirrored explicitly so the V2 store can map without lossy heuristics.
    public string?  Bcp47               { get; set; }
}

// AL3 — Story-Fitness Learning write target (Hit/DegradedHit events from real renders).
public sealed class AssetUsageEventEntity
{
    public Guid     Id                   { get; set; }
    public Guid     AssetId              { get; set; }
    public Guid     JobId                { get; set; }
    public string   StoryId              { get; set; } = "";
    public string   Nativity             { get; set; } = "";
    public string?  Mood                 { get; set; }
    public string   Verdict              { get; set; } = "";
    public float?   QualityScoreObserved { get; set; }
    public string?  ReasonTrace          { get; set; }
    public DateTime OccurredUtc          { get; set; }
}

// AL3 — Drift Detector write target.
public sealed class AssetGenerationProposalEntity
{
    public Guid     Id                  { get; set; }
    public string   ProposedKind        { get; set; } = "";
    public string   ProposedName        { get; set; } = "";
    public string   ProposedNativity    { get; set; } = "";
    public string   EvidenceJson        { get; set; } = "{}";
    public int      EvidenceUsageCount  { get; set; }
    public DateTime ProposedUtc         { get; set; }
    public string   OperatorVerdict     { get; set; } = "Pending";
    public Guid?    ResolvedAssetId     { get; set; }
}

// AL3 — Predictive scheduler queue.
public sealed class AssetPredictiveQueueEntity
{
    public Guid     Id              { get; set; }
    public Guid     JobId           { get; set; }
    public int      KindEnum        { get; set; }
    public string   Name            { get; set; } = "";
    public string   Nativity        { get; set; } = "";
    public int      Priority        { get; set; }
    public DateTime EnqueuedUtc     { get; set; }
    public DateTime? StartedUtc     { get; set; }
    public DateTime? CompletedUtc   { get; set; }
    public Guid?    ResultAssetId   { get; set; }
}

public sealed class GenerationStatsEntity
{
    public Guid     Id            { get; set; }
    public string   Kind          { get; set; } = "";
    public string   Nativity      { get; set; } = "";
    public int      AvgGenSeconds { get; set; }
    public int      SampleCount   { get; set; }
    public DateTime UpdatedAtUtc  { get; set; }
}

// ALS2-2 — Asset Library v2 · provenance write-back target.
// One-shot per AssetId (provenance is immutable once written).
public sealed class AssetProvenanceEntity
{
    public Guid     AssetId               { get; set; }
    public string   ParentAssetIdsJson    { get; set; } = "[]";
    public string   Prompt                { get; set; } = "";
    public string   ModelId               { get; set; } = "";
    public string   WeightsHash           { get; set; } = "";
    public long     Seed                  { get; set; }
    public string   ClipNeighbourIdsJson  { get; set; } = "[]";
    public DateTime RecordedAtUtc         { get; set; }
}

// ALS2-2 — Asset Library v2 · blob-index row.  Bytes live on the
// ${BHARAT_ASSETS} mount; this row records the (sha → relativePath)
// mapping so V2 IAssetBlobStore.Exists is a fast lookup.
public sealed class AssetBlobIndexEntity
{
    public string   Sha256        { get; set; } = "";
    public string   RelativePath  { get; set; } = "";
    public long     Bytes         { get; set; }
    public DateTime WrittenAtUtc  { get; set; }
}
