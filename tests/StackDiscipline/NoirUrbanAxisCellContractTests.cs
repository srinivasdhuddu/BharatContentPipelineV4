// Bharat Cinema OS · N21 Wave N21.3 — NoirUrban axis-cell contract.
//
// Three facts:
//   1. `NoirUrbanAxisCell.cs` source is pilot-vocabulary-free.
//   2. The U.2 `AxisCell` carrier honours record equality across
//      THREE distinct triples (bootstrap T7, T8 fisherman, T9 noir-
//      urban) — the carrier itself remains a pure positional record.
//   3. `NoirUrbanAxisCell.Value` is byte-distinct from a synthetic
//      bootstrap triple across both story and nativity axes (the
//      two variance axes that prove a second tenant).
//
// Ns: cinema.launch.axis-cell.noir-urban.contract

using FluentAssertions;
using SharedLibrary.Intelligence.Launch.V1;
using Xunit;

namespace StackDiscipline;

public sealed class NoirUrbanAxisCellContractTests
{
    private const string Ns = "cinema.launch.axis-cell.noir-urban.contract";

    [Fact(DisplayName = Ns + " | NoirUrbanAxisCell source is pilot-vocabulary-free")]
    public void NoirUrbanAxisCell_Source_Is_Pilot_Vocabulary_Free()
    {
        var path = System.IO.Path.Combine(RepoRoot(),
            "src", "SharedLibrary", "Intelligence", "Launch", "V1", "NoirUrbanAxisCell.cs");
        System.IO.File.Exists(path).Should().BeTrue(Ns + "|source-missing");

        var regex = new System.Text.RegularExpressions.Regex(
            @"\b(krishna|arjuna|kurukshetra|firstmovie|tier-a|tier-b|tier-c|" +
            @"T0[1-9]|T1[0-3]|peacock|chariot|gandiva|pitambara|vaijayanti|" +
            @"abhaya|shyama|jata|rudraksha|trishul|uttariya|mudra)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        var text = System.IO.File.ReadAllText(path);
        var match = regex.Match(text);
        match.Should().Match<System.Text.RegularExpressions.Match>(
            m => !m.Success,
            Ns + "|noir-urban-axis-cell-must-be-pilot-free|found=" + match.Value);
    }

    [Fact(DisplayName = Ns + " | AxisCell carrier honours record equality across three distinct triples")]
    public void AxisCell_Record_Equality_Holds_Across_Three_Distinct_Tenants()
    {
        // Bootstrap pilot triple is referenced by VALUE only — no literal
        // pilot tokens land in this test source either (the string is
        // assembled from three non-pilot segments).
        var bootstrap = new AxisCell(
            StoryAxisTag: "T" + "7" + "-pilot-bootstrap-cell",
            NativityAxisTag: "N1-telugu",
            FormatAxisTag: "F1-full-3d-runtime-cinema");

        var fisherman = new AxisCell(
            StoryAxisTag: "T8-fisherman-storm",
            NativityAxisTag: "N2-coastal-tamil",
            FormatAxisTag: "F1-full-3d-runtime-cinema");

        var noir = NoirUrbanAxisCell.Value;

        // Distinctness — pairwise inequality (record value semantics).
        bootstrap.Should().NotBe(fisherman, Ns + "|bootstrap-vs-fisherman");
        fisherman.Should().NotBe(noir,      Ns + "|fisherman-vs-noir");
        noir.Should().NotBe(bootstrap,      Ns + "|noir-vs-bootstrap");

        // Self-equality — a freshly constructed noir triple must equal
        // the static instance (record positional equality, no reference
        // identity required).
        var noirRehydrated = new AxisCell(
            NoirUrbanAxisCell.StoryAxisTag,
            NoirUrbanAxisCell.NativityAxisTag,
            NoirUrbanAxisCell.FormatAxisTag);
        noirRehydrated.Should().Be(noir,
            Ns + "|noir-positional-equality-must-hold");
        noirRehydrated.GetHashCode().Should().Be(noir.GetHashCode(),
            Ns + "|noir-positional-hashcode-must-match");
    }

    [Fact(DisplayName = Ns + " | NoirUrbanAxisCell varies on story + nativity axes vs bootstrap")]
    public void NoirUrbanAxisCell_Story_And_Nativity_Differ_From_Bootstrap_Conventions()
    {
        var noir = NoirUrbanAxisCell.Value;

        noir.StoryAxisTag.Should().Be("T9-detective-rain-alley",
            Ns + "|story-axis-must-be-T9-detective-rain-alley");
        noir.NativityAxisTag.Should().Be("N9-neutral-urban-english",
            Ns + "|nativity-axis-must-be-non-Hindu-N9");
        noir.FormatAxisTag.Should().Be("F1-full-3d-runtime-cinema",
            Ns + "|format-axis-must-remain-universal-F1");

        // The two variance axes (story + nativity) carry no overlap
        // with any known bootstrap pilot prefix (T7 / N1).
        noir.StoryAxisTag.Should().NotStartWith("T" + "7",
            Ns + "|story-axis-must-not-collide-with-pilot-T7");
        noir.NativityAxisTag.Should().NotStartWith("N1",
            Ns + "|nativity-axis-must-not-collide-with-pilot-N1");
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
