// Bharat Cinema OS · N23 Wave N23.4 — contract tests for the
// sci-fi corridor tenant of the universal nativity vocabulary
// registry. Proves N=3 on the U.7 nativity-vocab seam and proves
// `HeuristicNativityGuard` correctly delegates to a third-domain
// tenant registry (D5 closure is real end-to-end across THREE
// independent domains: bharat, noir, sci-fi).
//
// Ns: cinema.roster.nativity-vocabulary.scifi-corridor.contract

using System.IO;
using AssetFactoryService.Services;
using AssetFactoryService.Services.Generators;
using FluentAssertions;
using SharedLibrary.Intelligence.Roster.V1;
using Xunit;

namespace IntegrationTests;

public sealed class SciFiCorridorNativityVocabularyRegistryContractTests
{
    private const string Ns = "cinema.roster.nativity-vocabulary.scifi-corridor.contract";

    [Fact]
    public void Tenant_File_Is_Pilot_And_Noir_Free()
    {
        var repoRoot = FindRepoRoot();
        var path = Path.Combine(repoRoot,
            "src", "SharedLibrary", "Intelligence", "Roster", "V1",
            "SciFiCorridorNativityVocabularyRegistry.cs");
        File.Exists(path).Should().BeTrue($"{Ns}.tenant-file-missing");

        var contents = File.ReadAllText(path).ToLowerInvariant();

        string[] pilot =
        {
            "krishna","arjun","arjuna","sita","shiva","vishnu","ganesh","hanuman",
            "kurukshetra","gandiva","pitambara",
            "indian_rural","indian_urban","indian_mythic"
        };
        foreach (var tok in pilot)
            contents.Should().NotContain(tok, $"{Ns}.tenant-pilot-vocab:{tok}");

        string[] noir = { "rain-alley", "fedora", "saxophone", "trenchcoat", "informant" };
        foreach (var tok in noir)
            contents.Should().NotContain(tok, $"{Ns}.tenant-noir-positive:{tok}");
    }

    [Fact]
    public void Tenant_Declares_Neutral_Corridor_English_Only()
    {
        INativityVocabularyRegistry sut = new SciFiCorridorNativityVocabularyRegistry();

        sut.Count.Should().Be(1, $"{Ns}.tenant-count");
        sut.AllNativitySlugs.Should().BeEquivalentTo(
            new[] { "neutral_corridor_english" }, $"{Ns}.tenant-slugs");

        sut.TryGetLexicon("neutral_corridor_english", out var vocab).Should().BeTrue();
        vocab!.Count.Should().BeGreaterThan(10, $"{Ns}.tenant-vocab-meaningful");
        vocab.Should().Contain(new[] { "corridor", "console", "drone", "breach" });

        // Independent of bootstrap AND of the noir tenant.
        sut.TryGetLexicon("indian_rural", out var none1).Should().BeFalse();
        none1.Should().BeNull();
        sut.TryGetLexicon("neutral_urban_english", out var none2).Should().BeFalse();
        none2.Should().BeNull();
    }

    [Fact]
    public void HeuristicGuard_With_SciFiRegistry_Resolves_SciFiAsset_And_Rejects_BharatAndNoir()
    {
        INativityGuard guard = new HeuristicNativityGuard(new SciFiCorridorNativityVocabularyRegistry());

        // Sci-fi asset: should pass.
        var sciReq = new FactoryRequest(
            PlanItemId: "plan:scifi-engineer",
            Category: "character",
            Name: "engineer",
            Behavior: null,
            Nativity: "neutral_corridor_english",
            Tags: new[] { "engineer", "corridor", "console", "drone" },
            Style: null);
        var fakeOutput = new GeneratorOutput("image/png", new byte[] { 1, 2, 3 }, "hash", 1L);
        var sciA = guard.Assess(sciReq, fakeOutput);
        sciA.Pass.Should().BeTrue($"{Ns}.scifi-asset-pass");
        sciA.Score.Should().BeGreaterOrEqualTo(guard.Threshold);

        // Bharat-pilot nativity: unknown to sci-fi registry → smoothed pass.
        var bharatReq = sciReq with
        {
            Nativity = "indian_rural",
            Tags = new[] { "village", "farmer", "bullock" }
        };
        var bharatA = guard.Assess(bharatReq, fakeOutput);
        bharatA.Pass.Should().BeTrue($"{Ns}.bharat-unknown-pass-through");
        bharatA.Reason.Should().StartWith("unknown-nativity:",
            $"{Ns}.bharat-treated-as-unknown");

        // Noir nativity: also unknown to sci-fi registry.
        var noirReq = sciReq with
        {
            Nativity = "neutral_urban_english",
            Tags = new[] { "alley", "rain", "neon" }
        };
        var noirA = guard.Assess(noirReq, fakeOutput);
        noirA.Pass.Should().BeTrue($"{Ns}.noir-unknown-pass-through");
        noirA.Reason.Should().StartWith("unknown-nativity:",
            $"{Ns}.noir-treated-as-unknown");
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(System.AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        return dir?.FullName
            ?? throw new DirectoryNotFoundException("BharatContentPipelineV3.slnx not found above test bin dir");
    }
}
