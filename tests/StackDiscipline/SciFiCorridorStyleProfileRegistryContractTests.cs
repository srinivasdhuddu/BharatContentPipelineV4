// Bharat Cinema OS · N23 Wave N23.2 — SciFiCorridor style-profile tenant contract.
//
// Three facts:
//   1. `SciFiCorridorStyleProfileRegistry.cs` source is pilot-free
//      AND positive-noir-token-free (third domain, truly independent).
//   2. The tenant exposes exactly one preset (scifi_corridor_breach_v1)
//      whose NicheAffinity references the N23.2 "scifi-corridor" slug.
//   3. AddBharatStyleSeams + sci-fi override produces sci-fi as the
//      resolved IStyleProfileRegistry — same last-registration-wins
//      DI semantic that noir uses.
//
// Ns: cinema.style.scifi-corridor.contract

using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SharedLibrary.Style;
using StyleService.Services;
using Xunit;

namespace StackDiscipline;

public sealed class SciFiCorridorStyleProfileRegistryContractTests
{
    private const string Ns = "cinema.style.scifi-corridor.contract";

    private static IConfiguration EmptyConfig() =>
        new ConfigurationBuilder().AddInMemoryCollection().Build();

    [Fact(DisplayName = Ns + " | SciFiCorridor style registry source is pilot-free AND noir-free")]
    public void SciFiCorridor_Source_Is_Domain_Pure()
    {
        var path = System.IO.Path.Combine(RepoRoot(),
            "src", "StyleService", "Services", "SciFiCorridorStyleProfileRegistry.cs");
        System.IO.File.Exists(path).Should().BeTrue(Ns + "|source-missing");

        var text = System.IO.File.ReadAllText(path).ToLowerInvariant();

        string[] pilot = {
            "krishna","arjun","arjuna","sita","shiva","vishnu","ganesh","hanuman",
            "kurukshetra","gandiva","pitambara"
        };
        foreach (var t in pilot)
            text.Should().NotContain(t, Ns + "|pilot-token:" + t);

        string[] noir = { "fedora","saxophone","trenchcoat","informant","rain-alley" };
        foreach (var t in noir)
            text.Should().NotContain(t, Ns + "|noir-positive-token:" + t);
    }

    [Fact(DisplayName = Ns + " | SciFiCorridor registry exposes exactly one preset bound to 'scifi-corridor'")]
    public void SciFiCorridor_Registry_Exposes_SciFi_Preset_Bound_To_String_Keyed_Niche()
    {
        IStyleProfileRegistry r = new SciFiCorridorStyleProfileRegistry();

        r.All.Should().ContainSingle(
            Ns + "|scifi-registry-must-expose-exactly-one-preset");
        var preset = r.All[0];
        preset.Profile.Id.Should().Be(SciFiCorridorStyleProfileRegistry.SciFiCorridorPresetId);
        preset.Profile.ArtStyle.Should().Be("scifi_industrial");
        preset.Profile.ColorPalette.Should().Be("cyan_amber_warning");
        preset.NicheAffinity.Should().Contain("scifi-corridor",
            Ns + "|niche-affinity-must-target-scifi-corridor");
        preset.NicheAffinity.Should().NotContain("noir-urban",
            Ns + "|niche-affinity-must-not-target-noir");
        preset.SignatureTags.Should().Contain("engineer");
        preset.SignatureTags.Should().Contain("drone");

        r.ById(SciFiCorridorStyleProfileRegistry.SciFiCorridorPresetId).Should().NotBeNull();
        r.ById("noir_urban_rain_alley_v1").Should().BeNull(
            Ns + "|ById-lookup-must-not-cross-resolve-noir-preset");
    }

    [Fact(DisplayName = Ns + " | AddBharatStyleSeams + SciFi override resolves SciFi as IStyleProfileRegistry")]
    public void Tenant_Override_Wins_With_SciFiCorridor_Registry()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddBharatStyleSeams(EmptyConfig());
        services.AddSingleton<IStyleProfileRegistry, SciFiCorridorStyleProfileRegistry>();
        var sp = services.BuildServiceProvider();

        var resolved = sp.GetService<IStyleProfileRegistry>();
        resolved.Should().BeOfType<SciFiCorridorStyleProfileRegistry>(
            Ns + "|scifi-tenant-must-replace-bootstrap");
        resolved!.All.Should().ContainSingle();
        resolved.All[0].Profile.Id.Should().Be(
            SciFiCorridorStyleProfileRegistry.SciFiCorridorPresetId);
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
