// P1.6.1 — Role-taxonomy lint: every prod controller must carry a
// [Authorize(Roles = BharatRoles.<Tier>)] attribute drawn from the locked
// 5-tier CSV constants on BharatRoles. Reason-trace Ns: cinema.prelaunch.auth.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using FluentAssertions;
using SharedLibrary.Security;
using Xunit;

namespace IntegrationTests.Security;

[Trait("Phase", "Prelaunch-P1.6.1-ControllerRoles")]
public sealed class ControllerRoleLintTests
{
    public const string Ns = "cinema.prelaunch.auth";

    private static readonly string[] KnownTiers =
    [
        nameof(BharatRoles.ViewerOrAbove),
        nameof(BharatRoles.ReviewerOrAbove),
        nameof(BharatRoles.EditorOrAbove),
        nameof(BharatRoles.OperatorOrAbove),
        nameof(BharatRoles.AdminOnly),
    ];

    private static readonly Regex RoleAttr =
        new(@"\[Authorize\s*\(\s*Roles\s*=\s*BharatRoles\.(?<tier>\w+)\s*\)\s*\]",
            RegexOptions.Compiled);

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException(Ns + "|repo-root-not-found");
    }

    private static IEnumerable<string> ControllerFiles()
    {
        var src = Path.Combine(RepoRoot(), "src");
        return Directory.EnumerateFiles(src, "*Controller.cs", SearchOption.AllDirectories)
            .Where(p => p.IndexOf(Path.DirectorySeparatorChar + "Controllers" + Path.DirectorySeparatorChar,
                                  StringComparison.OrdinalIgnoreCase) >= 0)
            .Where(p => p.IndexOf(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar,
                                  StringComparison.OrdinalIgnoreCase) < 0
                     && p.IndexOf(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar,
                                  StringComparison.OrdinalIgnoreCase) < 0)
            .Where(p => File.ReadAllText(p).Contains("[ApiController]"));
    }

    private static IReadOnlyDictionary<string, string> ControllerToTier()
    {
        var dict = new Dictionary<string, string>();
        foreach (var f in ControllerFiles())
        {
            var m = RoleAttr.Match(File.ReadAllText(f));
            if (m.Success) dict[f] = m.Groups["tier"].Value;
        }
        return dict;
    }

    [Fact(DisplayName = "cinema.prelaunch.auth | every prod controller has [Authorize(Roles = BharatRoles.<Tier>)]")]
    public void Every_Controller_Has_RoleAware_Authorize()
    {
        var files = ControllerFiles().ToArray();
        files.Should().HaveCount(74, Ns + "|controller-count-drift");

        var bare = files.Where(f =>
        {
            var src = File.ReadAllText(f);
            return !RoleAttr.IsMatch(src);
        }).Select(f => Path.GetFileName(f)).ToArray();

        bare.Should().BeEmpty(Ns + "|controllers-missing-role-attribute: " + string.Join(", ", bare));
    }

    [Fact(DisplayName = "cinema.prelaunch.auth | every controller role draws from BharatRoles tier constants")]
    public void Every_Controller_Role_Is_Known_Tier()
    {
        var unknown = ControllerToTier()
            .Where(kvp => !KnownTiers.Contains(kvp.Value, StringComparer.Ordinal))
            .Select(kvp => $"{Path.GetFileName(kvp.Key)}={kvp.Value}")
            .ToArray();

        unknown.Should().BeEmpty(Ns + "|unknown-role-tier: " + string.Join(", ", unknown));
    }

    [Fact(DisplayName = "cinema.prelaunch.auth | no bare [Authorize] (without Roles=) remains on controllers")]
    public void No_Bare_Authorize_On_Controllers()
    {
        var bareRx = new Regex(@"(?m)^\s*\[Authorize\]\s*$", RegexOptions.Compiled);
        var bad = ControllerFiles()
            .Where(f => bareRx.IsMatch(File.ReadAllText(f)))
            .Select(Path.GetFileName)
            .ToArray();

        bad.Should().BeEmpty(Ns + "|bare-authorize-survivor: " + string.Join(", ", bad));
    }

    [Fact(DisplayName = "cinema.prelaunch.auth | BharatRoles exposes 5 CSV tier constants with hierarchy")]
    public void BharatRoles_Exposes_Five_Tier_Constants()
    {
        BharatRoles.ViewerOrAbove  .Should().Be("Viewer,Reviewer,Editor,Operator,Admin");
        BharatRoles.ReviewerOrAbove.Should().Be("Reviewer,Editor,Operator,Admin");
        BharatRoles.EditorOrAbove  .Should().Be("Editor,Operator,Admin");
        BharatRoles.OperatorOrAbove.Should().Be("Operator,Admin");
        BharatRoles.AdminOnly      .Should().Be("Admin");
    }

    [Fact(DisplayName = "cinema.prelaunch.auth | every tier is exercised at least once across the 74 controllers")]
    public void Distribution_Covers_Every_Tier()
    {
        var tiers = ControllerToTier().Values.Distinct(StringComparer.Ordinal).ToArray();
        foreach (var t in KnownTiers)
            tiers.Should().Contain(t, Ns + "|tier-unused: " + t);
    }

    private static IReadOnlyDictionary<string, IReadOnlyList<string>> TiersByFileName()
    {
        return ControllerToTier()
            .GroupBy(kvp => Path.GetFileName(kvp.Key), StringComparer.Ordinal)
            .ToDictionary(g => g.Key,
                          g => (IReadOnlyList<string>)g.Select(x => x.Value).Distinct(StringComparer.Ordinal).ToArray(),
                          StringComparer.Ordinal);
    }

    private static void AssertAllMatch(IReadOnlyDictionary<string, IReadOnlyList<string>> map,
                                       string fileName, string expectedTier, string failTag)
    {
        map.Should().ContainKey(fileName, Ns + "|expected-controller-missing: " + fileName);
        map[fileName].Should().OnlyContain(t => t == expectedTier,
            Ns + "|" + failTag + ": " + fileName + " -> " + string.Join(",", map[fileName]));
    }

    [Fact(DisplayName = "cinema.prelaunch.auth | privacy/cost/CIL/reflection/multiverse controllers are AdminOnly")]
    public void Sensitive_Controllers_Are_AdminOnly()
    {
        var map = TiersByFileName();

        var expectAdmin = new[]
        {
            "PrivacyLedgerController.cs",
            "CostController.cs",
            "CILBusController.cs",
            "CilFlowController.cs",
            "ConductAndTraceController.cs",
            "ReflectionController.cs",
            "MultiverseController.cs",
            "ParallaxController.cs",
            "ErseController.cs",
            "RumController.cs",
        };

        foreach (var name in expectAdmin)
            AssertAllMatch(map, name, nameof(BharatRoles.AdminOnly), "sensitive-controller-not-admin");
    }

    [Fact(DisplayName = "cinema.prelaunch.auth | review/approval controllers are ReviewerOrAbove")]
    public void Review_And_Approval_Are_ReviewerOrAbove()
    {
        var map = TiersByFileName();
        AssertAllMatch(map, "ReviewController.cs",   nameof(BharatRoles.ReviewerOrAbove), "review-not-reviewer");
        AssertAllMatch(map, "ApprovalController.cs", nameof(BharatRoles.ReviewerOrAbove), "approval-not-reviewer");
    }

    [Fact(DisplayName = "cinema.prelaunch.auth | stats/receipts/manifest views are ViewerOrAbove")]
    public void Read_Only_Views_Are_ViewerOrAbove()
    {
        var map = TiersByFileName();
        foreach (var name in new[] { "StatsController.cs", "ReceiptsController.cs",
                                     "ReceiptsHubController.cs", "AssetManifestsController.cs" })
            AssertAllMatch(map, name, nameof(BharatRoles.ViewerOrAbove), "read-only-not-viewer");
    }

    [Fact(DisplayName = "cinema.prelaunch.auth | YouTube publish + RenderQueue + Pipeline are OperatorOrAbove")]
    public void Publish_And_Pipeline_Are_OperatorOrAbove()
    {
        var map = TiersByFileName();
        foreach (var name in new[] { "YouTubeController.cs", "RenderQueueController.cs",
                                     "PipelineController.cs", "PublishProvenanceController.cs",
                                     "FinalAcceptanceController.cs" })
            AssertAllMatch(map, name, nameof(BharatRoles.OperatorOrAbove), "operator-controller-misclassified");
    }

    [Fact(DisplayName = "cinema.prelaunch.auth | every controller imports SharedLibrary.Security")]
    public void Every_Controller_Imports_SharedLibrary_Security()
    {
        var missing = ControllerFiles()
            .Where(f => !File.ReadAllText(f).Contains("using SharedLibrary.Security"))
            .Select(Path.GetFileName)
            .ToArray();

        missing.Should().BeEmpty(Ns + "|controllers-missing-namespace-using: " + string.Join(", ", missing));
    }

    [Fact(DisplayName = "cinema.prelaunch.auth | hierarchy CSV is non-empty and consistent")]
    public void Hierarchy_Csv_Is_Consistent()
    {
        BharatRoles.AdminOnly.Split(',').Should().BeEquivalentTo(new[] { "Admin" });

        BharatRoles.OperatorOrAbove.Split(',').Should()
            .Contain(BharatRoles.AdminOnly.Split(','),
                     Ns + "|operator-csv-missing-admin");

        BharatRoles.ViewerOrAbove.Split(',').Should()
            .HaveCount(BharatRoles.All.Count,
                       Ns + "|viewer-csv-cardinality-drift");
    }

    [Fact(DisplayName = "cinema.prelaunch.auth | controller-to-tier map count equals discovered controller count")]
    public void Map_Coverage_Equals_Controller_Count()
    {
        var dict   = ControllerToTier();
        var files  = ControllerFiles().ToArray();
        dict.Should().HaveCount(files.Length,
            Ns + "|controller-coverage-gap (" + dict.Count + "/" + files.Length + ")");
    }

    [Fact(DisplayName = "cinema.prelaunch.auth | distribution snapshot matches locked taxonomy")]
    public void Distribution_Matches_Locked_Snapshot()
    {
        var counts = ControllerToTier().Values
            .GroupBy(v => v, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);

        // Locked at 2026-05-14: 4 viewer + 2 reviewer + 37 editor + 21 operator + 10 admin = 74.
        counts.GetValueOrDefault(nameof(BharatRoles.ViewerOrAbove)).Should().Be(4,
            Ns + "|viewer-count-drift");
        counts.GetValueOrDefault(nameof(BharatRoles.ReviewerOrAbove)).Should().Be(2,
            Ns + "|reviewer-count-drift");
        counts.GetValueOrDefault(nameof(BharatRoles.EditorOrAbove)).Should().Be(37,
            Ns + "|editor-count-drift");
        counts.GetValueOrDefault(nameof(BharatRoles.OperatorOrAbove)).Should().Be(21,
            Ns + "|operator-count-drift");
        counts.GetValueOrDefault(nameof(BharatRoles.AdminOnly)).Should().Be(10,
            Ns + "|admin-count-drift");
    }
}
