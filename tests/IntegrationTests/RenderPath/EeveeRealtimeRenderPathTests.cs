// RCOS-L8.5 — EEVEE Next realtime render path integration gate.

using System;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.RenderPath.V1;
using SharedLibrary.Intelligence.WorldSynthesis.V1;
using Xunit;

namespace IntegrationTests.RenderPath;

[Trait("Phase", "RenderPath-L8.5")]
public sealed class EeveeRealtimeRenderPathTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string JobId = "job_kan_355_renderpath_test";
    private const string WorldId = "kurukshetra";
    private const string ShotId = "S001";
    private const string Hero = "hero_arjuna";

    [Theory]
    [InlineData(WorldScaleTier.Intimate)]
    [InlineData(WorldScaleTier.Epic)]
    [InlineData(WorldScaleTier.Cosmic)]
    public void Plan_Produces_Signed_Realtime_Bundle_For_Each_Tier(WorldScaleTier tier)
    {
        var b = RealtimeRenderPathPlanner.Plan(JobId, WorldId, ShotId, tier, Hero, D, E, N);

        b.Schema.Should().Be(RealtimeRenderPathBundle.SchemaTag);
        b.EnginePinVersion.Should().Be("blender-4.5");
        b.Backend.Should().Be(RenderEngineBackend.EeveeNextVulkan);
        b.Color.ViewTransform.Should().Be(ViewTransform.AgX);
        b.Color.DisplayDevice.Should().Be(DisplayDevice.Rec709);

        b.Lights.Should().Contain(l => l.Role == HeroLightRole.Key);
        b.Lights.Should().Contain(l => l.Role == HeroLightRole.Fill);
        b.Lights.Should().Contain(l => l.Role == HeroLightRole.Rim);
        b.Lights.Should().Contain(l => l.Role == HeroLightRole.Hdri);

        b.LookDev.RaycastNprContour.Should().BeTrue();
        b.LookDev.MultiScatterSss.Should().BeTrue();

        b.RealtimeAccepted.Should().BeTrue();
        b.Budget.MeetsRealtime.Should().BeTrue();
        b.Budget.WarmCacheFrameMillis.Should().BeLessThanOrEqualTo(b.Budget.TargetFrameMillis);

        b.PathHashBlake2b.Should().HaveLength(64);
        b.RenderScriptHashBlake2b.Should().HaveLength(64);
        RenderPathBundleSigner.Verify(b, E, N).Should().BeTrue();
    }

    [Fact]
    public void Plan_Is_Byte_Deterministic_On_Replay()
    {
        var a = RealtimeRenderPathPlanner.Plan(JobId, WorldId, ShotId, WorldScaleTier.Epic, Hero, D, E, N);
        var b = RealtimeRenderPathPlanner.Plan(JobId, WorldId, ShotId, WorldScaleTier.Epic, Hero, D, E, N);
        a.PathHashBlake2b.Should().Be(b.PathHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
        a.RenderScriptHashBlake2b.Should().Be(b.RenderScriptHashBlake2b);
    }

    [Fact]
    public void Tampered_Backend_Breaks_Verify()
    {
        var b = RealtimeRenderPathPlanner.Plan(JobId, WorldId, ShotId, WorldScaleTier.Epic, Hero, D, E, N);
        var tampered = b with { Backend = RenderEngineBackend.EeveeNextOpenGl };
        RenderPathBundleSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tampered_Light_Temperature_Breaks_Verify()
    {
        var b = RealtimeRenderPathPlanner.Plan(JobId, WorldId, ShotId, WorldScaleTier.Epic, Hero, D, E, N);
        var bumped = b.Lights[0] with { TemperatureKelvin = b.Lights[0].TemperatureKelvin + 1 };
        var lights = b.Lights.SetItem(0, bumped);
        var tampered = b with { Lights = lights };
        RenderPathBundleSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tampered_RealtimeAccepted_Flag_Breaks_Verify()
    {
        var b = RealtimeRenderPathPlanner.Plan(JobId, WorldId, ShotId, WorldScaleTier.Epic, Hero, D, E, N);
        var tampered = b with { RealtimeAccepted = false };
        RenderPathBundleSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tampered_Script_Hash_Breaks_Verify()
    {
        var b = RealtimeRenderPathPlanner.Plan(JobId, WorldId, ShotId, WorldScaleTier.Epic, Hero, D, E, N);
        var tampered = b with { RenderScriptHashBlake2b = new string('0', 64) };
        RenderPathBundleSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Signer_Refuses_Bundle_Missing_Hero_Key_Light()
    {
        var b = RealtimeRenderPathPlanner.Plan(JobId, WorldId, ShotId, WorldScaleTier.Epic, Hero, D, E, N);
        // Strip the Key role light.
        var unsigned = b with
        {
            Lights = b.Lights.RemoveAll(l => l.Role == HeroLightRole.Key),
            PathHashBlake2b = "",
            SignatureHex = "",
        };
        Action act = () => RenderPathBundleSigner.Sign(unsigned, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*hero-key-missing*");
    }

    [Fact]
    public void Signer_Refuses_Budget_Exceeded_Bundle()
    {
        var b = RealtimeRenderPathPlanner.Plan(JobId, WorldId, ShotId, WorldScaleTier.Epic, Hero, D, E, N);
        var blown = b.Budget with { WarmCacheFrameMillis = b.Budget.TargetFrameMillis + 50 };
        var unsigned = b with { Budget = blown, RealtimeAccepted = blown.MeetsRealtime, PathHashBlake2b = "", SignatureHex = "" };
        Action act = () => RenderPathBundleSigner.Sign(unsigned, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*realtime-not-accepted*");
    }

    [Fact]
    public void Emitted_Script_Hash_Matches_Bundle_Field()
    {
        var b = RealtimeRenderPathPlanner.Plan(JobId, WorldId, ShotId, WorldScaleTier.Epic, Hero, D, E, N);
        var redraft = b with { RenderScriptHashBlake2b = "", PathHashBlake2b = "", SignatureHex = "" };
        byte[] re = EeveeRenderScriptEmitter.Emit(redraft);
        EeveeRenderScriptEmitter.Hash(re).Should().Be(b.RenderScriptHashBlake2b);
    }

    [Fact]
    public void Emitted_Script_Contains_Vulkan_AgX_And_LightLink_Markers()
    {
        var b = RealtimeRenderPathPlanner.Plan(JobId, WorldId, ShotId, WorldScaleTier.Epic, Hero, D, E, N);
        var redraft = b with { RenderScriptHashBlake2b = "", PathHashBlake2b = "", SignatureHex = "" };
        string py = System.Text.Encoding.UTF8.GetString(EeveeRenderScriptEmitter.Emit(redraft));
        py.Should().Contain("gpu_backend = \"VULKAN\"");
        py.Should().Contain("BLENDER_EEVEE_NEXT");
        py.Should().Contain("view_transform = \"AgX\"");
        py.Should().Contain("HERO_LIGHTS");
        py.Should().Contain("warm_eevee_cache");
    }
}
