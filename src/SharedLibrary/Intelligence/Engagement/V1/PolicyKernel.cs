// Bharat Cinema OS - Phase E4.2 - Audience policy packs.
//
// A PolicyPack is a sealed audience profile that weights the six
// engagement axes per its target audience (kids / devotional /
// adult). Given a candidate BeatTensor timeline + seed, it
// produces a single weighted EngagementScore.Total in [0,1].
//
// Also seeds a deterministic timeline generator that biases beat
// generation toward the pack's preferred intent distribution.
//
// Pure-static. Reason-trace Ns = "rcos.policy.<pack>".

namespace SharedLibrary.Intelligence.Engagement.V1;

using System;
using System.Collections.Generic;
using System.Globalization;
using SharedLibrary.Intelligence.Pperf.V1;

public enum AudiencePack
{
    Kids        = 1,
    Devotional  = 2,
    Adult       = 3,
}

public sealed record PolicyPack(
    AudiencePack Pack,
    double WAnticipation,
    double WReward,
    double WCuriosity,
    double WMotion,
    double WCognitiveLoadPenalty,  // multiplied by -1 in scoring
    double WRhythm)
{
    public string Ns => "rcos.policy." + Pack.ToString().ToLowerInvariant();

    public string ToCanonicalJson()
    {
        var inv = CultureInfo.InvariantCulture;
        return "{"
            + "\"pack\":\"" + Pack + "\","
            + "\"wAnticipation\":" + WAnticipation.ToString("R", inv) + ","
            + "\"wReward\":"       + WReward.ToString("R", inv) + ","
            + "\"wCuriosity\":"    + WCuriosity.ToString("R", inv) + ","
            + "\"wMotion\":"       + WMotion.ToString("R", inv) + ","
            + "\"wCognitiveLoadPenalty\":" + WCognitiveLoadPenalty.ToString("R", inv) + ","
            + "\"wRhythm\":"       + WRhythm.ToString("R", inv)
            + "}";
    }
}

public static class PolicyPacks
{
    // Kids: high motion + reward + rhythm, low cognitive load.
    public static readonly PolicyPack Kids = new(
        AudiencePack.Kids,
        WAnticipation: 0.10,
        WReward:       0.30,
        WCuriosity:    0.05,
        WMotion:       0.30,
        WCognitiveLoadPenalty: 0.10,
        WRhythm:       0.15);

    // Devotional: high anticipation + rhythm, motion irrelevant,
    // cognitive load heavily penalised.
    public static readonly PolicyPack Devotional = new(
        AudiencePack.Devotional,
        WAnticipation: 0.30,
        WReward:       0.05,
        WCuriosity:    0.05,
        WMotion:       0.00,
        WCognitiveLoadPenalty: 0.30,
        WRhythm:       0.30);

    // Adult: balanced, curiosity weighted, tolerates cognitive load.
    public static readonly PolicyPack Adult = new(
        AudiencePack.Adult,
        WAnticipation: 0.20,
        WReward:       0.20,
        WCuriosity:    0.25,
        WMotion:       0.15,
        WCognitiveLoadPenalty: 0.05,
        WRhythm:       0.15);

    public static PolicyPack For(AudiencePack p) => p switch
    {
        AudiencePack.Kids       => Kids,
        AudiencePack.Devotional => Devotional,
        AudiencePack.Adult      => Adult,
        _ => throw new ArgumentOutOfRangeException(nameof(p)),
    };
}

public static class PolicyKernel
{
    private static double Lcg(long seed, int salt)
    {
        unchecked
        {
            uint state = (uint)((ulong)seed * 2654435761UL) ^ (uint)salt;
            state = 1664525u * state + 1013904223u;
            return state / 4294967296.0;
        }
    }

    public static double WeightedScore(
        PolicyPack pack,
        IReadOnlyList<BeatTensor> timeline,
        long seed)
    {
        var s = EngagementKernel.ScoreAll(timeline, seed);
        double total =
              pack.WAnticipation * s.AnticipationCurve
            + pack.WReward       * s.RewardDensity
            + pack.WCuriosity    * s.CuriosityGradient
            + pack.WMotion       * s.MotionSatisfaction
            - pack.WCognitiveLoadPenalty * s.CognitiveLoad
            + pack.WRhythm       * s.RhythmLock;
        // Normalise: max possible = sum of positive weights;
        // worst possible (with full cognitive penalty) = -WCogPenalty.
        double maxPos =
              pack.WAnticipation + pack.WReward + pack.WCuriosity
            + pack.WMotion + pack.WRhythm;
        double minNeg = -pack.WCognitiveLoadPenalty;
        double range = maxPos - minNeg;
        double normalized = range > 0 ? (total - minNeg) / range : 0.0;
        return Clamp01(normalized);
    }

    // Deterministically generate a candidate BeatTensor timeline
    // biased toward the pack's preferred intent distribution.
    // Phase is evenly spaced; intensity scales with phase.
    public static IReadOnlyList<BeatTensor> GenerateTimeline(
        PolicyPack pack, int beatCount, long seed)
    {
        if (beatCount <= 0) return Array.Empty<BeatTensor>();
        var list = new BeatTensor[beatCount];
        for (int i = 0; i < beatCount; i++)
        {
            double phase = beatCount == 1 ? 0.0 : (double)i / (beatCount - 1);
            // Intensity rises with phase + small deterministic jitter.
            double jitter = 0.1 * (Lcg(seed, 0x100 + i) - 0.5);
            double intensity = Clamp01(0.2 + 0.75 * phase + jitter);
            var intent = PickIntent(pack, phase, seed, i);
            list[i] = new BeatTensor(intent, intensity, phase);
        }
        return list;
    }

    private static BeatIntent PickIntent(PolicyPack pack, double phase, long seed, int idx)
    {
        // Pack-specific intent bias:
        //  Kids       : Walk-heavy + light Fight at peak.
        //  Devotional : Stand-heavy early, Walk later.
        //  Adult      : All three present, transitions at thirds.
        double r = Lcg(seed, 0x200 + idx);
        return pack.Pack switch
        {
            AudiencePack.Kids => phase > 0.75
                ? (r < 0.5 ? BeatIntent.FightStance : BeatIntent.WalkToward)
                : BeatIntent.WalkToward,
            AudiencePack.Devotional => phase < 0.5
                ? BeatIntent.StandWitness
                : BeatIntent.WalkToward,
            AudiencePack.Adult => phase < 0.33
                ? BeatIntent.StandWitness
                : (phase < 0.66 ? BeatIntent.WalkToward : BeatIntent.FightStance),
            _ => BeatIntent.WalkToward,
        };
    }

    private static double Clamp01(double v) => v < 0 ? 0 : (v > 1 ? 1 : v);
}
