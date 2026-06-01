using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ContentService.Data.Audit.Migrations;

/// <summary>
/// PERF.4 — index review for the <c>audit</c> schema (DATA.7-owned).
///
/// Adds two covering indexes that the Audit dashboard's most common queries
/// hit on every page load:
///
///   • <c>IX_AuditReports_JobId_FinalisedAtUtc</c>  (DESC on FinalisedAtUtc)
///       — "Most recent verdicts per job" — without this the planner sorts after
///         the join, doubling the read cost on a 100-job dashboard.
///
///   • <c>IX_AuditCheckResults_ReportId_Outcome_CheckName</c>
///       — Verdict drill-down filters by Outcome ∈ {Fail, Warn} and groups by
///         CheckName; the existing (ReportId, CheckName) IX skips Outcome and
///         forces a key lookup per row.
///
/// Tables are owned by `0001_Baseline.cs` (DATA.7); Down() drops both indexes only.
/// </summary>
public partial class _0002_Indexes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex(
            name: "IX_AuditReports_JobId_FinalisedAtUtc",
            schema: "audit",
            table: "AuditReports",
            columns: ["JobId", "FinalisedAtUtc"],
            descending: [false, true]);

        migrationBuilder.CreateIndex(
            name: "IX_AuditCheckResults_ReportId_Outcome_CheckName",
            schema: "audit",
            table: "AuditCheckResults",
            columns: ["ReportId", "Outcome", "CheckName"]);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_AuditCheckResults_ReportId_Outcome_CheckName",
            schema: "audit",
            table: "AuditCheckResults");

        migrationBuilder.DropIndex(
            name: "IX_AuditReports_JobId_FinalisedAtUtc",
            schema: "audit",
            table: "AuditReports");
    }
}
