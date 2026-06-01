// Bharat Master P0d — Pillar VII CVS · CvsResolver tests.
//
// Pure-static, no I/O. Reason-trace ns "cinema.cvs".

using System.Collections.Immutable;
using CinemaOS.Cvs;
using CinemaOS.Eci;

namespace IntegrationTests.CinemaOS;

[Trait("Tier", "C")]
[Trait("Phase", "Master-P0d")]
public sealed class CvsResolverTests
{
    private const string Ns = "cinema.cvs.test";

    [Fact]
    public void Calm_Menu_Is_Single_Atmosphere_Activation()
    {
        var acts = CvsResolver.Resolve(EmotionAxis.Calm, 1.0f);
        Assert.Single(acts);
        Assert.Equal(VfxCategory.Atmosphere, acts[0].Category);
    }

    [Fact]
    public void Fury_Menu_Includes_Destruction_Natural_Wind_Compositor()
    {
        var acts = CvsResolver.Resolve(EmotionAxis.Fury, 1.0f);
        var cats = acts.Select(a => a.Category).ToImmutableHashSet();
        Assert.Contains(VfxCategory.Atmosphere,          cats);
        Assert.Contains(VfxCategory.Destruction,         cats);
        Assert.Contains(VfxCategory.Natural,             cats);
        Assert.Contains(VfxCategory.EnvironmentReaction, cats);
        Assert.Contains(VfxCategory.CinematicEnhancement, cats);
    }

    [Fact]
    public void Intensity_Zero_Yields_Zero_Scaled_Intensities()
    {
        foreach (var axis in Enum.GetValues<EmotionAxis>())
        {
            var acts = CvsResolver.Resolve(axis, 0.0f);
            foreach (var a in acts)
            {
                Assert.Equal(0.0f, a.Intensity, 5);
            }
        }
    }

    [Fact]
    public void Intensity_Is_Clamped_To_Unit_Interval()
    {
        var low  = CvsResolver.Resolve(EmotionAxis.Fury, -5.0f);
        var high = CvsResolver.Resolve(EmotionAxis.Fury, 99.0f);
        var zero = CvsResolver.Resolve(EmotionAxis.Fury, 0.0f);
        var one  = CvsResolver.Resolve(EmotionAxis.Fury, 1.0f);
        Assert.Equal(zero.Length, low.Length);
        Assert.Equal(one.Length,  high.Length);
        for (var i = 0; i < zero.Length; i++)
        {
            Assert.Equal(zero[i].Intensity, low[i].Intensity,  5);
            Assert.Equal(one[i].Intensity,  high[i].Intensity, 5);
        }
    }

    [Fact]
    public void Resolver_Is_Deterministic_Across_Repeat_Calls()
    {
        // Charter rule #4: same input -> same output, byte-equal.
        for (var k = 0; k < 5; k++)
        {
            foreach (var axis in Enum.GetValues<EmotionAxis>())
            {
                var a1 = CvsResolver.Resolve(axis, 0.6f);
                var a2 = CvsResolver.Resolve(axis, 0.6f);
                Assert.Equal(a1.Length, a2.Length);
                for (var i = 0; i < a1.Length; i++)
                {
                    Assert.Equal(a1[i], a2[i]);
                }
            }
        }
    }

    [Fact]
    public void Every_Activation_Reason_Echoes_Ns_And_Axis_And_Category()
    {
        var acts = CvsResolver.Resolve(EmotionAxis.Wonder, 0.5f);
        foreach (var a in acts)
        {
            Assert.StartsWith("cinema.cvs", a.Reason);
            Assert.Contains("axis=Wonder", a.Reason);
            Assert.Contains($"cat={a.Category}", a.Reason);
            Assert.Contains("intensity=", a.Reason);
        }
    }

    [Fact]
    public void Linear_Scaling_Halves_Intensity_At_Half_Strength()
    {
        var full = CvsResolver.Resolve(EmotionAxis.Fury, 1.0f);
        var half = CvsResolver.Resolve(EmotionAxis.Fury, 0.5f);
        Assert.Equal(full.Length, half.Length);
        for (var i = 0; i < full.Length; i++)
        {
            Assert.Equal(full[i].Intensity * 0.5f, half[i].Intensity, 4);
        }
    }

    [Fact]
    public void MenuFor_All_Axes_Return_Non_Empty_Menu()
    {
        foreach (var axis in Enum.GetValues<EmotionAxis>())
        {
            var menu = CvsResolver.MenuFor(axis);
            Assert.False(menu.IsDefaultOrEmpty,
                $"[{Ns}] axis {axis} must have at least one activation");
        }
    }

    [Fact]
    public void VfxActivation_Is_Sealed_PrimaryCtor()
    {
        Assert.True(typeof(VfxActivation).IsSealed);
    }
}
