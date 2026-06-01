// Bharat Cinema OS - ProceduralAssetEngine - [pae] schema migration.
//
// Embedded apply / drop SQL for the `pae` schema described in
// src/MyBrotherMemory/13_PROCEDURAL_ASSET_NOTE.md §3.4.
//
// Mirrors the existing AssetIntelligenceService bootstrap pattern
// (raw `IF NOT EXISTS` SQL run on startup; ADR-0010 single-writer
// convention). The codebase deliberately does NOT use EF design-
// time migrations for schema bootstrap.
//
// Tables created (all idempotent):
//   • pae.AssetRequests   — signed AssetRequest rows.
//   • pae.AssetManifests  — signed AssetManifest + emitted bpy text.
//
// Indices created (all idempotent):
//   • IX_pae_AssetRequests_RoleNativity   (Role, NativityCode)
//   • IX_pae_AssetManifests_Request       (RequestHashBlake2b)
//
// Round-trip gate: Apply → Drop → Apply is safe to re-run; every
// statement is guarded.
//
// Reason-trace Ns = "rcos.pae.cache.migration".

namespace SharedLibrary.Intelligence.Pae.V1;

using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

public static class PaeSchemaMigration
{
    public const string Ns = "rcos.pae.cache.migration";

    public const string SchemaName = "pae";
    public const string AssetRequestsTable = "pae.AssetRequests";
    public const string AssetManifestsTable = "pae.AssetManifests";
    public const string RequestsRoleNativityIndex = "IX_pae_AssetRequests_RoleNativity";
    public const string ManifestsRequestIndex = "IX_pae_AssetManifests_Request";

    public static readonly string[] CreatedTables =
    [
        AssetRequestsTable,
        AssetManifestsTable,
    ];

    public static string ApplySql => """
        IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = N'pae')
            EXEC('CREATE SCHEMA [pae] AUTHORIZATION dbo');

        IF OBJECT_ID(N'pae.AssetRequests', N'U') IS NULL
        BEGIN
            CREATE TABLE pae.AssetRequests (
                RequestHashBlake2b  CHAR(64)      NOT NULL
                    CONSTRAINT PK_pae_AssetRequests PRIMARY KEY,
                JobId               NVARCHAR(128) NOT NULL,
                Archetype           TINYINT       NOT NULL,
                Role                NVARCHAR(128) NOT NULL,
                NativityCode        NVARCHAR(32)  NOT NULL,
                StyleHash           CHAR(64)      NOT NULL,
                Seed                BIGINT        NOT NULL,
                UtcIso              CHAR(20)      NOT NULL,
                SignatureHex        NVARCHAR(MAX) NOT NULL,
                CachedAtUtc         DATETIME2(7)  NOT NULL
                    CONSTRAINT DF_pae_AssetRequests_CachedAtUtc DEFAULT (SYSUTCDATETIME())
            );
        END;

        IF NOT EXISTS (SELECT 1 FROM sys.indexes
                       WHERE name = N'IX_pae_AssetRequests_RoleNativity'
                         AND object_id = OBJECT_ID(N'pae.AssetRequests'))
            CREATE INDEX IX_pae_AssetRequests_RoleNativity
                ON pae.AssetRequests (Role, NativityCode);

        IF OBJECT_ID(N'pae.AssetManifests', N'U') IS NULL
        BEGIN
            CREATE TABLE pae.AssetManifests (
                ManifestHashBlake2b      CHAR(64)      NOT NULL
                    CONSTRAINT PK_pae_AssetManifests PRIMARY KEY,
                RequestHashBlake2b       CHAR(64)      NOT NULL,
                Archetype                TINYINT       NOT NULL,
                Role                     NVARCHAR(128) NOT NULL,
                BlendPathHint            NVARCHAR(512) NOT NULL,
                EmittedScriptHashBlake2b CHAR(64)      NOT NULL,
                ScriptSchema             NVARCHAR(128) NOT NULL,
                ShapeKeyCatalogSchema    NVARCHAR(128) NOT NULL,
                VisemeChannelCount       INT           NOT NULL,
                EmotionChannelCount      INT           NOT NULL,
                CreatedUtcIso            CHAR(20)      NOT NULL,
                SignatureHex             NVARCHAR(MAX) NOT NULL,
                EmittedScript            NVARCHAR(MAX) NOT NULL,
                CachedAtUtc              DATETIME2(7)  NOT NULL
                    CONSTRAINT DF_pae_AssetManifests_CachedAtUtc DEFAULT (SYSUTCDATETIME())
            );
        END;

        IF NOT EXISTS (SELECT 1 FROM sys.indexes
                       WHERE name = N'IX_pae_AssetManifests_Request'
                         AND object_id = OBJECT_ID(N'pae.AssetManifests'))
            CREATE INDEX IX_pae_AssetManifests_Request
                ON pae.AssetManifests (RequestHashBlake2b);
        """;

    public static string DropSql => """
        IF EXISTS (SELECT 1 FROM sys.indexes
                   WHERE name = N'IX_pae_AssetManifests_Request'
                     AND object_id = OBJECT_ID(N'pae.AssetManifests'))
            DROP INDEX IX_pae_AssetManifests_Request ON pae.AssetManifests;

        IF EXISTS (SELECT 1 FROM sys.indexes
                   WHERE name = N'IX_pae_AssetRequests_RoleNativity'
                     AND object_id = OBJECT_ID(N'pae.AssetRequests'))
            DROP INDEX IX_pae_AssetRequests_RoleNativity ON pae.AssetRequests;

        IF OBJECT_ID(N'pae.AssetManifests', N'U') IS NOT NULL
            DROP TABLE pae.AssetManifests;

        IF OBJECT_ID(N'pae.AssetRequests', N'U') IS NOT NULL
            DROP TABLE pae.AssetRequests;

        IF EXISTS (SELECT 1 FROM sys.schemas WHERE name = N'pae')
            EXEC('DROP SCHEMA [pae]');
        """;

    /// <summary>
    /// Apply the schema. Idempotent — safe to run on every service
    /// startup. Refuses a blank connection string with explicit
    /// reason-trace.
    /// </summary>
    public static async Task ApplyAsync(string connectionString, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new ArgumentException(Reason("connection-string-empty"), nameof(connectionString));

        await using var conn = new SqlConnection(connectionString);
        await conn.OpenAsync(ct).ConfigureAwait(false);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = ApplySql;
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Drop the schema. Tests only — used by the live round-trip gate.
    /// </summary>
    public static async Task DropAsync(string connectionString, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new ArgumentException(Reason("connection-string-empty"), nameof(connectionString));

        await using var conn = new SqlConnection(connectionString);
        await conn.OpenAsync(ct).ConfigureAwait(false);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = DropSql;
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
