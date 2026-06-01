// Bharat Cinema OS · Stage-1 Development · E0.5.S5 tests — Cache key.

using System;
using System.Collections.Immutable;
using SharedLibrary.Intelligence.Lab.SelfCert;

namespace IntegrationTests.CinemaOSDev.SelfCert;

[Trait("Phase", "Dev-S5")]
public sealed class SelfCertCacheKeyTests
{
    private static SelfCertVerdict V(string axis, string verdict = "Pass")
        => new(axis, 0.9, 0.5, verdict, $"cinema.dev.selfcert.fixture|axis={axis}");

    private static ImmutableArray<SelfCertVerdict> Sample() => ImmutableArray.Create(
        V(SelfCertAxis.VideoMotionEnergy),
        V(SelfCertAxis.AudioLufs),
        V(SelfCertAxis.NarrativeHook));

    [Fact]
    public void Same_Inputs_Produce_Same_Hex_Digest()
    {
        var a = SelfCertCacheKey.Compute("seed-7", "weights-A", Sample(), regenAttempts: 0);
        var b = SelfCertCacheKey.Compute("seed-7", "weights-A", Sample(), regenAttempts: 0);

        Assert.Equal(a, b);
        Assert.Equal(64, a.Length); // 32 bytes * 2 hex chars
    }

    [Fact]
    public void Permuted_Input_Order_Yields_Same_Key()
    {
        var sortedKey = SelfCertCacheKey.Compute("seed-7", "weights-A", Sample(), 0);

        var permuted = ImmutableArray.Create(
            V(SelfCertAxis.NarrativeHook),
            V(SelfCertAxis.VideoMotionEnergy),
            V(SelfCertAxis.AudioLufs));
        var permutedKey = SelfCertCacheKey.Compute("seed-7", "weights-A", permuted, 0);

        Assert.Equal(sortedKey, permutedKey);
    }

    [Fact]
    public void Different_Seed_Yields_Different_Key()
    {
        var a = SelfCertCacheKey.Compute("seed-7", "weights-A", Sample(), 0);
        var b = SelfCertCacheKey.Compute("seed-8", "weights-A", Sample(), 0);

        Assert.NotEqual(a, b);
    }

    [Fact]
    public void Different_Weights_Yields_Different_Key()
    {
        var a = SelfCertCacheKey.Compute("seed-7", "weights-A", Sample(), 0);
        var b = SelfCertCacheKey.Compute("seed-7", "weights-B", Sample(), 0);

        Assert.NotEqual(a, b);
    }

    [Fact]
    public void Different_RegenAttempts_Yields_Different_Key()
    {
        var a = SelfCertCacheKey.Compute("seed-7", "weights-A", Sample(), 0);
        var b = SelfCertCacheKey.Compute("seed-7", "weights-A", Sample(), 1);

        Assert.NotEqual(a, b);
    }

    [Fact]
    public void Different_Score_On_Axis_Yields_Different_Key()
    {
        var a = SelfCertCacheKey.Compute("seed-7", "weights-A", Sample(), 0);
        var altered = ImmutableArray.Create(
            new SelfCertVerdict(SelfCertAxis.VideoMotionEnergy, 0.1, 0.5, "Pass",
                "cinema.dev.selfcert.fixture|axis=video.motionEnergy"),
            V(SelfCertAxis.AudioLufs),
            V(SelfCertAxis.NarrativeHook));
        var b = SelfCertCacheKey.Compute("seed-7", "weights-A", altered, 0);

        Assert.NotEqual(a, b);
    }

    [Fact]
    public void Null_Seed_Throws()
    {
        Assert.Throws<ArgumentNullException>(
            () => SelfCertCacheKey.Compute(null!, "weights-A", Sample(), 0));
    }

    [Fact]
    public void Default_PerAxis_Array_Throws()
    {
        Assert.Throws<ArgumentNullException>(
            () => SelfCertCacheKey.Compute("seed", "weights", default, 0));
    }
}
