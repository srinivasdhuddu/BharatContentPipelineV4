// Bharat Master P0d · src/CinemaOS/Cvs/CvsResolver.cs
//
// Pillar VII (Cinematic VFX Substrate) resolver per audit §9.8.
//
// Maps an EmotionAxis + intensity to the set of VfxActivations that
// the Blender substrate should fire. Pure-static, stateless,
// deterministic — charter rules #4, #7. Reason-trace ns
// "cinema.cvs.<axis>" — charter rule #5.
//
// Determinism contract: every call with the same arguments returns
// the same ImmutableArray content in the same order. No clocks, no
// I/O, no randomness. The base table below is the SINGLE source of
// truth for which categories fire per emotion. Intensity scales the
// per-activation Intensity field only; it does NOT add/remove
// activations (those are emotion-deterministic).

using System.Collections.Immutable;
using System.Globalization;
using CinemaOS.Eci;

namespace CinemaOS.Cvs;

public static class CvsResolver
{
    private const string Ns = "cinema.cvs";

    // Per-axis activation menus. The 9 VfxCategory values map to
    // audit §9.8's table; each emotion fires a small typed subset
    // (NOT all nine), preserving Pillar VII's "typed contract layer"
    // promise — VFX is emotion-routed, not always-on.
    private static readonly ImmutableDictionary<EmotionAxis, ImmutableArray<VfxActivation>>
        BaseTable = BuildBaseTable();

    /// <summary>
    /// Resolve the deterministic VFX activation set for an emotion
    /// axis at the given intensity. Intensity is Clamp01'd. Unknown
    /// axis falls back to Calm (truthful reason).
    /// </summary>
    public static ImmutableArray<VfxActivation> Resolve(
        EmotionAxis axis, float intensity = 1.0f)
    {
        var t = Clamp01(intensity);
        if (!BaseTable.TryGetValue(axis, out var menu))
        {
            return ImmutableArray.Create(new VfxActivation(
                VfxCategory.Atmosphere,
                "fallback.calm.fog",
                0.0f,
                $"{Ns}.fallback.unknown_axis={axis}"));
        }

        var builder = ImmutableArray.CreateBuilder<VfxActivation>(menu.Length);
        foreach (var a in menu)
        {
            // Pure linear scaling; deterministic and reversible.
            var scaled = a.Intensity * t;
            var reason =
                $"{Ns}.axis={axis}.cat={a.Category}.prim={a.PrimitiveName}.intensity=" +
                scaled.ToString("F4", CultureInfo.InvariantCulture);
            builder.Add(a with { Intensity = scaled, Reason = reason });
        }
        return builder.MoveToImmutable();
    }

    /// <summary>Read-only access to the unscaled base menu for an axis.</summary>
    public static ImmutableArray<VfxActivation> MenuFor(EmotionAxis axis) =>
        BaseTable.TryGetValue(axis, out var m) ? m : ImmutableArray<VfxActivation>.Empty;

    private static float Clamp01(float v) =>
        v < 0.0f ? 0.0f : (v > 1.0f ? 1.0f : v);

    private static VfxActivation A(VfxCategory cat, string prim, float intensity) =>
        new(cat, prim, intensity,
            $"{Ns}.base.cat={cat}.prim={prim}");

    private static ImmutableDictionary<EmotionAxis, ImmutableArray<VfxActivation>> BuildBaseTable()
    {
        var b = ImmutableDictionary.CreateBuilder<EmotionAxis, ImmutableArray<VfxActivation>>();

        b[EmotionAxis.Calm] = ImmutableArray.Create(
            A(VfxCategory.Atmosphere,           "mantaflow.fog.light",          0.20f));

        b[EmotionAxis.Sorrow] = ImmutableArray.Create(
            A(VfxCategory.Atmosphere,           "mantaflow.fog.heavy",          0.55f),
            A(VfxCategory.CinematicEnhancement, "compositor.desaturate",        0.40f));

        b[EmotionAxis.Joy] = ImmutableArray.Create(
            A(VfxCategory.Magic,                "particles.bokeh.warm",         0.50f),
            A(VfxCategory.CinematicEnhancement, "compositor.glare",             0.30f));

        b[EmotionAxis.Love] = ImmutableArray.Create(
            A(VfxCategory.Atmosphere,           "mantaflow.fog.soft",           0.30f),
            A(VfxCategory.CinematicEnhancement, "compositor.glare.soft",        0.40f));

        b[EmotionAxis.Fear] = ImmutableArray.Create(
            A(VfxCategory.Atmosphere,           "mantaflow.fog.dense",          0.75f),
            A(VfxCategory.EnvironmentReaction,  "forcefield.wind.gust",         0.60f),
            A(VfxCategory.Simulation,           "cloth.flutter",                0.50f));

        b[EmotionAxis.Wonder] = ImmutableArray.Create(
            A(VfxCategory.Magic,                "particles.volume.sparkle",     0.55f),
            A(VfxCategory.CinematicEnhancement, "compositor.glare.streaks",     0.45f),
            A(VfxCategory.Procedural,           "gn.foreach.bloom",             0.35f));

        b[EmotionAxis.Courage] = ImmutableArray.Create(
            A(VfxCategory.EnvironmentReaction,  "forcefield.wind.banner",       0.55f),
            A(VfxCategory.Crowds,               "gn.instance_on_points.army",   0.50f),
            A(VfxCategory.CinematicEnhancement, "compositor.contrast.boost",    0.35f));

        b[EmotionAxis.Fury] = ImmutableArray.Create(
            A(VfxCategory.Atmosphere,           "mantaflow.smoke.dust",         0.85f),
            A(VfxCategory.Destruction,          "rigidbody.cell_fracture",      0.80f),
            A(VfxCategory.Natural,              "mantaflow.liquid.splash",      0.45f),
            A(VfxCategory.EnvironmentReaction,  "forcefield.wind.storm",        0.85f),
            A(VfxCategory.CinematicEnhancement, "compositor.shake_chromatic",   0.60f));

        return b.ToImmutable();
    }
}
