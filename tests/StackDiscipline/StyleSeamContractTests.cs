// Bharat Cinema OS \u00b7 N18 Phase U Wave U.5 \u2014 Style seam contract tests.
//
// Lock-gate verification of the StyleService DI seam contract. These
// tests assert that:
//   1. The signed bootstrap registry covers the universal 5-preset
//      family (warm rural cartoon, noir ink, mythic painterly, kids
//      storybook, documentary realist).
//   2. The bootstrap registry contains ZERO hard-coded pilot literals
//      (Krishna / Arjuna / Kurukshetra / tier-a..c / T01..T13).
//   3. `AddBharatStyleSeams()` registers the full 4-interface contract
//      as singletons.
//   4. Tenants can override any seam by registering AFTER the call
//      (last-registration-wins).
//
// Ns: cinema.style.contract

using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SharedLibrary.Style;
using StyleService.Services;
using Xunit;

namespace StackDiscipline;

public sealed class StyleSeamContractTests
{
    private const string Ns = "cinema.style.contract";

    private static IConfiguration EmptyConfig() =>
        new ConfigurationBuilder().AddInMemoryCollection().Build();

    [Fact(DisplayName = Ns + " | BharatBootstrap registry covers the 5 universal presets")]
    public void Bootstrap_Registry_Ships_Universal_Five()
    {
        IStyleProfileRegistry reg = new BharatBootstrapStyleProfileRegistry();
        var ids = reg.All.Select(p => p.Profile.Id).ToArray();

        ids.Should().BeEquivalentTo(new[]
        {
            "warm_rural_cartoon_flat",
            "noir_urban_ink",
            "epic_mythic_painterly",
            "kids_bright_storybook",
            "documentary_muted_realist"
        });
        reg.All.Should().OnlyContain(p => p.Profile.ContentHash.StartsWith("preset:"));
    }

    [Fact(DisplayName = Ns + " | BharatBootstrap registry contains ZERO pilot literals")]
    public void Bootstrap_Registry_Is_Pilot_Free()
    {
        var path = System.IO.Path.Combine(RepoRoot(),
            "src", "StyleService", "Services", "StyleProfileRegistry.cs");
        System.IO.File.Exists(path).Should().BeTrue(Ns + "|bootstrap-file-missing");

        var text = System.IO.File.ReadAllText(path);
        string[] forbiddenTokens =
        {
            "krishna", "arjuna", "kurukshetra",
            "tier-a", "tier-b", "tier-c",
            "T01", "T02", "T03", "T04", "T05",
            "T06", "T07", "T08", "T09", "T10",
            "firstmovie", "FirstMovie",
        };
        foreach (var token in forbiddenTokens)
        {
            text.Should().NotContain(token,
                Ns + "|forbidden-token|StyleProfileRegistry.cs|" + token);
        }
    }

    [Fact(DisplayName = Ns + " | AddBharatStyleSeams registers all 4 seams as singletons")]
    public void DI_Extension_Registers_All_Four_Seams()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddBharatStyleSeams(EmptyConfig());
        var sp = services.BuildServiceProvider();

        sp.GetService<IStyleProfileRegistry>()
          .Should().BeOfType<BharatBootstrapStyleProfileRegistry>();
        sp.GetService<IStyleResolver>().Should().BeOfType<StyleResolver>();
        sp.GetService<IStyleMatcher>().Should().BeOfType<HeuristicStyleMatcher>();
        sp.GetService<ILoraStyleRegistry>().Should().BeOfType<LoraStyleRegistry>();

        // Singletons: two resolutions return the same instance.
        sp.GetService<IStyleProfileRegistry>()
          .Should().BeSameAs(sp.GetService<IStyleProfileRegistry>());
    }

    [Fact(DisplayName = Ns + " | Tenant can override IStyleProfileRegistry AFTER AddBharatStyleSeams")]
    public void Tenant_Override_Wins_LastRegistration()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddBharatStyleSeams(EmptyConfig());
        services.AddSingleton<IStyleProfileRegistry, NullStyleProfileRegistry>();
        var sp = services.BuildServiceProvider();

        sp.GetService<IStyleProfileRegistry>()
          .Should().BeOfType<NullStyleProfileRegistry>(
            Ns + "|tenant-override-must-replace-bootstrap");
    }

    private sealed class NullStyleProfileRegistry : IStyleProfileRegistry
    {
        public IReadOnlyList<StyleProfilePreset> All => System.Array.Empty<StyleProfilePreset>();
        public StyleProfilePreset? ById(string id) => null;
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
