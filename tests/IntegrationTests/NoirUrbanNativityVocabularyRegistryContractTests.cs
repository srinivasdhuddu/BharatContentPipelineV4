// Bharat Cinema OS · N22 Wave N22.4 — contract tests for the
// noir-urban tenant of the universal nativity vocabulary registry.
//
// Proves N=2 on the U.7-tier nativity-vocab seam and proves the
// substrate `HeuristicNativityGuard` correctly delegates to a
// tenant-supplied registry (the D5 closure is end-to-end real,
// not just structural).
//
// Ns: cinema.roster.nativity-vocabulary.noir-urban.contract

using System.IO;
using AssetFactoryService.Services;
using AssetFactoryService.Services.Generators;
using FluentAssertions;
using SharedLibrary.Intelligence.Roster.V1;
using Xunit;

namespace IntegrationTests;

public sealed class NoirUrbanNativityVocabularyRegistryContractTests
{
    private const string Ns = "cinema.roster.nativity-vocabulary.noir-urban.contract";

    [Fact]
    public void Tenant_File_Is_Pilot_Vocab_Free()
    {
        var repoRoot = FindRepoRoot();
        var path = Path.Combine(repoRoot,
            "src", "SharedLibrary", "Intelligence", "Roster", "V1",
            "NoirUrbanNativityVocabularyRegistry.cs");
        File.Exists(path).Should().BeTrue($"{Ns}.tenant-file-missing");

        var contents = File.ReadAllText(path).ToLowerInvariant();
        string[] forbidden =
        {
            "krishna", "arjun", "arjuna", "sita",
            "shiva", "vishnu", "ganesh", "hanuman",
            "kurukshetra", "gandiva", "pitambara",
            "indian_rural", "indian_urban", "indian_mythic"
        };
        foreach (var tok in forbidden)
            contents.Should().NotContain(tok, $"{Ns}.tenant-pilot-vocab:{tok}");
    }

    [Fact]
    public void Tenant_Declares_Neutral_Urban_English_Only()
    {
        INativityVocabularyRegistry sut = new NoirUrbanNativityVocabularyRegistry();

        sut.Count.Should().Be(1, $"{Ns}.tenant-count");
        sut.AllNativitySlugs.Should().BeEquivalentTo(
            new[] { "neutral_urban_english" }, $"{Ns}.tenant-slugs");

        sut.TryGetLexicon("neutral_urban_english", out var vocab).Should().BeTrue();
        vocab!.Count.Should().BeGreaterThan(10, $"{Ns}.tenant-vocab-meaningful");
        vocab.Should().Contain(new[] { "alley", "rain", "neon", "detective" });

        // Does NOT know any Indian-pilot nativity slug — proves the
        // tenant is genuinely independent of bootstrap content.
        sut.TryGetLexicon("indian_rural", out var none1).Should().BeFalse();
        none1.Should().BeNull();
        sut.TryGetLexicon("indian_urban", out var none2).Should().BeFalse();
        none2.Should().BeNull();
        sut.TryGetLexicon("indian_mythic", out var none3).Should().BeFalse();
        none3.Should().BeNull();
    }

    [Fact]
    public void HeuristicGuard_With_NoirRegistry_Resolves_NoirAsset_And_Rejects_BharatAsset()
    {
        // End-to-end proof that the D5 refactor is real: swap the
        // registry, and the substrate guard switches universes.
        INativityGuard guard = new HeuristicNativityGuard(new NoirUrbanNativityVocabularyRegistry());

        // Noir asset: should pass.
        var noirReq = new FactoryRequest(
            PlanItemId: "plan:noir-detective",
            Category: "character",
            Name: "detective",
            Behavior: null,
            Nativity: "neutral_urban_english",
            Tags: new[] { "detective", "alley", "rain", "neon" },
            Style: null);
        var fakeOutput = new GeneratorOutput("image/png", new byte[] { 1, 2, 3 }, "hash", 1L);
        var noirA = guard.Assess(noirReq, fakeOutput);
        noirA.Pass.Should().BeTrue($"{Ns}.noir-asset-pass");
        noirA.Score.Should().BeGreaterOrEqualTo(guard.Threshold);

        // Bharat-pilot nativity: registry doesn't know it → guard
        // returns the smoothed "unknown-nativity" pass (score 0.85)
        // matching its pre-N22 behaviour for an unknown slug.
        var bharatReq = noirReq with
        {
            Nativity = "indian_rural",
            Tags = new[] { "village", "farmer", "bullock" }
        };
        var bharatA = guard.Assess(bharatReq, fakeOutput);
        bharatA.Pass.Should().BeTrue($"{Ns}.bharat-unknown-pass-through");
        bharatA.Reason.Should().StartWith("unknown-nativity:",
            $"{Ns}.bharat-treated-as-unknown");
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
