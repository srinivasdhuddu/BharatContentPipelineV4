// BCOS-D6 — Bharat Cinema OS Director, Phase 6.
// Pure-static classifier: ShotEntry → ShotTier.
//
// Reason-trace namespace: VL.cog.dir.render.route
//
// Mapping (from Bharat Five-Tier Local Cinematic Epic):
//   Slideshow            → Tier A
//   Parallax2_5D         → Tier B
//   TalkingCharacter2D   → Tier B  (2D talking heads live in the Parallax tier)
//   Eevee3D              → Tier C  (EEVEE-Next via xvfb, NO EGL)
//   TalkingCharacter3D   → Tier C  (3D rigged dialogue, KAN-37)
//   AiFiller             → Tier D
//   Cinematic3D          → Tier E  (Cycles photoreal, clamp ≤1/film at the router)
//
// No fallback. Unknown enum → Ok=false with refusal reason. Charter compliant:
// pure static, deterministic, sealed records consumed only.

namespace SharedLibrary.Director;

/// <summary>
/// Pure-static classifier that maps a <see cref="ShotEntry"/> to its locked
/// <see cref="ShotTier"/>. No DI, no IO, no state.
/// </summary>
public static class ShotTierClassifier
{
    private const string Ns = "VL.cog.dir.render.route";

    /// <summary>
    /// Classify a single shot. Always returns a verdict; Tier is null iff Ok is false.
    /// </summary>
    public static ShotTierVerdict Classify(ShotEntry shot)
    {
        ArgumentNullException.ThrowIfNull(shot);

        return shot.Engine switch
        {
            ShotEngine.Slideshow          => Ok(shot, ShotTier.A_Slideshow,       "slideshow"),
            ShotEngine.Parallax2_5D       => Ok(shot, ShotTier.B_Parallax25D,     "parallax-2_5d"),
            ShotEngine.TalkingCharacter2D => Ok(shot, ShotTier.B_Parallax25D,     "talking-2d-in-b"),
            ShotEngine.Eevee3D            => Ok(shot, ShotTier.C_EeveeXvfb,       "eevee-xvfb"),
            ShotEngine.TalkingCharacter3D => Ok(shot, ShotTier.C_EeveeXvfb,       "talking-3d-in-c"),
            ShotEngine.AiFiller           => Ok(shot, ShotTier.D_AiFiller,        "ai-filler"),
            ShotEngine.Cinematic3D        => Ok(shot, ShotTier.E_PhotorealCycles, "photoreal-cycles"),
            _ => new ShotTierVerdict(
                Ok: false,
                ShotIndex: shot.Index,
                Tier: null,
                Reason: $"{Ns}|unclassifiable-engine:{(int)shot.Engine}:{shot.BeatId}")
        };
    }

    /// <summary>
    /// Classify every shot in a plan. Returns one verdict per shot in input order.
    /// </summary>
    public static IReadOnlyList<ShotTierVerdict> ClassifyAll(ShotPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var verdicts = new List<ShotTierVerdict>(plan.Shots.Count);
        for (int i = 0; i < plan.Shots.Count; i++)
        {
            verdicts.Add(Classify(plan.Shots[i]));
        }
        return verdicts;
    }

    private static ShotTierVerdict Ok(ShotEntry shot, ShotTier tier, string tag)
        => new(
            Ok: true,
            ShotIndex: shot.Index,
            Tier: tier,
            Reason: $"{Ns}|tier-{TierTag(tier)}:{tag}:{shot.BeatId}");

    private static string TierTag(ShotTier tier) => tier switch
    {
        ShotTier.A_Slideshow       => "a",
        ShotTier.B_Parallax25D     => "b",
        ShotTier.C_EeveeXvfb       => "c",
        ShotTier.D_AiFiller        => "d",
        ShotTier.E_PhotorealCycles => "e",
        _ => "?"
    };
}

/// <summary>
/// Per-tier lip-sync capability matrix. Five-Tier truth (post-D7):
///   * A: n/a (no character mouth).
///   * B: true — D7 wired RealParallaxLipSyncPolicy + ILipSyncClient into
///        RealParallax2_5DEngine. Engine emits visemes sidecar when
///        policy verdict = Apply; refuses loudly when client unhealthy.
///   * C: true (TalkingCharacter3D + EEVEE rigged dialogue, KAN-37).
///   * D: n/a (filler / dream content has no diegetic dialogue).
///   * E: true (Cycles hero shot supports rigged dialogue).
/// </summary>
public static class ShotTierContract
{
    /// <summary>
    /// Returns true iff the tier supports lip-sync today.
    /// </summary>
    public static bool IsLipSyncCapable(this ShotTier tier) => tier switch
    {
        ShotTier.A_Slideshow       => false,
        ShotTier.B_Parallax25D     => true,  // D7 wired RealParallaxLipSyncPolicy
        ShotTier.C_EeveeXvfb       => true,
        ShotTier.D_AiFiller        => false,
        ShotTier.E_PhotorealCycles => true,
        _ => false
    };
}
