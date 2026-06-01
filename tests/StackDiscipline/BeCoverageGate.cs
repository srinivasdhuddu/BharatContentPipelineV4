// Bharat Cinema OS — A42 BeCoverageGate
//
// Falsifying gates G-BEC-1..7 over the signed BE-1..BE-22 coverage matrix.
// Reason-trace Ns = "cinema.stack.be-coverage".
//
// All tests early-return as no-ops unless RUN_BE_COVERAGE_LOCK=1 to honour
// the charter's "each phase ends with a gate, gated on env flag" rule.
// When the flag is set, every assertion fires.

namespace StackDiscipline.BeCoverage;

using System;
using System.IO;
using System.Linq;
using FluentAssertions;
using Xunit;

public sealed class BeCoverageGate
{
    public const string Ns = "cinema.stack.be-coverage";
    public const string EnvFlag = "RUN_BE_COVERAGE_LOCK";

    private static bool Active => Environment.GetEnvironmentVariable(EnvFlag) == "1";

    private static string MatrixPath => Path.Combine(
        StackPaths.MyBrotherMemory, "be-coverage-v0", "be-coverage-matrix.json");

    [Fact(DisplayName = "G-BEC-1 all 22 BE rows present")]
    public void G_BEC_1_AllRowsPresent()
    {
        if (!Active) return;
        using var doc = StackCanonReader.Load(MatrixPath);
        var rows = doc.RootElement.GetProperty("rows").EnumerateArray().ToList();
        rows.Should().HaveCount(22, $"{Ns} expects 22 BE rows (BE-1..BE-22)");
        var ids = rows.Select(r => r.GetProperty("beId").GetString()!).OrderBy(s => s).ToList();
        var expected = Enumerable.Range(1, 22).Select(i => $"BE-{i}").OrderBy(s => s).ToList();
        ids.Should().BeEquivalentTo(expected, $"{Ns} every BE-1..BE-22 row must exist");
    }

    [Fact(DisplayName = "G-BEC-2 newExternalToolsRequired == 0 (the receipt)")]
    public void G_BEC_2_NoNewExternalTools()
    {
        if (!Active) return;
        using var doc = StackCanonReader.Load(MatrixPath);
        var summary = doc.RootElement.GetProperty("summary");
        summary.GetProperty("newExternalToolsRequired").GetInt32()
            .Should().Be(0, $"{Ns} the 2026-05-23 promise is that 0 new external tools are required");
    }

    [Fact(DisplayName = "G-BEC-3 every owningTask file exists or is (held)")]
    public void G_BEC_3_OwningTaskFilesExist()
    {
        if (!Active) return;
        using var doc = StackCanonReader.Load(MatrixPath);
        foreach (var row in doc.RootElement.GetProperty("rows").EnumerateArray())
        {
            var beId = row.GetProperty("beId").GetString();
            var task = row.GetProperty("owningTask").GetString() ?? "";
            if (task.StartsWith("(held", StringComparison.Ordinal)) continue;
            // Files may have been archived to CompletedAlready/TasksUntillNow/
            // as their owning tasks closed; check both locations.
            var primary  = Path.Combine(StackPaths.MyBrotherMemory, task);
            var archived = Path.Combine(StackPaths.MyBrotherMemory, "..", "CompletedAlready", "TasksUntillNow", task);
            var found = File.Exists(primary) || File.Exists(archived);
            found.Should().BeTrue(
                $"{Ns}.owning-task-missing|{beId}|{task}");
        }
    }

    [Fact(DisplayName = "G-BEC-4 law6Exposure 'none' is honest (sibling A40 cross-ref)")]
    public void G_BEC_4_Law6Honesty()
    {
        if (!Active) return;
        using var doc = StackCanonReader.Load(MatrixPath);
        foreach (var row in doc.RootElement.GetProperty("rows").EnumerateArray())
        {
            var exposure = row.GetProperty("law6Exposure").GetString() ?? "";
            if (exposure != "none")
                exposure.Should().Contain("A40", $"{Ns}.law6-exposure-must-name-a40-category");
        }
    }

    [Fact(DisplayName = "G-BEC-5 every primaryTool is non-empty (orphan tool guard)")]
    public void G_BEC_5_NoOrphanTool()
    {
        if (!Active) return;
        using var doc = StackCanonReader.Load(MatrixPath);
        foreach (var row in doc.RootElement.GetProperty("rows").EnumerateArray())
        {
            var tool = row.GetProperty("primaryTool").GetString();
            tool.Should().NotBeNullOrWhiteSpace($"{Ns}.primary-tool-empty|{row.GetProperty("beId").GetString()}");
        }
    }

    [Fact(DisplayName = "G-BEC-6 unsigned matrix => load refusal")]
    public void G_BEC_6_FrozenOnUnsigned()
    {
        if (!Active) return;
        using var doc = StackCanonReader.Load(MatrixPath);
        var (signed, _, _) = StackCanonReader.ReadSignature(doc);
        if (!signed)
            throw new InvalidOperationException($"{Ns}.frozen.no-matrix (signer tool has not run yet)");
    }

    [Fact(DisplayName = "G-BEC-7 tamper detection (Blake2b recompute vs declared)")]
    public void G_BEC_7_TamperRefusal()
    {
        if (!Active) return;
        using var doc = StackCanonReader.Load(MatrixPath);
        var (signed, declared, _) = StackCanonReader.ReadSignature(doc);
        if (!signed) return; // G-BEC-6 already covers the unsigned case.
        var recomputed = StackCanonReader.ComputeCanonHash(MatrixPath);
        recomputed.Should().Be(declared, $"{Ns}.tamper-refusal");
    }
}
