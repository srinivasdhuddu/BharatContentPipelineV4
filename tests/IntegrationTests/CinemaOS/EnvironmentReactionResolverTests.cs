// Bharat Master P0c — Pillar IV ECI · EnvironmentReactionResolver tests.
//
// Pure-static, no I/O, no async. Reason-trace ns "cinema.eci.environment".

using CinemaOS.Eci;

namespace IntegrationTests.CinemaOS;

[Trait("Tier", "C")]
[Trait("Phase", "Master-P0c")]
public sealed class EnvironmentReactionResolverTests
{
    private const string Ns = "cinema.eci.environment.test";

    [Fact]
    public void Calm_At_Full_Intensity_Returns_Calm_Baseline()
    {
        var r = EnvironmentReactionResolver.Resolve(EmotionAxis.Calm, 1.0f);
        Assert.Equal(0.10f, r.WindStrength, 4);
        Assert.Equal(0.50f, r.ParticleRateMultiplier, 4);
        Assert.Equal(0.00f, r.CameraShakeAmplitude, 4);
        Assert.Contains("cinema.eci.environment", r.Reason);
        Assert.Contains("axis=Calm", r.Reason);
    }

    [Fact]
    public void Fury_At_Full_Intensity_Has_High_Wind_Shake_Dust()
    {
        var r = EnvironmentReactionResolver.Resolve(EmotionAxis.Fury, 1.0f);
        Assert.True(r.WindStrength > 0.7f,
            $"[{Ns}] Fury wind should be >0.7, got {r.WindStrength}");
        Assert.True(r.CameraShakeAmplitude > 0.3f,
            $"[{Ns}] Fury shake should be >0.3, got {r.CameraShakeAmplitude}");
        Assert.True(r.DustDensityScale > 0.6f,
            $"[{Ns}] Fury dust should be >0.6, got {r.DustDensityScale}");
        Assert.Contains("axis=Fury", r.Reason);
    }

    [Fact]
    public void Intensity_Zero_Returns_Calm_Baseline_For_Any_Axis()
    {
        foreach (var axis in Enum.GetValues<EmotionAxis>())
        {
            var r = EnvironmentReactionResolver.Resolve(axis, 0.0f);
            var calm = EnvironmentReactionResolver.BaseFor(EmotionAxis.Calm);
            Assert.Equal(calm.WindStrength,           r.WindStrength,           4);
            Assert.Equal(calm.ParticleRateMultiplier, r.ParticleRateMultiplier, 4);
            Assert.Equal(calm.CameraShakeAmplitude,   r.CameraShakeAmplitude,   4);
            Assert.Equal(calm.DustDensityScale,       r.DustDensityScale,       4);
            Assert.Equal(calm.SkyTint.R, r.SkyTint.R, 4);
            Assert.Equal(calm.SkyTint.G, r.SkyTint.G, 4);
            Assert.Equal(calm.SkyTint.B, r.SkyTint.B, 4);
        }
    }

    [Fact]
    public void Intensity_Out_Of_Range_Is_Clamped()
    {
        var low  = EnvironmentReactionResolver.Resolve(EmotionAxis.Fury, -5.0f);
        var high = EnvironmentReactionResolver.Resolve(EmotionAxis.Fury, 99.0f);
        var zero = EnvironmentReactionResolver.Resolve(EmotionAxis.Fury, 0.0f);
        var one  = EnvironmentReactionResolver.Resolve(EmotionAxis.Fury, 1.0f);
        Assert.Equal(zero.WindStrength, low.WindStrength,  4);
        Assert.Equal(one.WindStrength,  high.WindStrength, 4);
    }

    [Fact]
    public void Resolver_Is_Pure_Deterministic_Same_Input_Same_Output()
    {
        // Charter rule #4: determinism contract. Repeat the same call 5
        // times across all axes/intensities and confirm bit-identical.
        for (var k = 0; k < 5; k++)
        {
            foreach (var axis in Enum.GetValues<EmotionAxis>())
            {
                for (var i = 0; i <= 10; i++)
                {
                    var t = i / 10.0f;
                    var r1 = EnvironmentReactionResolver.Resolve(axis, t);
                    var r2 = EnvironmentReactionResolver.Resolve(axis, t);
                    Assert.Equal(r1, r2);
                }
            }
        }
    }

    [Fact]
    public void Reason_Echoes_Namespace_And_Axis_And_Intensity()
    {
        var r = EnvironmentReactionResolver.Resolve(EmotionAxis.Wonder, 0.75f);
        // Charter rule #5: reason-trace must echo cinema.eci.environment ns.
        Assert.StartsWith("cinema.eci.environment", r.Reason);
        Assert.Contains("axis=Wonder", r.Reason);
        Assert.Contains("intensity=0.75", r.Reason);
    }

    [Fact]
    public void Sky_Tint_Components_Are_In_Unit_Interval()
    {
        foreach (var axis in Enum.GetValues<EmotionAxis>())
        {
            var r = EnvironmentReactionResolver.BaseFor(axis);
            Assert.InRange(r.SkyTint.R, 0.0f, 1.0f);
            Assert.InRange(r.SkyTint.G, 0.0f, 1.0f);
            Assert.InRange(r.SkyTint.B, 0.0f, 1.0f);
        }
    }
}
