using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LabService.Data.Migrations;

/// <summary>
/// PERF.4 — index review for the <c>lab</c> schema.
///
/// Adds two covering indexes that materialised once the Lab UI's most common
/// queries became visible (driven from `docs/perf-budgets.md` § "Stage budgets"):
///
///   • <c>IX_AssetMetadata_JobId_AssetKind_RelativePath</c>
///       — Asset Library search filters by (JobId + AssetKind) and orders by RelativePath;
///         existing single-column IX hits index → table on every row.
///
///   • <c>IX_SceneEdits_JobId_Language_SceneNumber_VersionDesc</c>
///       — "Latest edit per scene" is the dominant Scene Editor read path; existing
///         4-tuple IX is ascending — flipping `Version` descending lets the planner
///         skip a sort for the LATEST_VERSION() pattern.
///
/// Down() drops both indexes — the underlying tables are owned by 0001_Baseline.cs.
/// </summary>
public partial class _0002_Indexes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex(
            name: "IX_AssetMetadata_JobId_AssetKind_RelativePath",
            schema: "lab",
            table: "AssetMetadata",
            columns: ["JobId", "AssetKind", "RelativePath"]);

        migrationBuilder.CreateIndex(
            name: "IX_SceneEdits_JobId_Language_SceneNumber_VersionDesc",
            schema: "lab",
            table: "SceneEdits",
            columns: ["JobId", "Language", "SceneNumber", "Version"],
            descending: [false, false, false, true]);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_SceneEdits_JobId_Language_SceneNumber_VersionDesc",
            schema: "lab",
            table: "SceneEdits");

        migrationBuilder.DropIndex(
            name: "IX_AssetMetadata_JobId_AssetKind_RelativePath",
            schema: "lab",
            table: "AssetMetadata");
    }
}
