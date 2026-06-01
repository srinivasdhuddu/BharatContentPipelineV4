// E6.A1 — Asset Library Reality Inventory lint.
//
// Parses docs/E6_ASSET_INVENTORY.md and asserts the honest-scope contract:
//   1. Every (kind, tier) cell carries one of three verdicts:
//        HasRealCorpus | StubOnly | NotApplicable
//   2. Every StubOnly cell has a non-empty PLANNED_ACTION.
//   3. Every value in V1 AssetKind (6) has ≥1 row across all tiers.
//   4. Every value in V2 AssetKind3D (11) has ≥1 row across all tiers.
//   5. File is sealed (frontmatter `sealed: true`).
//
// Ns: cinema.assets.real.inventory
// Charter rules honoured: §5 reason-trace (every failure echoes Ns + row),
// §6 sealed records (InventoryRow), §7 pure-static (Parser).
//
// Run filter:
//   dotnet test --filter "FullyQualifiedName~RealInventoryLint"

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Contracts.Asset.V1;
using SharedLibrary.Intelligence.Assets.V2;
using Xunit;

namespace IntegrationTests.AssetLibrary;

[Trait("Phase", "Real-A1")]
public class RealInventoryLintTests
{
    private const string Ns = "cinema.assets.real.inventory";
    private const string InventoryRelPath = "docs/E6_ASSET_INVENTORY.md";

    private static readonly ImmutableHashSet<string> ValidVerdicts =
        ImmutableHashSet.Create(StringComparer.Ordinal,
            "HasRealCorpus", "StubOnly", "NotApplicable");

    private sealed record InventoryRow(string Kind, string Tier, string Verdict, string PlannedAction, int LineNumber, string Block);

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
        {
            dir = dir.Parent;
        }
        if (dir is null) throw new InvalidOperationException($"{Ns}|repo-root-not-found");
        return dir.FullName;
    }

    private static string InventoryPath() => Path.Combine(FindRepoRoot(), InventoryRelPath);

    private static ImmutableArray<InventoryRow> ParseAllRows()
    {
        var path = InventoryPath();
        File.Exists(path).Should().BeTrue($"{Ns}|inventory-missing|path={path}");
        var lines = File.ReadAllLines(path);
        var rows = ImmutableArray.CreateBuilder<InventoryRow>();
        string? currentBlock = null;
        for (int i = 0; i < lines.Length; i++)
        {
            var raw = lines[i];
            var trimmed = raw.Trim();
            if (trimmed.StartsWith("```inventory-v1", StringComparison.Ordinal))
            {
                currentBlock = "v1";
                continue;
            }
            if (trimmed.StartsWith("```inventory-v2", StringComparison.Ordinal))
            {
                currentBlock = "v2";
                continue;
            }
            if (trimmed.StartsWith("```", StringComparison.Ordinal))
            {
                currentBlock = null;
                continue;
            }
            if (currentBlock is null) continue;
            if (trimmed.Length == 0) continue;
            if (trimmed.StartsWith("KIND", StringComparison.Ordinal)) continue; // header
            var parts = raw.Split('|');
            parts.Length.Should().Be(4, $"{Ns}|malformed-row|line={i + 1}|raw='{raw}'");
            var kind = parts[0].Trim();
            var tier = parts[1].Trim();
            var verdict = parts[2].Trim();
            var planned = parts[3].Trim();
            rows.Add(new InventoryRow(kind, tier, verdict, planned, i + 1, currentBlock));
        }
        return rows.ToImmutable();
    }

    [Fact]
    public void Inventory_File_Exists_AndIsSealed()
    {
        var path = InventoryPath();
        File.Exists(path).Should().BeTrue($"{Ns}|inventory-missing|path={path}");
        var text = File.ReadAllText(path);
        text.Should().Contain("sealed: true", $"{Ns}|inventory-not-sealed");
        text.Should().Contain("ns: cinema.assets.real.inventory", $"{Ns}|ns-mismatch");
    }

    [Fact]
    public void EveryRow_Carries_One_Of_Three_Verdicts()
    {
        var rows = ParseAllRows();
        rows.Length.Should().BeGreaterThan(0, $"{Ns}|no-rows-parsed");
        foreach (var row in rows)
        {
            ValidVerdicts.Contains(row.Verdict).Should().BeTrue(
                $"{Ns}|invalid-verdict|line={row.LineNumber}|kind={row.Kind}|tier={row.Tier}|verdict={row.Verdict}");
        }
    }

    [Fact]
    public void EveryStubOnlyRow_HasNonEmpty_PlannedAction()
    {
        var rows = ParseAllRows();
        foreach (var row in rows.Where(r => r.Verdict == "StubOnly"))
        {
            row.PlannedAction.Should().NotBeNullOrWhiteSpace(
                $"{Ns}|stub-without-plan|line={row.LineNumber}|kind={row.Kind}|tier={row.Tier}");
            row.PlannedAction.Should().StartWith("A4:",
                $"{Ns}|stub-plan-not-a4|line={row.LineNumber}|kind={row.Kind}|tier={row.Tier}|plan={row.PlannedAction}");
        }
    }

    [Fact]
    public void EveryNotApplicableRow_HasNonEmpty_Reason()
    {
        // NotApplicable rows still need a non-empty justification.
        var rows = ParseAllRows();
        foreach (var row in rows.Where(r => r.Verdict == "NotApplicable"))
        {
            row.PlannedAction.Should().NotBeNullOrWhiteSpace(
                $"{Ns}|na-without-reason|line={row.LineNumber}|kind={row.Kind}|tier={row.Tier}");
        }
    }

    [Fact]
    public void EveryV1AssetKind_HasAtLeastOne_InventoryRow()
    {
        var rows = ParseAllRows().Where(r => r.Block == "v1").ToList();
        foreach (var k in Enum.GetValues<AssetKind>())
        {
            rows.Any(r => string.Equals(r.Kind, k.ToString(), StringComparison.Ordinal))
                .Should().BeTrue($"{Ns}|v1-kind-missing|kind={k}");
        }
    }

    [Fact]
    public void EveryV2AssetKind3D_HasAtLeastOne_InventoryRow()
    {
        var rows = ParseAllRows().Where(r => r.Block == "v2").ToList();
        foreach (var k in Enum.GetValues<AssetKind3D>())
        {
            rows.Any(r => string.Equals(r.Kind, k.ToString(), StringComparison.Ordinal))
                .Should().BeTrue($"{Ns}|v2-kind-missing|kind={k}");
        }
    }

    [Theory]
    [InlineData("Tier-A")]
    [InlineData("Tier-B")]
    [InlineData("Tier-C")]
    [InlineData("Tier-D")]
    [InlineData("Tier-E")]
    public void EveryV1Kind_Has_VerdictFor_Tier(string tier)
    {
        var rows = ParseAllRows().Where(r => r.Block == "v1").ToList();
        foreach (var k in Enum.GetValues<AssetKind>())
        {
            rows.Any(r => string.Equals(r.Kind, k.ToString(), StringComparison.Ordinal)
                          && string.Equals(r.Tier, tier, StringComparison.Ordinal))
                .Should().BeTrue($"{Ns}|v1-kind-tier-cell-missing|kind={k}|tier={tier}");
        }
    }

    [Theory]
    [InlineData("Tier-C")]
    [InlineData("Tier-E")]
    public void EveryV2Kind3D_Has_VerdictFor_3DTier(string tier)
    {
        // AssetKind3D is 3D-only — applies to Tier-C and Tier-E.
        var rows = ParseAllRows().Where(r => r.Block == "v2").ToList();
        foreach (var k in Enum.GetValues<AssetKind3D>())
        {
            rows.Any(r => string.Equals(r.Kind, k.ToString(), StringComparison.Ordinal)
                          && string.Equals(r.Tier, tier, StringComparison.Ordinal))
                .Should().BeTrue($"{Ns}|v2-kind-tier-cell-missing|kind={k}|tier={tier}");
        }
    }

    [Fact]
    public void Inventory_Has_HonestTake_Section()
    {
        var text = File.ReadAllText(InventoryPath());
        text.Should().Contain("Honest take", $"{Ns}|missing-honest-section");
        // Until A4 lands, NOTHING should be HasRealCorpus.  This guard
        // catches accidental optimism.
        var rows = ParseAllRows();
        rows.Any(r => r.Verdict == "HasRealCorpus")
            .Should().BeFalse($"{Ns}|premature-real-claim|A4 has not landed yet");
    }
}
