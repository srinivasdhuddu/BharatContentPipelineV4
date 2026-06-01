using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrchestratorService.Data.Migrations;

/// <summary>
/// DATA.2 — Baseline EF migration for <see cref="PipelineDbContext"/>.
///
/// Locked by ADR-0010.  This baseline is intentionally empty: the existing
/// raw-SQL migrations under <c>src/OrchestratorService/Migrations/*.sql</c>
/// have already established the production schema.  This class exists only
/// to anchor the EF model snapshot and serve as the parent for all FUTURE
/// schema changes (which MUST be EF-generated, not raw SQL — see ADR-0010).
///
/// To regenerate the snapshot after model changes:
///   dotnet ef migrations add &lt;Name&gt; \
///       --project src/OrchestratorService/OrchestratorService.csproj \
///       --context PipelineDbContext \
///       --output-dir Data/Migrations
///
/// On a fresh database, this no-op runs after the raw-SQL bootstrap in
/// <c>infra/sql/</c> + <c>src/OrchestratorService/Migrations/*.sql</c> have
/// been applied (or after EnsureCreated for the dev path).  In production,
/// <c>MigrateAndSeedAsync&lt;PipelineDbContext&gt;()</c> (DATA.8) handles
/// idempotent application.
/// </summary>
public partial class _0001_Baseline : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Intentionally empty — existing raw-SQL migrations establish state.
        // First real EF migration lands when the next model change is committed.
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Baseline is irreversible by design — historical state is the raw-SQL set.
    }
}
