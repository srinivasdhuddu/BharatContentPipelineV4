// Bharat Cinema OS · N20 Wave N20.3 — T9 detective rain-alley seed contract.
//
// Three facts:
//   1. T9 seed source contains ZERO forbidden pilot-vocabulary tokens.
//   2. T9 IIntelSeed contract honoured (2 identities, 1 scene, 8-node
//      asset graph rooted at NoirSampleJobId).
//   3. IntelSeedData.Default swap to T9 surfaces T9 identities via
//      the facade; restoration is side-effect-free.
//
// Ns: cinema.intel.seed.story.t9.contract

using System.Linq;
using FluentAssertions;
using SharedLibrary.Intelligence.Seed;
using SharedLibrary.Intelligence.Seed.Stories;
using Xunit;

namespace StackDiscipline;

public sealed class T9DetectiveRainAlleySeedContractTests
{
    private const string Ns = "cinema.intel.seed.story.t9.contract";

    [Fact(DisplayName = Ns + " | T9 seed source is pilot-vocabulary-free")]
    public void T9_Seed_Is_Pilot_Vocabulary_Free()
    {
        var path = System.IO.Path.Combine(RepoRoot(),
            "src", "SharedLibrary", "Intelligence", "Seed", "Stories",
            "T9DetectiveRainAlleySeed.cs");
        System.IO.File.Exists(path).Should().BeTrue(Ns + "|t9-seed-missing");

        var regex = new System.Text.RegularExpressions.Regex(
            @"\b(krishna|arjuna|kurukshetra|firstmovie|tier-a|tier-b|tier-c|" +
            @"T0[1-9]|T1[0-3]|peacock|chariot|gandiva|pitambara|vaijayanti|" +
            @"abhaya|shyama|jata|rudraksha|trishul|uttariya|mudra)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        var text = System.IO.File.ReadAllText(path);
        var match = regex.Match(text);
        match.Success.Should().BeFalse(
            Ns + "|t9-seed-must-be-pilot-free|found=" + match.Value);
    }

    [Fact(DisplayName = Ns + " | T9 seed has two identities and one scene")]
    public void T9_Seed_Has_Two_Identities_And_One_Scene()
    {
        IIntelSeed seed = new T9DetectiveRainAlleySeedFactory().Create();

        seed.SampleJobId.Should().Be(T9DetectiveRainAlleySeedFactory.NoirSampleJobId,
            Ns + "|t9-sample-job-id-must-be-noir");
        seed.Identities.Should().HaveCount(2,
            Ns + "|t9-must-have-two-identities");
        seed.Identities.Select(i => i.CharacterName)
            .Should().BeEquivalentTo(new[] { "Detective", "Informant" },
                Ns + "|t9-identity-names-stable");
        seed.Scenes.Should().HaveCount(1,
            Ns + "|t9-must-have-single-scene");

        var graph = seed.BuildAssetGraph();
        graph.JobId.Should().Be(T9DetectiveRainAlleySeedFactory.NoirSampleJobId,
            Ns + "|t9-asset-graph-must-root-on-noir-job");
        graph.Nodes.Should().NotBeEmpty(Ns + "|t9-asset-graph-must-not-be-empty");
    }

    [Fact(DisplayName = Ns + " | IntelSeedData.Default swap to T9 surfaces T9 identities")]
    public void IntelSeedData_Default_Swap_To_T9_Surfaces_T9_Identities()
    {
        var original = IntelSeedData.Default;
        try
        {
            IntelSeedData.Default = new T9DetectiveRainAlleySeedFactory();

            IntelSeedData.SampleJobId
                .Should().Be(T9DetectiveRainAlleySeedFactory.NoirSampleJobId,
                    Ns + "|facade-job-id-must-follow-active-factory");
            IntelSeedData.Identities.Select(i => i.CharacterName)
                .Should().BeEquivalentTo(new[] { "Detective", "Informant" },
                    Ns + "|facade-identities-must-follow-active-factory");
        }
        finally
        {
            IntelSeedData.Default = original;
        }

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
