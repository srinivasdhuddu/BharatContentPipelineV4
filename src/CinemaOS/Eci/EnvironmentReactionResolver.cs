// Bharat Master P0c — Pillar IV ECI · EnvironmentReaction sealed record
// + EnvironmentReactionResolver pure-static resolver.
//
// Per audit Section 9.3:
//   EmotionAxis -> EnvironmentReaction (windStrength, skyTint,
//   particleRateMultiplier, cameraShakeAmplitude, dustDensityScale)
// is a pure-static stateless C# resolver (Lock-Practice Charter rule
// #7). No allocations beyond the returned record. No physics
// randomness leaks through; any Mantaflow stochasticity is seeded
// downstream via point_cache.seed_seed (audit §9.3 verify-monday).
//
// Reason-trace namespace: cinema.eci.environment.
//
// Innovation framing (audit §9.3): most "AI video" stacks generate
// pixels; this layer generates a typed reaction surface that physics +
// render obey. Same EmotionAxis input -> same reaction -> same pixels.

using System.Collections.Immutable;

namespace CinemaOS.Eci;

/// <summary>
/// Typed reaction surface that downstream physics + render obey.
/// All fields are bounded (see <see cref="EnvironmentReactionResolver"/>
/// for clamp invariants). Equality is structural so canonical-JSON
/// signing (RecipeSigner pattern) over a reaction stays stable.
/// </summary>
public sealed record EnvironmentReaction(
    float WindStrength,
    SkyTint SkyTint,
    float ParticleRateMultiplier,
    float CameraShakeAmplitude,
    float DustDensityScale,
    string Reason);

/// <summary>RGB sky tint in linear scene-referred space, each 0..1.</summary>
public sealed record SkyTint(float R, float G, float B);

/// <summary>
/// Pillar IV ECI · pure-static, stateless mapper from EmotionAxis to
/// a deterministic <see cref="EnvironmentReaction"/>. Reason-trace ns
/// "cinema.eci.environment" is echoed in every Reason string.
///
/// Determinism: the resolver is a total function over (axis, intensity).
/// Same inputs -> bit-identical record -> identical canonical JSON.
/// </summary>
public static class EnvironmentReactionResolver
{
    private const string Ns = "cinema.eci.environment";

    // Per-axis base reaction table. Each entry is the reaction at
    // intensity=1.0; lower intensity lerps toward the Calm baseline.
    // Values are derived from audit §9.3 examples (anger -> wind up,
    // sky darker, particles faster, camera shake, dust up).
    private static readonly ImmutableDictionary<EmotionAxis, EnvironmentReaction>
        BaseTable = new Dictionary<EmotionAxis, EnvironmentReaction>
    {
        // axis     wind  sky tint                   particles  shake  dust
        [EmotionAxis.Calm]    = new(0.10f, new SkyTint(0.85f, 0.92f, 1.00f), 0.50f, 0.00f, 0.20f, $"{Ns}.axis=Calm"),
        [EmotionAxis.Sorrow]  = new(0.20f, new SkyTint(0.55f, 0.62f, 0.72f), 0.40f, 0.05f, 0.35f, $"{Ns}.axis=Sorrow"),
        [EmotionAxis.Joy]     = new(0.15f, new SkyTint(1.00f, 0.95f, 0.80f), 1.20f, 0.02f, 0.10f, $"{Ns}.axis=Joy"),
        [EmotionAxis.Love]    = new(0.20f, new SkyTint(1.00f, 0.78f, 0.55f), 0.80f, 0.00f, 0.15f, $"{Ns}.axis=Love"),
        [EmotionAxis.Fear]    = new(0.55f, new SkyTint(0.40f, 0.45f, 0.55f), 0.90f, 0.30f, 0.55f, $"{Ns}.axis=Fear"),
        [EmotionAxis.Wonder]  = new(0.25f, new SkyTint(0.90f, 0.88f, 1.00f), 1.10f, 0.05f, 0.20f, $"{Ns}.axis=Wonder"),
        [EmotionAxis.Courage] = new(0.45f, new SkyTint(0.95f, 0.80f, 0.55f), 0.70f, 0.10f, 0.30f, $"{Ns}.axis=Courage"),
        [EmotionAxis.Fury]    = new(0.85f, new SkyTint(0.45f, 0.30f, 0.25f), 1.50f, 0.55f, 0.85f, $"{Ns}.axis=Fury"),
    }.ToImmutableDictionary();

    private static readonly EnvironmentReaction CalmBaseline =
        BaseTable[EmotionAxis.Calm];

    /// <summary>
    /// Resolve a single <see cref="EmotionAxis"/> at intensity in [0,1]
    /// into a typed <see cref="EnvironmentReaction"/>.
    /// </summary>
    /// <param name="axis">Pillar IV emotion axis.</param>
    /// <param name="intensity">0.0 = pure Calm baseline, 1.0 = full axis.
    /// Values outside [0,1] are clamped.</param>
    public static EnvironmentReaction Resolve(EmotionAxis axis, float intensity = 1.0f)
    {
        if (!BaseTable.TryGetValue(axis, out var target))
        {
            // Defensive: unknown enum value -> Calm with truthful reason.
            return CalmBaseline with
            {
                Reason = $"{Ns}.axis=Unknown({(int)axis}).fallback=Calm",
            };
        }
        var t = Clamp01(intensity);
        return new EnvironmentReaction(
            WindStrength:           Lerp(CalmBaseline.WindStrength,          target.WindStrength,           t),
            SkyTint:                LerpTint(CalmBaseline.SkyTint,           target.SkyTint,                t),
            ParticleRateMultiplier: Lerp(CalmBaseline.ParticleRateMultiplier, target.ParticleRateMultiplier, t),
            CameraShakeAmplitude:   Lerp(CalmBaseline.CameraShakeAmplitude,  target.CameraShakeAmplitude,   t),
            DustDensityScale:       Lerp(CalmBaseline.DustDensityScale,      target.DustDensityScale,       t),
            Reason:                 $"{Ns}.axis={axis}.intensity={t:F4}");
    }

    /// <summary>Look up the unclamped table entry for an axis (intensity=1).</summary>
    public static EnvironmentReaction BaseFor(EmotionAxis axis) =>
        BaseTable.TryGetValue(axis, out var r) ? r : CalmBaseline;

    private static float Clamp01(float v) =>
        v < 0.0f ? 0.0f : (v > 1.0f ? 1.0f : v);

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;

    private static SkyTint LerpTint(SkyTint a, SkyTint b, float t) => new(
        Lerp(a.R, b.R, t),
        Lerp(a.G, b.G, t),
        Lerp(a.B, b.B, t));
}
