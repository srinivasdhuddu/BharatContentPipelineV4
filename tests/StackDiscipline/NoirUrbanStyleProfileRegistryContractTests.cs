// Bharat Cinema OS · N21 Wave N21.2 — NoirUrban style-profile tenant contract.
//
// Three facts:
//   1. `NoirUrbanStyleProfileRegistry.cs` source contains ZERO
//      forbidden pilot-vocabulary tokens.
//   2. The tenant exposes exactly one preset (`"noir_urban_rain_alley_v1"`)
//      whose NicheAffinity references the N20.2 string-keyed
//      `"noir-urban"` niche slug — bootstrap registry source untouched.
//   3. `AddBharatStyleSeams()` + a subsequent
//      `services.AddSingleton<IStyleProfileRegistry, NoirUrbanStyleProfileRegistry>()`
//      registration produces a service provider where the resolved
//      `IStyleProfileRegistry` is the NoirUrban tenant — proving the
//      U.5 seam reaches N=2 via the EXISTING last-registration-wins
//      DI semantic.
//
// Ns: cinema.style.noir-urban.contract

using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SharedLibrary.Style;
using StyleService.Services;
using Xunit;

namespace StackDiscipline;

public sealed class NoirUrbanStyleProfileRegistryContractTests
{
    private const string Ns = "cinema.style.noir-urban.contract";

    private static IConfiguration EmptyConfig() =>
        new ConfigurationBuilder().AddInMemoryCollection().Build();

    [Fact(DisplayName = Ns + " | NoirUrban style registry source is pilot-vocabulary-free")]
    public void NoirUrban_Source_Is_Pilot_Vocabulary_Free()
    {
        var path = System.IO.Path.Combine(RepoRoot(),
            "src", "StyleService", "Services", "NoirUrbanStyleProfileRegistry.cs");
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
            Ns + "|noir-urban-style-must-be-pilot-free|found=" + match.Value);
    }

    [Fact(DisplayName = Ns + " | NoirUrban registry exposes exactly one preset bound to the 'noir-urban' niche slug")]
    public void NoirUrban_Registry_Exposes_NoirUrban_Preset_Bound_To_String_Keyed_Niche()
    {
        IStyleProfileRegistry r = new NoirUrbanStyleProfileRegistry();

        r.All.Should().ContainSingle(
            Ns + "|noir-urban-registry-must-expose-exactly-one-preset");
        var preset = r.All[0];
        preset.Profile.Id.Should().Be(NoirUrbanStyleProfileRegistry.NoirUrbanPresetId,
            Ns + "|preset-id-must-be-stable");
        preset.Profile.ArtStyle.Should().Be("noir_cinematic",
            Ns + "|art-style-must-be-noir-cinematic");
        preset.NicheAffinity.Should().Contain("noir-urban",
            Ns + "|niche-affinity-must-target-N20.2-string-keyed-noir-urban");
        preset.SignatureTags.Should().Contain("detective",
            Ns + "|signature-tags-must-include-detective");

        r.ById(NoirUrbanStyleProfileRegistry.NoirUrbanPresetId)
            .Should().NotBeNull(Ns + "|ById-lookup-must-resolve");
        r.ById("warm_rural_cartoon_flat")
            .Should().BeNull(Ns + "|ById-lookup-must-not-cross-resolve-bootstrap-presets");
    }

    [Fact(DisplayName = Ns + " | AddBharatStyleSeams + NoirUrban override produces NoirUrban as the resolved IStyleProfileRegistry")]
    public void Tenant_Override_Wins_With_NoirUrban_Registry()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddBharatStyleSeams(EmptyConfig());
        services.AddSingleton<IStyleProfileRegistry, NoirUrbanStyleProfileRegistry>();
        var sp = services.BuildServiceProvider();

        var resolved = sp.GetService<IStyleProfileRegistry>();
        resolved.Should().BeOfType<NoirUrbanStyleProfileRegistry>(
            Ns + "|noir-urban-tenant-must-replace-bootstrap");
        resolved!.All.Should().ContainSingle(
            Ns + "|resolved-tenant-must-expose-single-noir-preset");
        resolved.All[0].Profile.Id
            .Should().Be(NoirUrbanStyleProfileRegistry.NoirUrbanPresetId,
                Ns + "|resolved-tenant-preset-id-must-be-noir-urban");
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
