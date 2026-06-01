// AL3 — AssetLibraryV1Migration.
//
// Embedded apply / drop SQL for the AddAssetLibraryV1 migration.  Mirrors the
// existing ensure-schema-via-raw-SQL pattern in Program.cs (the codebase does
// NOT use EF design-time migrations; ADR-0010 makes AssetIntelligenceService
// the single writer to schema 'ai').
//
// Reason-trace Ns="asset.library.v1.migration".
//
// Usage:
//   await AssetLibraryV1Migration.ApplyAsync(connectionString, ct);
//   await AssetLibraryV1Migration.DropAsync(connectionString, ct);   // tests only
//
// Round-trip gate (AL3): Apply → Drop → Apply.  Idempotent guards mean each
// step is safe to re-run.

using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

namespace AssetIntelligenceService.Data;

public static class AssetLibraryV1Migration
{
    private const string Ns = "asset.library.v1.migration";

    /// <summary>Logical name used by tests + the ApplyAsync log line.</summary>
    public const string MigrationName = "AddAssetLibraryV1";

    /// <summary>Logical version recorded in <c>ai.AssetRegistry.SchemaVersion</c>.</summary>
    public const int SchemaVersion = 1;

    /// <summary>Tables created/extended by this migration.  Used by drop + tests.</summary>
    public static readonly string[] CreatedTables =
    [
        "ai.AssetUsageEvents",
        "ai.AssetGenerationProposals",
        "ai.AssetPredictiveQueue",
    ];

    /// <summary>Columns added to <c>ai.AssetRegistry</c>.</summary>
    public static readonly string[] AddedRegistryColumns =
    [
        "KindEnum",
        "NativityFamilyPath",
        "CulturalCueJson",
        "CanonicalPath",
        "StoryFitnessJson",
        "ProvenanceJson",
        "PlaceholderFor",
        "SchemaVersion",
    ];

    /// <summary>Filtered index added on <c>ai.AssetRegistry</c>.</summary>
    public const string FilteredIndexName = "IX_ai_AssetRegistry_ClipEmbedding_NotNull";

    /// <summary>
    /// The raw apply SQL.  Loaded once from the embedded migration script
    /// at <c>infra/sql/migrations/2026-05-07-asset-library-v1.sql</c>; held
    /// here as a const fallback so the migration can run without the file
    /// being shipped (e.g. inside a published service container).
    /// </summary>
    public static string ApplySql => _applySql.Value;

    private static readonly Lazy<string> _applySql = new(LoadApplySql);

    private static string LoadApplySql()
    {
        // Try the on-disk migration first (preferred — single source of truth).
        var candidates = new[]
        {
            FindRepoRelative("infra/sql/migrations/2026-05-07-asset-library-v1.sql"),
        };
        foreach (var c in candidates)
            if (c is not null && File.Exists(c))
                return File.ReadAllText(c);
        // Fallback: the embedded copy below.  Kept in lock-step with the .sql file.
        return EmbeddedApplySql;
    }

    private static string? FindRepoRelative(string relative)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        if (dir is null) return null;
        var p = Path.Combine(dir.FullName, relative.Replace('/', Path.DirectorySeparatorChar));
        return File.Exists(p) ? p : null;
    }

    /// <summary>Drop SQL — used by tests for the apply→drop→re-apply round-trip.</summary>
    public static string DropSql => """
        IF EXISTS (SELECT 1 FROM sys.indexes
                   WHERE name = N'IX_ai_AssetRegistry_ClipEmbedding_NotNull'
                     AND object_id = OBJECT_ID(N'ai.AssetRegistry'))
            DROP INDEX IX_ai_AssetRegistry_ClipEmbedding_NotNull ON ai.AssetRegistry;

        IF OBJECT_ID(N'ai.AssetPredictiveQueue', N'U') IS NOT NULL DROP TABLE ai.AssetPredictiveQueue;
        IF OBJECT_ID(N'ai.AssetGenerationProposals', N'U') IS NOT NULL DROP TABLE ai.AssetGenerationProposals;
        IF OBJECT_ID(N'ai.AssetUsageEvents', N'U') IS NOT NULL DROP TABLE ai.AssetUsageEvents;

        IF COL_LENGTH(N'ai.AssetRegistry', N'SchemaVersion') IS NOT NULL
        BEGIN
            DECLARE @c1 sysname;
            SELECT @c1 = name FROM sys.default_constraints
                WHERE parent_object_id = OBJECT_ID(N'ai.AssetRegistry')
                  AND parent_column_id = COLUMNPROPERTY(OBJECT_ID(N'ai.AssetRegistry'), N'SchemaVersion', 'ColumnId');
            IF @c1 IS NOT NULL EXEC('ALTER TABLE ai.AssetRegistry DROP CONSTRAINT ' + @c1);
            ALTER TABLE ai.AssetRegistry DROP COLUMN SchemaVersion;
        END;
        IF COL_LENGTH(N'ai.AssetRegistry', N'PlaceholderFor') IS NOT NULL
            ALTER TABLE ai.AssetRegistry DROP COLUMN PlaceholderFor;
        IF COL_LENGTH(N'ai.AssetRegistry', N'ProvenanceJson') IS NOT NULL
            ALTER TABLE ai.AssetRegistry DROP COLUMN ProvenanceJson;
        IF COL_LENGTH(N'ai.AssetRegistry', N'StoryFitnessJson') IS NOT NULL
            ALTER TABLE ai.AssetRegistry DROP COLUMN StoryFitnessJson;
        IF COL_LENGTH(N'ai.AssetRegistry', N'CanonicalPath') IS NOT NULL
            ALTER TABLE ai.AssetRegistry DROP COLUMN CanonicalPath;
        IF COL_LENGTH(N'ai.AssetRegistry', N'CulturalCueJson') IS NOT NULL
            ALTER TABLE ai.AssetRegistry DROP COLUMN CulturalCueJson;
        IF COL_LENGTH(N'ai.AssetRegistry', N'NativityFamilyPath') IS NOT NULL
            ALTER TABLE ai.AssetRegistry DROP COLUMN NativityFamilyPath;
        IF COL_LENGTH(N'ai.AssetRegistry', N'KindEnum') IS NOT NULL
        BEGIN
            DECLARE @c2 sysname;
            SELECT @c2 = name FROM sys.default_constraints
                WHERE parent_object_id = OBJECT_ID(N'ai.AssetRegistry')
                  AND parent_column_id = COLUMNPROPERTY(OBJECT_ID(N'ai.AssetRegistry'), N'KindEnum', 'ColumnId');
            IF @c2 IS NOT NULL EXEC('ALTER TABLE ai.AssetRegistry DROP CONSTRAINT ' + @c2);
            ALTER TABLE ai.AssetRegistry DROP COLUMN KindEnum;
        END;
        """;

    /// <summary>Apply the migration against <paramref name="connectionString"/>.</summary>
    public static async Task ApplyAsync(string connectionString, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new ArgumentException($"{Ns}: connectionString is null/whitespace", nameof(connectionString));

        await using var conn = new SqlConnection(connectionString);
        await conn.OpenAsync(ct).ConfigureAwait(false);
        foreach (var batch in SplitOnGo(ApplySql))
        {
            if (string.IsNullOrWhiteSpace(batch)) continue;
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = batch;
            cmd.CommandTimeout = 60;
            await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }
    }

    /// <summary>Drop the migration (tests only).</summary>
    public static async Task DropAsync(string connectionString, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new ArgumentException($"{Ns}: connectionString is null/whitespace", nameof(connectionString));
        await using var conn = new SqlConnection(connectionString);
        await conn.OpenAsync(ct).ConfigureAwait(false);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = DropSql;
        cmd.CommandTimeout = 60;
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Split a SqlServer batch script on standalone <c>GO</c> separators.
    /// </summary>
    public static System.Collections.Generic.IEnumerable<string> SplitOnGo(string sql)
    {
        if (string.IsNullOrEmpty(sql)) yield break;
        var lines = sql.Replace("\r\n", "\n").Split('\n');
        var sb = new System.Text.StringBuilder();
        foreach (var line in lines)
        {
            if (string.Equals(line.Trim(), "GO", StringComparison.OrdinalIgnoreCase))
            {
                yield return sb.ToString();
                sb.Clear();
            }
            else
            {
                sb.AppendLine(line);
            }
        }
        if (sb.Length > 0) yield return sb.ToString();
    }

    // Embedded fallback — kept in sync with infra/sql/migrations/2026-05-07-asset-library-v1.sql
    // by the round-trip test (AssetLibraryV3MigrationTests.EmbeddedSql_MatchesOnDiskFile).
    private const string EmbeddedApplySql = @"
IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = N'ai') EXEC('CREATE SCHEMA ai');
GO
IF OBJECT_ID(N'ai.AssetRegistry', N'U') IS NULL
BEGIN
    CREATE TABLE ai.AssetRegistry (
        Id                UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        Kind              NVARCHAR(40)     NOT NULL,
        Name              NVARCHAR(200)    NOT NULL,
        Version           INT              NOT NULL,
        Nativity          NVARCHAR(40)     NOT NULL,
        StyleHash         NVARCHAR(80)     NOT NULL,
        ClipEmbeddingJson NVARCHAR(MAX)    NULL,
        QualityScore      REAL             NULL,
        RelativePath      NVARCHAR(500)    NOT NULL,
        CreatedAtUtc      DATETIME2        NOT NULL CONSTRAINT DF_ai_AssetRegistry_CreatedAtUtc DEFAULT (SYSUTCDATETIME())
    );
    CREATE UNIQUE INDEX UX_ai_AssetRegistry_Key ON ai.AssetRegistry(Kind, Name, Nativity, StyleHash);
END;
GO
IF COL_LENGTH(N'ai.AssetRegistry', N'KindEnum') IS NULL
    ALTER TABLE ai.AssetRegistry ADD KindEnum INT NOT NULL CONSTRAINT DF_ai_AssetRegistry_KindEnum DEFAULT (0);
GO
IF COL_LENGTH(N'ai.AssetRegistry', N'NativityFamilyPath') IS NULL
    ALTER TABLE ai.AssetRegistry ADD NativityFamilyPath NVARCHAR(256) NULL;
GO
IF COL_LENGTH(N'ai.AssetRegistry', N'CulturalCueJson') IS NULL
    ALTER TABLE ai.AssetRegistry ADD CulturalCueJson NVARCHAR(MAX) NULL;
GO
IF COL_LENGTH(N'ai.AssetRegistry', N'CanonicalPath') IS NULL
    ALTER TABLE ai.AssetRegistry ADD CanonicalPath NVARCHAR(512) NULL;
GO
IF COL_LENGTH(N'ai.AssetRegistry', N'StoryFitnessJson') IS NULL
    ALTER TABLE ai.AssetRegistry ADD StoryFitnessJson NVARCHAR(MAX) NULL;
GO
IF COL_LENGTH(N'ai.AssetRegistry', N'ProvenanceJson') IS NULL
    ALTER TABLE ai.AssetRegistry ADD ProvenanceJson NVARCHAR(MAX) NULL;
GO
IF COL_LENGTH(N'ai.AssetRegistry', N'PlaceholderFor') IS NULL
    ALTER TABLE ai.AssetRegistry ADD PlaceholderFor NVARCHAR(128) NULL;
GO
IF COL_LENGTH(N'ai.AssetRegistry', N'SchemaVersion') IS NULL
    ALTER TABLE ai.AssetRegistry ADD SchemaVersion INT NOT NULL CONSTRAINT DF_ai_AssetRegistry_SchemaVersion DEFAULT (1);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ai_AssetRegistry_ClipEmbedding_NotNull' AND object_id = OBJECT_ID(N'ai.AssetRegistry'))
    CREATE INDEX IX_ai_AssetRegistry_ClipEmbedding_NotNull ON ai.AssetRegistry(Kind, Nativity) WHERE ClipEmbeddingJson IS NOT NULL;
GO
IF OBJECT_ID(N'ai.AssetUsageEvents', N'U') IS NULL
BEGIN
    CREATE TABLE ai.AssetUsageEvents (
        Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        AssetId UNIQUEIDENTIFIER NOT NULL,
        JobId UNIQUEIDENTIFIER NOT NULL,
        StoryId NVARCHAR(120) NOT NULL,
        Nativity NVARCHAR(40) NOT NULL,
        Mood NVARCHAR(80) NULL,
        Verdict NVARCHAR(40) NOT NULL,
        QualityScoreObserved REAL NULL,
        ReasonTrace NVARCHAR(MAX) NULL,
        OccurredUtc DATETIME2 NOT NULL CONSTRAINT DF_ai_AssetUsageEvents_OccurredUtc DEFAULT (SYSUTCDATETIME())
    );
    CREATE INDEX IX_ai_AssetUsageEvents_Asset_Occurred ON ai.AssetUsageEvents(AssetId, OccurredUtc DESC);
END;
GO
IF OBJECT_ID(N'ai.AssetGenerationProposals', N'U') IS NULL
BEGIN
    CREATE TABLE ai.AssetGenerationProposals (
        Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        ProposedKind NVARCHAR(40) NOT NULL,
        ProposedName NVARCHAR(200) NOT NULL,
        ProposedNativity NVARCHAR(40) NOT NULL,
        EvidenceJson NVARCHAR(MAX) NOT NULL,
        EvidenceUsageCount INT NOT NULL CONSTRAINT DF_ai_AssetGenerationProposals_EvidenceUsageCount DEFAULT (0),
        ProposedUtc DATETIME2 NOT NULL CONSTRAINT DF_ai_AssetGenerationProposals_ProposedUtc DEFAULT (SYSUTCDATETIME()),
        OperatorVerdict NVARCHAR(20) NOT NULL CONSTRAINT DF_ai_AssetGenerationProposals_OperatorVerdict DEFAULT (N'Pending'),
        ResolvedAssetId UNIQUEIDENTIFIER NULL
    );
    CREATE INDEX IX_ai_AssetGenerationProposals_Verdict_Proposed ON ai.AssetGenerationProposals(OperatorVerdict, ProposedUtc DESC);
END;
GO
IF OBJECT_ID(N'ai.AssetPredictiveQueue', N'U') IS NULL
BEGIN
    CREATE TABLE ai.AssetPredictiveQueue (
        Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        JobId UNIQUEIDENTIFIER NOT NULL,
        KindEnum INT NOT NULL,
        Name NVARCHAR(200) NOT NULL,
        Nativity NVARCHAR(40) NOT NULL,
        Priority INT NOT NULL CONSTRAINT DF_ai_AssetPredictiveQueue_Priority DEFAULT (0),
        EnqueuedUtc DATETIME2 NOT NULL CONSTRAINT DF_ai_AssetPredictiveQueue_EnqueuedUtc DEFAULT (SYSUTCDATETIME()),
        StartedUtc DATETIME2 NULL,
        CompletedUtc DATETIME2 NULL,
        ResultAssetId UNIQUEIDENTIFIER NULL
    );
    CREATE INDEX IX_ai_AssetPredictiveQueue_Started_Priority ON ai.AssetPredictiveQueue(StartedUtc, Priority DESC);
END;
GO
";
}
