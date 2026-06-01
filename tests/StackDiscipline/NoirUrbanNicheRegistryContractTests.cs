// Bharat Cinema OS · N20 Wave N20.2 — Niche-registry universality contract.
//
// Three facts:
//   1. `NoirUrbanNicheRegistry.cs` source contains ZERO forbidden
//      pilot-vocabulary tokens.
//   2. The new tenant exposes exactly the noir-urban niche on the
//      string-keyed surface, with neutral non-Hindu descriptors,
//      and returns empty on the enum-keyed surface.
//   3. The pre-existing T7 `BharatBootstrapNicheRegistry` STILL
//      surfaces all 8 enum niches on the enum-keyed API AND now
//      ALSO surfaces them on the string-keyed API under the
//      auto-bridged "enum:" prefix (proving the additive evolution
//      is byte-identical for the T7 path while extending reach).
//
// Ns: cinema.roster.niche.noir-urban.contract

using System.Linq;
using FluentAssertions;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.Roster.V1;
using Xunit;

namespace StackDiscipline;

public sealed class NoirUrbanNicheRegistryContractTests
{
    private const string Ns = "cinema.roster.niche.noir-urban.contract";

    [Fact(DisplayName = Ns + " | NoirUrban registry source is pilot-vocabulary-free")]
    public void NoirUrban_Source_Is_Pilot_Vocabulary_Free()
    {
        var path = System.IO.Path.Combine(RepoRoot(),
            "src", "SharedLibrary", "Intelligence", "Roster", "V1",
            "NoirUrbanNicheRegistry.cs");
        System.IO.File.Exists(path).Should().BeTrue(Ns + "|source-missing");

        var regex = new System.Text.RegularExpressions.Regex(
            @"\b(krishna|arjuna|kurukshetra|firstmovie|tier-a|tier-b|tier-c|" +
            @"T0[1-9]|T1[0-3]|peacock|chariot|gandiva|pitambara|vaijayanti|" +
            @"abhaya|shyama|jata|rudraksha|trishul|uttariya|mudra)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        var text = System.IO.File.ReadAllText(path);
        var match = regex.Match(text);
        match.Success.Should().BeFalse(
            Ns + "|noir-urban-must-be-pilot-free|found=" + match.Value);
    }

    [Fact(DisplayName = Ns + " | NoirUrban registry exposes the 'noir-urban' string key")]
    public void NoirUrban_Registry_Exposes_String_Key()
    {
        INicheRegistry r = new NoirUrbanNicheRegistry();

        r.AllNicheKeys.Should().ContainSingle(
            Ns + "|noir-urban-registry-must-expose-exactly-one-key");
        r.AllNicheKeys[0].Should().Be("noir-urban",
            Ns + "|noir-urban-key-must-be-stable");
        r.ContainsKey("noir-urban").Should().BeTrue(
            Ns + "|contains-key-must-be-true");

        var d = r.TryGetByKey("noir-urban");
        d.Should().NotBeNull(Ns + "|TryGetByKey-must-return-defaults");
        d!.DisplayName.Should().Be("Noir Urban",
            Ns + "|display-name-must-be-Noir-Urban");
        d.DefaultStoryAxisTag.Should().Be("T9-detective-rain-alley",
            Ns + "|default-story-axis-must-be-T9");
        d.ExpertPromptContext.Should().Contain("rain-slick",
            Ns + "|expert-context-must-name-noir-iconography");

        // Bridging contract: this tenant has NO enum niches.
        r.AllNiches.Should().BeEmpty(Ns + "|enum-surface-must-be-empty");
        r.TryGet(Niche.HinduPhilosophy).Should().BeNull(
            Ns + "|enum-lookup-must-return-null");
        r.Contains(Niche.HinduPhilosophy).Should().BeFalse(
            Ns + "|enum-contains-must-return-false");
    }

    [Fact(DisplayName = Ns + " | T7 BharatBootstrap registry surfaces enum niches on BOTH APIs (byte-identical enum surface + new bridged string surface)")]
    public void BharatBootstrap_Registry_Bridges_Enum_Niches_To_String_Keys()
    {
        INicheRegistry r = new BharatBootstrapNicheRegistry();

        // T7 enum-keyed contract UNCHANGED — all 8 bootstrap niches.
        r.AllNiches.Should().HaveCount(
            System.Enum.GetValues<Niche>().Length,
            Ns + "|enum-keyed-surface-must-be-byte-identical");
        r.TryGet(Niche.HinduPhilosophy).Should().NotBeNull(
            Ns + "|enum-lookup-must-still-work");
        r.Contains(Niche.IndianHistory).Should().BeTrue(
            Ns + "|enum-contains-must-still-work");

        // N20.2 bridged string-keyed surface — same 8 niches under
        // "enum:" prefix, no edits to BharatBootstrapNicheRegistry.cs.
        var bridgedKeys = r.AllNicheKeys;
        bridgedKeys.Should().HaveCount(
            System.Enum.GetValues<Niche>().Length,
            Ns + "|bridged-string-surface-must-mirror-enum-roster");
        bridgedKeys.Should().Contain("enum:HinduPhilosophy",
            Ns + "|bridged-key-prefix-must-be-stable");

        var bridged = r.TryGetByKey("enum:HinduPhilosophy");
        bridged.Should().NotBeNull(Ns + "|bridged-lookup-must-resolve");
        bridged!.NicheKey.Should().Be("enum:HinduPhilosophy",
            Ns + "|bridged-key-must-round-trip");
        bridged.DefaultStoryAxisTag
            .Should().Be(r.TryGet(Niche.HinduPhilosophy)!.DefaultStoryAxisTag,
                Ns + "|bridged-defaults-must-equal-enum-defaults");

        r.ContainsKey("noir-urban").Should().BeFalse(
            Ns + "|bootstrap-registry-must-not-know-noir-urban");
        r.TryGetByKey("noir-urban").Should().BeNull(
            Ns + "|bootstrap-registry-must-return-null-for-noir-urban");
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
