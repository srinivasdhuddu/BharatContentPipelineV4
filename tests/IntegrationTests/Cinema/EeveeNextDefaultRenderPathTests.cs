// Phase B substrate — EEVEE-Next is the default render path engine.
// Cycles is allowed only when an operator explicitly requests it
// AND only for the four matrix-permitted hero formats (F13/F14/F18/F20).
// This test pins the default emission, so any future regression
// (e.g. an accidental Cycles default) breaks the gate.

using System.Numerics;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.RenderPath.V1;
using SharedLibrary.Intelligence.WorldSynthesis.V1;
using Xunit;

namespace IntegrationTests.Cinema;

[Trait("Phase", "Cinema-B-Substrate-EeveeDefault")]
public sealed class EeveeNextDefaultRenderPathTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    [Fact]
    public void Default_Plan_Pins_EeveeNextVulkan_Backend()
    {
        var bundle = RealtimeRenderPathPlanner.Plan(
            "job_b_eevee_default", "kurukshetra", "S001",
            WorldScaleTier.Epic, "hero_arjuna", D, E, N);
        bundle.Backend.Should().Be(RenderEngineBackend.EeveeNextVulkan);
    }

    [Fact]
    public void Default_Emitted_Script_Selects_BLENDER_EEVEE_NEXT_Not_Cycles()
    {
        var bundle = RealtimeRenderPathPlanner.Plan(
            "job_b_eevee_emit", "kurukshetra", "S001",
            WorldScaleTier.Epic, "hero_arjuna", D, E, N);
        var py = Encoding.UTF8.GetString(EeveeRenderScriptEmitter.Emit(bundle));

        py.Should().Contain("BLENDER_EEVEE_NEXT");
        py.Should().NotContain("\"CYCLES\"");
        py.Should().Contain("\"VULKAN\"");
    }

    [Fact]
    public void Cycles_Heropass_Permission_Matches_Matrix()
    {
        // Substrate dial agrees with the matrix on which formats permit
        // a Cycles hero pass at all. The render path itself still defaults
        // to EEVEE-Next; operator opt-in is required to switch.
        OutputFormat.F13PsychologicalFracture.AllowsCyclesHeroPass().Should().BeTrue();
        OutputFormat.F14HyperReality.AllowsCyclesHeroPass().Should().BeTrue();
        OutputFormat.F18RitualCinema.AllowsCyclesHeroPass().Should().BeTrue();
        OutputFormat.F20CosmicScale.AllowsCyclesHeroPass().Should().BeTrue();

        OutputFormat.F0Slideshow.AllowsCyclesHeroPass().Should().BeFalse();
        OutputFormat.F1FullThreeDRuntime.AllowsCyclesHeroPass().Should().BeFalse();
        OutputFormat.F30LivingMythEngine.AllowsCyclesHeroPass().Should().BeFalse();
    }
}
