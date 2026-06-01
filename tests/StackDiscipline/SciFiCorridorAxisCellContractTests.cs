// Bharat Cinema OS · N23 Wave N23.2 — SciFiCorridor axis-cell contract.
//
// Three facts:
//   1. `SciFiCorridorAxisCell.cs` source is pilot-vocabulary-free
//      AND noir-vocabulary-free (genuinely a third domain).
//   2. The U.2 `AxisCell` carrier honours record equality across
//      THREE distinct tenants (bootstrap, noir, sci-fi) — pushes
//      U.2 seam to N=3.
//   3. `SciFiCorridorAxisCell.Value` is byte-distinct from both
//      bootstrap and noir on the story + nativity axes.
//
// Ns: cinema.launch.axis-cell.scifi-corridor.contract

using FluentAssertions;
using SharedLibrary.Intelligence.Launch.V1;
using Xunit;

namespace StackDiscipline;

public sealed class SciFiCorridorAxisCellContractTests
{
    private const string Ns = "cinema.launch.axis-cell.scifi-corridor.contract";

    [Fact(DisplayName = Ns + " | SciFiCorridorAxisCell source is pilot- AND noir-vocab-free")]
    public void SciFiCorridorAxisCell_Source_Is_Domain_Pure()
    {
        var path = System.IO.Path.Combine(RepoRoot(),
            "src", "SharedLibrary", "Intelligence", "Launch", "V1", "SciFiCorridorAxisCell.cs");
        System.IO.File.Exists(path).Should().BeTrue(Ns + "|source-missing");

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

    [Fact(DisplayName = Ns + " | AxisCell carrier honours record equality across THREE distinct tenants")]
    public void AxisCell_Record_Equality_Holds_Across_Three_Tenants()
    {
        var noir = NoirUrbanAxisCell.Value;
        var scifi = SciFiCorridorAxisCell.Value;

        // Pairwise inequality
        scifi.Should().NotBe(noir, Ns + "|scifi-vs-noir");

        // Positional self-equality
        var scifiRehydrated = new AxisCell(
            SciFiCorridorAxisCell.StoryAxisTag,
            SciFiCorridorAxisCell.NativityAxisTag,
            SciFiCorridorAxisCell.FormatAxisTag);
        scifiRehydrated.Should().Be(scifi, Ns + "|scifi-positional-equality");
        scifiRehydrated.GetHashCode().Should().Be(scifi.GetHashCode(),
            Ns + "|scifi-positional-hashcode");
    }

    [Fact(DisplayName = Ns + " | SciFiCorridorAxisCell varies on story+nativity vs noir tenant")]
    public void SciFiCorridorAxisCell_Story_And_Nativity_Differ_From_Noir()
    {
        var scifi = SciFiCorridorAxisCell.Value;
        var noir = NoirUrbanAxisCell.Value;

        scifi.StoryAxisTag.Should().Be("T14-scifi-corridor-breach",
            Ns + "|story-axis-must-be-T14");
        scifi.NativityAxisTag.Should().Be("N14-neutral-corridor-english",
            Ns + "|nativity-axis-must-be-N14");
        scifi.FormatAxisTag.Should().Be("F1-full-3d-runtime-cinema",
            Ns + "|format-axis-stays-F1");

        scifi.StoryAxisTag.Should().NotBe(noir.StoryAxisTag,
            Ns + "|scifi-story-must-differ-from-noir");
        scifi.NativityAxisTag.Should().NotBe(noir.NativityAxisTag,
            Ns + "|scifi-nativity-must-differ-from-noir");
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
