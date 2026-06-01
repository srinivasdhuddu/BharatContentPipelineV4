// Bharat Cinema OS · N23 Wave N23.2 — SciFiCorridor niche-registry contract.
//
// Three facts:
//   1. `SciFiCorridorNicheRegistry.cs` source contains zero pilot
//      AND zero noir vocabulary (third domain, truly independent).
//   2. The sci-fi tenant exposes exactly the "scifi-corridor" key
//      on the string-keyed surface and empty on the enum-keyed.
//   3. The U.4 seam now holds at N=3 (bootstrap + noir + sci-fi)
//      with three mutually disjoint string-key sets.
//
// Ns: cinema.roster.niche.scifi-corridor.contract

using System.Linq;
using FluentAssertions;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.Roster.V1;
using Xunit;

namespace StackDiscipline;

public sealed class SciFiCorridorNicheRegistryContractTests
{
    private const string Ns = "cinema.roster.niche.scifi-corridor.contract";

    [Fact(DisplayName = Ns + " | SciFiCorridor registry source is pilot-free AND noir-free")]
    public void SciFiCorridor_Source_Is_Domain_Pure()
    {
        var path = System.IO.Path.Combine(RepoRoot(),
            "src", "SharedLibrary", "Intelligence", "Roster", "V1",
            "SciFiCorridorNicheRegistry.cs");
        System.IO.File.Exists(path).Should().BeTrue(Ns + "|source-missing");

        var text = System.IO.File.ReadAllText(path).ToLowerInvariant();

        string[] pilot = {
            "krishna","arjun","arjuna","sita","shiva","vishnu","ganesh","hanuman",
            "kurukshetra","gandiva","pitambara"
        };
        foreach (var t in pilot)
            text.Should().NotContain(t, Ns + "|pilot-token:" + t);

        // Allow the substring "noir" inside the explicit "No noir-
        // detective tropes" negative descriptor — that's a contract
        // that the registry REJECTS noir, not includes it. So we
        // check for *positive* noir tokens only.
        string[] noir = { "rain-alley","fedora","saxophone","trenchcoat","informant" };
        foreach (var t in noir)
            text.Should().NotContain(t, Ns + "|noir-positive-token:" + t);
    }

    [Fact(DisplayName = Ns + " | SciFiCorridor registry exposes the 'scifi-corridor' string key")]
    public void SciFiCorridor_Registry_Exposes_String_Key()
    {
        INicheRegistry r = new SciFiCorridorNicheRegistry();

        r.AllNicheKeys.Should().ContainSingle(
            Ns + "|scifi-registry-must-expose-exactly-one-key");
        r.AllNicheKeys[0].Should().Be("scifi-corridor",
            Ns + "|scifi-key-must-be-stable");
        r.ContainsKey("scifi-corridor").Should().BeTrue();
        r.ContainsKey("noir-urban").Should().BeFalse(
            Ns + "|scifi-must-not-claim-noir-key");

        var defaults = r.TryGetByKey("scifi-corridor");
        defaults.Should().NotBeNull();
        defaults!.DisplayName.Should().Be("Sci-Fi Corridor");
        defaults.DefaultStoryAxisTag.Should().Be("T14-scifi-corridor-breach");
        defaults.DefaultNativityAxisTag.Should().Be("N14-neutral-corridor-english");
        defaults.DefaultFormatAxisTag.Should().Be("F1-full-3d-runtime-cinema");
        defaults.Hashtags.Should().NotBeEmpty();

        // Enum-keyed surface empty (this tenant is string-keyed only).
        r.AllNiches.Should().BeEmpty();
        foreach (Niche n in System.Enum.GetValues<Niche>())
        {
            r.Contains(n).Should().BeFalse(Ns + "|enum-keyed-empty:" + n);
            r.TryGet(n).Should().BeNull();
        }
    }

    [Fact(DisplayName = Ns + " | U.4 seam holds N=3 with three disjoint string keys")]
    public void U4_Seam_Holds_N3_With_Three_Disjoint_String_Keys()
    {
        INicheRegistry bootstrap = new BharatBootstrapNicheRegistry();
        INicheRegistry noir = new NoirUrbanNicheRegistry();
        INicheRegistry scifi = new SciFiCorridorNicheRegistry();

        // String-key sets pairwise disjoint
        var bootKeys = bootstrap.AllNicheKeys.ToHashSet();
        var noirKeys = noir.AllNicheKeys.ToHashSet();
        var scifiKeys = scifi.AllNicheKeys.ToHashSet();

        bootKeys.Overlaps(noirKeys).Should().BeFalse(Ns + "|bootstrap-vs-noir-disjoint");
        noirKeys.Overlaps(scifiKeys).Should().BeFalse(Ns + "|noir-vs-scifi-disjoint");
        scifiKeys.Overlaps(bootKeys).Should().BeFalse(Ns + "|scifi-vs-bootstrap-disjoint");

        // Cross-registry isolation: none of the tenants claims another
        // tenant's key (proves no accidental wildcard registry).
        bootstrap.ContainsKey("scifi-corridor").Should().BeFalse();
        noir.ContainsKey("scifi-corridor").Should().BeFalse();
        scifi.ContainsKey("noir-urban").Should().BeFalse();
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
