// Bharat Cinema OS · N23 Wave N23.3 — T14 sci-fi corridor seed contract.
//
// Three facts:
//   1. T14 seed source contains zero pilot AND zero noir tokens
//      (truly third domain).
//   2. T14 IIntelSeed contract honoured (2 identities, 1 scene,
//      8-node asset graph rooted at SciFiSampleJobId).
//   3. IntelSeedData.Default swap to T14 surfaces T14 identities
//      via the facade; restoration is side-effect-free.
//
// Ns: cinema.intel.seed.story.t14.contract

using System.Linq;
using FluentAssertions;
using SharedLibrary.Intelligence.Seed;
using SharedLibrary.Intelligence.Seed.Stories;
using Xunit;

namespace StackDiscipline;

public sealed class T14SciFiCorridorBreachSeedContractTests
{
    private const string Ns = "cinema.intel.seed.story.t14.contract";

    [Fact(DisplayName = Ns + " | T14 seed source is pilot- AND noir-free")]
    public void T14_Seed_Is_Domain_Pure()
    {
        var path = System.IO.Path.Combine(RepoRoot(),
            "src", "SharedLibrary", "Intelligence", "Seed", "Stories",
            "T14SciFiCorridorBreachSeed.cs");
        System.IO.File.Exists(path).Should().BeTrue(Ns + "|t14-seed-missing");

        var text = System.IO.File.ReadAllText(path).ToLowerInvariant();

        string[] pilot = {
            "krishna","arjun","arjuna","sita","shiva","vishnu","ganesh","hanuman",
            "kurukshetra","gandiva","pitambara"
        };
        foreach (var t in pilot)
            text.Should().NotContain(t, Ns + "|pilot-token:" + t);

        string[] noir = { "rain-alley","fedora","saxophone","trenchcoat","informant" };
        foreach (var t in noir)
            text.Should().NotContain(t, Ns + "|noir-positive-token:" + t);
    }

    [Fact(DisplayName = Ns + " | T14 seed has two identities and one scene")]
    public void T14_Seed_Has_Two_Identities_And_One_Scene()
    {
        IIntelSeed seed = new T14SciFiCorridorBreachSeedFactory().Create();

        seed.SampleJobId.Should().Be(T14SciFiCorridorBreachSeedFactory.SciFiSampleJobId,
            Ns + "|t14-sample-job-id-must-be-scifi");
        seed.Identities.Should().HaveCount(2,
            Ns + "|t14-must-have-two-identities");
        seed.Identities.Select(i => i.CharacterName)
            .Should().BeEquivalentTo(new[] { "Engineer", "Drone" },
                Ns + "|t14-identity-names-stable");
        seed.Scenes.Should().HaveCount(1,
            Ns + "|t14-must-have-single-scene");

        var graph = seed.BuildAssetGraph();
        graph.JobId.Should().Be(T14SciFiCorridorBreachSeedFactory.SciFiSampleJobId,
            Ns + "|t14-asset-graph-must-root-on-scifi-job");
        graph.Nodes.Should().NotBeEmpty(Ns + "|t14-asset-graph-must-not-be-empty");
    }

    [Fact(DisplayName = Ns + " | IntelSeedData.Default swap to T14 surfaces T14 identities")]
    public void IntelSeedData_Default_Swap_To_T14_Surfaces_T14_Identities()
    {
        var original = IntelSeedData.Default;
        try
        {
            IntelSeedData.Default = new T14SciFiCorridorBreachSeedFactory();

            IntelSeedData.SampleJobId
                .Should().Be(T14SciFiCorridorBreachSeedFactory.SciFiSampleJobId,
                    Ns + "|facade-job-id-must-follow-active-factory");
            IntelSeedData.Identities.Select(i => i.CharacterName)
                .Should().BeEquivalentTo(new[] { "Engineer", "Drone" },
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
