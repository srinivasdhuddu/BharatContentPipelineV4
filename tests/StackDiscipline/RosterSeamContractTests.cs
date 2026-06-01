// Bharat Cinema OS · P-CLEAN S5 — Roster seam contract tests.
//
// Lock-gate verification of the 5 protocol seam interfaces. These tests
// assert the Null* defaults are honest (no-data, no exceptions, no
// hard-coded narrative), and that `AddBharatRosterSeams()` registers
// the full 5-interface contract.
//
// Ns: cinema.roster.contract

using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using SharedLibrary.Intelligence.Roster.V1;
using Xunit;

namespace StackDiscipline;

public sealed class RosterSeamContractTests
{
    private const string Ns = "cinema.roster.contract";

    [Fact(DisplayName = Ns + " | NullCharacterRoster returns empty / honest no-data")]
    public void NullCharacterRoster_Is_Honest()
    {
        ICharacterRoster r = new NullCharacterRoster();
        r.AllCharacterIds.Should().BeEmpty();
        r.TryGet("anything").Should().BeNull();
        r.Contains("anything").Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | NullStoryRegistry returns empty / honest no-data")]
    public void NullStoryRegistry_Is_Honest()
    {
        IStoryRegistry r = new NullStoryRegistry();
        r.AllStoryIds.Should().BeEmpty();
        r.TryGet("T01").Should().BeNull();
        r.Contains("T01").Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | NullShotGraphEngine returns honest-default with reason-trace")]
    public void NullShotGraphEngine_Is_Honest()
    {
        IShotGraphEngine e = new NullShotGraphEngine();
        var sel = e.SelectEngine(formatOrdinal: 0, durationOrdinal: 1, channelOrdinal: 1);
        sel.IsHonestDefault.Should().BeTrue();
        sel.EngineId.Should().BeEmpty();
        sel.ReasonNs.Should().StartWith("cinema.shotgraph.engine|");
    }

    [Fact(DisplayName = Ns + " | NullFormatBudget returns null = no-policy")]
    public void NullFormatBudget_Is_Honest()
    {
        IFormatBudget b = new NullFormatBudget();
        b.TryGet(formatOrdinal: 0, durationOrdinal: 1).Should().BeNull();
    }

    [Fact(DisplayName = Ns + " | NullLeadCharacterRouter returns default route with reason-trace")]
    public void NullLeadCharacterRouter_Is_Honest()
    {
        ILeadCharacterRouter r = new NullLeadCharacterRouter();
        var d = r.Route(null);
        d.IsDefaultRoute.Should().BeTrue();
        d.RouteId.Should().Be("default");
        d.ReasonNs.Should().StartWith("cinema.routing.lead|");

        // Critical product-purity check: passing ANY character id (including
        // legacy POC names) must still return the SAME default route. There
        // must be NO Krishna/Arjuna/Narrator branch in the Null impl.
        var krishna = r.Route("krishna");
        var arjuna  = r.Route("arjuna");
        krishna.Should().Be(d);
        arjuna.Should().Be(d);
    }

    [Fact(DisplayName = Ns + " | AddBharatRosterSeams registers all 5 seams as singletons")]
    public void DI_Extension_Registers_All_Five_Seams()
    {
        var services = new ServiceCollection();
        services.AddBharatRosterSeams();
        var sp = services.BuildServiceProvider();

        sp.GetService<ICharacterRoster>().Should().BeOfType<NullCharacterRoster>();
        sp.GetService<IStoryRegistry>().Should().BeOfType<NullStoryRegistry>();
        sp.GetService<IShotGraphEngine>().Should().BeOfType<NullShotGraphEngine>();
        sp.GetService<IFormatBudget>().Should().BeOfType<NullFormatBudget>();
        sp.GetService<ILeadCharacterRouter>().Should().BeOfType<NullLeadCharacterRouter>();
        // N18 Phase U Wave U.4: 6th seam — real signed niche-defaults
        // registry (not Null). Tenants may override AFTER this call.
        sp.GetService<INicheRegistry>().Should().BeOfType<BharatBootstrapNicheRegistry>();

        // Singletons: two resolutions return the same instance.
        sp.GetService<ICharacterRoster>().Should().BeSameAs(sp.GetService<ICharacterRoster>());
    }

    [Fact(DisplayName = Ns + " | NullNicheRegistry returns null for every Niche")]
    public void NullNicheRegistry_Is_Honest()
    {
        INicheRegistry r = new NullNicheRegistry();
        r.AllNiches.Should().BeEmpty();
        foreach (SharedLibrary.Enums.Niche n in System.Enum.GetValues<SharedLibrary.Enums.Niche>())
        {
            r.TryGet(n).Should().BeNull();
            r.Contains(n).Should().BeFalse();
        }
    }

    [Fact(DisplayName = Ns + " | BharatBootstrapNicheRegistry covers every Niche with universal-default axes")]
    public void BharatBootstrapNicheRegistry_Covers_Every_Niche()
    {
        INicheRegistry r = new BharatBootstrapNicheRegistry();
        var allNiches = System.Enum.GetValues<SharedLibrary.Enums.Niche>();
        r.AllNiches.Should().BeEquivalentTo(allNiches);

        foreach (var n in allNiches)
        {
            var d = r.TryGet(n);
            d.Should().NotBeNull($"every Niche must resolve to defaults; missing {n}");
            d!.Niche.Should().Be(n);
            d.NicheSlug.Should().Be(n.ToString());
            d.DefaultStoryAxisTag.Should().Be("T0-universal-default",
                "U.4 contract: bootstrap defaults the story axis to the universal slot, NOT a pilot story");
            d.DefaultNativityAxisTag.Should().Be("N1-telugu");
            d.DefaultFormatAxisTag.Should().Be("F1-full-3d-runtime-cinema");
            d.ExpertPromptContext.Should().NotBeNullOrWhiteSpace(
                $"every Niche must carry an expert-prompt context; missing {n}");
            d.Hashtags.Should().NotBeEmpty($"every Niche must carry at least one hashtag; missing {n}");
        }
    }

    [Fact(DisplayName = Ns + " | seam interfaces contain ZERO hard-coded narrative tokens")]
    public void Seam_Source_Is_Narrative_Free()
    {
        // The seam file family lives at this canonical path. The whole
        // point of S5 is that NO hard-coded character / story / tier name
        // appears in any of these files. If anyone adds one in the future,
        // this gate breaks the build.
        var seamDir = System.IO.Path.Combine(RepoRoot(),
            "src", "SharedLibrary", "Intelligence", "Roster", "V1");
        System.IO.Directory.Exists(seamDir).Should().BeTrue(Ns + "|seam-dir-missing");

        string[] forbiddenTokens =
        {
            "krishna", "arjuna", "narrator", "kurukshetra",
            "bhagavad", "tier-a", "tier-b", "tier-c",
            "T01", "T02", "T03", "T04", "T05",
            "T06", "T07", "T08", "T09", "T10",
            "FirstMovie", "firstmovie",
        };

        foreach (var file in System.IO.Directory.EnumerateFiles(seamDir, "*.cs"))
        {
            var text = System.IO.File.ReadAllText(file);
            foreach (var token in forbiddenTokens)
            {
                // Allow tokens inside `//` test-context comments? No — be
                // strict. The seam files exist precisely so product code
                // never names a specific story. Any reference here is debt.
                text.Should().NotContain(token,
                    Ns + "|forbidden-token|" + System.IO.Path.GetFileName(file) + "|" + token);
            }
        }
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
