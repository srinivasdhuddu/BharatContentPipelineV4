// P1.9 — Lint locks for the Backup / DR runbook. Mirrors RQ.9
// runbook lint pattern exactly (file-grep, no compile-time dep on
// the runbook). If the runbook drifts away from any of the locked
// surface (RPO/RTO targets, scenario coverage, canonical SQL/Docker
// commands, attestation-receipt contract, honest deferrals), these
// facts catch the drift before the next operator drill.

using System;
using System.IO;
using FluentAssertions;
using Xunit;

namespace IntegrationTests.BackupDr;

[Trait("Phase", "Prelaunch-P1.9-BackupDr")]
public sealed class BackupDrRunbookLintTests
{
    public const string Ns = "cinema.prelaunch.backupdr";

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private static string Runbook()
    {
        var path = Path.Combine(RepoRoot(), "docs", "runbooks", "BACKUP_DR_RUNBOOK.md");
        File.Exists(path).Should().BeTrue(Ns + "|runbook-missing|" + path);
        return File.ReadAllText(path);
    }

    [Fact(DisplayName = Ns + " | runbook file exists at canonical path")]
    public void Runbook_File_Exists()
        => File.Exists(Path.Combine(RepoRoot(), "docs", "runbooks", "BACKUP_DR_RUNBOOK.md"))
            .Should().BeTrue();

    [Fact(DisplayName = Ns + " | covers all 4 scenarios A/B/C/D")]
    public void Covers_All_Four_Scenarios()
    {
        var t = Runbook();
        t.Should().Contain("Scenario A");
        t.Should().Contain("Scenario B");
        t.Should().Contain("Scenario C");
        t.Should().Contain("Scenario D");
    }

    [Fact(DisplayName = Ns + " | every scenario declares a Pass criteria block")]
    public void Every_Scenario_Has_Pass_Criteria()
    {
        var t = Runbook();
        t.Should().Contain("Pass criteria — Scenario A");
        t.Should().Contain("Pass criteria — Scenario B");
        t.Should().Contain("Pass criteria — Scenario C");
        t.Should().Contain("Pass criteria — Scenario D");
    }

    [Fact(DisplayName = Ns + " | RPO target ≤ 15 minutes is locked")]
    public void RPO_Target_Pinned()
    {
        var t = Runbook();
        t.Should().Contain("RPO");
        t.Should().Contain("15 min");
    }

    [Fact(DisplayName = Ns + " | RTO targets (60 min single-region, 240 min full-region) pinned")]
    public void RTO_Targets_Pinned()
    {
        var t = Runbook();
        t.Should().Contain("RTO");
        t.Should().Contain("60 min");
        t.Should().Contain("240 min");
    }

    [Fact(DisplayName = Ns + " | references canonical SQL Server BACKUP/RESTORE T-SQL")]
    public void References_Canonical_TSQL()
    {
        var t = Runbook();
        t.Should().Contain("BACKUP DATABASE");
        t.Should().Contain("BACKUP LOG");
        t.Should().Contain("RESTORE DATABASE");
        t.Should().Contain("RESTORE LOG");
        t.Should().Contain("RESTORE VERIFYONLY");
    }

    [Fact(DisplayName = Ns + " | references the Hangfire schema (sub-schema in scope)")]
    public void References_Hangfire_Schema()
        => Runbook().Should().Contain("Hangfire");

    [Fact(DisplayName = Ns + " | references the 3 critical docker volumes by name")]
    public void References_Critical_Volumes()
    {
        var t = Runbook();
        t.Should().Contain("sqlserver_data");
        t.Should().Contain("rabbitmq_data");
        t.Should().Contain("bharat_media");
    }

    [Fact(DisplayName = Ns + " | references Blender smoke runbook for Scenario D recovery proof")]
    public void References_Bl_Smoke_For_Scenario_D()
    {
        var t = Runbook();
        t.Should().Contain("BL_SMOKE_RUNBOOK");
    }

    [Fact(DisplayName = Ns + " | references the signed BackupAttestationReceipt contract")]
    public void References_Attestation_Receipt_Contract()
    {
        var t = Runbook();
        t.Should().Contain("BackupAttestationReceipt");
        t.Should().Contain("cinema.backup.attestation.v1");
    }

    [Fact(DisplayName = Ns + " | reason-trace Ns is pinned (cinema.prelaunch.backupdr)")]
    public void Reason_Trace_Ns_Pinned()
        => Runbook().Should().Contain("cinema.prelaunch.backupdr");

    [Fact(DisplayName = Ns + " | quick-reference operator runbook section is present")]
    public void Operator_Quick_Reference_Present()
    {
        var t = Runbook();
        t.Should().Contain("Operator runbook — quick reference");
    }

    [Fact(DisplayName = Ns + " | Honest Deferrals section is present (truthful-verdicts vow)")]
    public void Honest_Deferrals_Section_Present()
    {
        var t = Runbook();
        t.Should().Contain("Honest Deferrals");
        t.Should().Contain("Automation deferred");
    }

    [Fact(DisplayName = Ns + " | the BackupAttestationReceipt source file exists at canonical path")]
    public void Attestation_Receipt_Source_Exists()
    {
        var path = Path.Combine(RepoRoot(),
            "src", "SharedLibrary", "Receipts", "BackupAttestationReceipt.cs");
        File.Exists(path).Should().BeTrue(Ns + "|attestation-source-missing|" + path);
    }
}
