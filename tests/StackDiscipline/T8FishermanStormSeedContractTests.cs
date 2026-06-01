// Bharat Cinema OS · N19 Wave N19.2 — T8 Fisherman-Storm seed contract.
//
// Lock-gate verification that the second registered story plugs into
// the universal `IIntelSeedFactory` substrate without touching it:
//   1. `T8FishermanStormSeed.cs` source contains ZERO forbidden pilot
//      tokens (proves the substrate accepts a genre-different story).
//   2. The seed surface honours the IIntelSeed contract: 2 identities,
//      ≥ 1 scene, an asset graph rooted on its own job id.
//   3. Tenant override semantics work: setting `IntelSeedData.Default`
//      to the T8 factory surfaces T8 identities through the facade.
//      Test restores the bootstrap default on exit to keep the static
//      state clean for the rest of the suite.
//
// Ns: cinema.intel.seed.story.t8.contract

using System.Linq;
using FluentAssertions;
using SharedLibrary.Intelligence.Seed;
using SharedLibrary.Intelligence.Seed.Stories;
using Xunit;

namespace StackDiscipline;

public sealed class T8FishermanStormSeedContractTests
{
    private const string Ns = "cinema.intel.seed.story.t8.contract";

    [Fact(DisplayName = Ns + " | T8 seed source is pilot-vocabulary-free")]
    public void T8_Seed_Is_Pilot_Vocabulary_Free()
    {
        var path = System.IO.Path.Combine(RepoRoot(),
            "src", "SharedLibrary", "Intelligence", "Seed", "Stories",
            "T8FishermanStormSeed.cs");
        System.IO.File.Exists(path).Should().BeTrue(Ns + "|t8-seed-missing");

        var regex = new System.Text.RegularExpressions.Regex(
            @"\b(krishna|arjuna|kurukshetra|firstmovie|tier-a|tier-b|tier-c|" +
            @"T0[1-9]|T1[0-3]|peacock|chariot|gandiva|pitambara|vaijayanti|" +
            @"abhaya|shyama|jata|rudraksha|trishul|uttariya|mudra)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        var text = System.IO.File.ReadAllText(path);
        var match = regex.Match(text);
        match.Success.Should().BeFalse(
            Ns + "|t8-seed-must-be-pilot-free|found=" + match.Value);
    }

    [Fact(DisplayName = Ns + " | T8 seed exposes two identities and at least one scene")]
    public void T8_Seed_Has_Two_Identities_And_One_Scene()
    {
        var seed = new T8FishermanStormSeedFactory().Create();

        seed.SampleJobId.Should().Be(T8FishermanStormSeedFactory.CoastalSampleJobId,
            Ns + "|t8-job-id-must-be-coastal");
        seed.Identities.Should().HaveCount(2,
            Ns + "|t8-must-expose-two-identities");
        seed.Identities.Select(i => i.CharacterName)
            .Should().BeEquivalentTo(new[] { "Fisherman", "Child" },
                Ns + "|t8-identities-must-be-fisherman-and-child");
        seed.Scenes.Should().HaveCountGreaterThanOrEqualTo(1,
            Ns + "|t8-must-have-at-least-one-scene");

        var graph = seed.BuildAssetGraph();
        graph.JobId.Should().Be(T8FishermanStormSeedFactory.CoastalSampleJobId,
            Ns + "|t8-asset-graph-must-root-on-coastal-job");
        graph.Nodes.Should().NotBeEmpty(Ns + "|t8-asset-graph-must-not-be-empty");
    }

    [Fact(DisplayName = Ns + " | IntelSeedData.Default swap to T8 surfaces T8 identities")]
    public void IntelSeedData_Default_Swap_To_T8_Surfaces_T8_Identities()
    {
        var original = IntelSeedData.Default;
        try
        {
            IntelSeedData.Default = new T8FishermanStormSeedFactory();

            IntelSeedData.SampleJobId
                .Should().Be(T8FishermanStormSeedFactory.CoastalSampleJobId,
                    Ns + "|facade-job-id-must-follow-active-factory");
            IntelSeedData.Identities.Select(i => i.CharacterName)
                .Should().BeEquivalentTo(new[] { "Fisherman", "Child" },
                    Ns + "|facade-identities-must-follow-active-factory");
        }
        finally
        {
            IntelSeedData.Default = original;
        }

        // After restoration the facade must once again surface the
        // bootstrap pilot (T7) — proves the swap is fully reversible.
        IntelSeedData.Default.Should().BeSameAs(original,
            Ns + "|finally-block-must-restore-bootstrap");
    }

    private static string RepoRoot()
    {
        var dir = new System.IO.DirectoryInfo(System.AppContext.BaseDirectory);
        while (dir is not null &&
               !System.IO.File.Exists(System.IO.Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
        {
            dir = dir.Parent;
        }
        return dir?.FullName
            ?? throw new System.IO.DirectoryNotFoundException("repo-root-not-found");
    }
}
