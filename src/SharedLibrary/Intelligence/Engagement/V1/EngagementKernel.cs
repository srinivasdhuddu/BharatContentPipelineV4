// Bharat Cinema OS - Phase E4.1 - Engagement scoring primitives.
//
// Six pure-static, seed-deterministic scorers over a BeatTensor
// timeline. Reason-trace Ns = "rcos.engagement.<axis>".
//
// All kernels take an IReadOnlyList<BeatTensor> (the timeline) and
// return a single scalar score in [0,1]. NO platform RNG -- only
// deterministic LCG keyed by (seed, timeline payload hash).
//
// Used by E4.2 policy packs to score a candidate beat sequence and
// by E7 telemetry to project actual-vs-predicted post-render.

namespace SharedLibrary.Intelligence.Engagement.V1;

using System;
using System.Collections.Generic;
using System.Globalization;
using SharedLibrary.Intelligence.Pperf.V1;

public sealed record EngagementScore(
    double AnticipationCurve,
    double RewardDensity,
    double CuriosityGradient,
    double MotionSatisfaction,
    double CognitiveLoad,
    double RhythmLock)
{
    public const string Ns = "rcos.engagement";

    public string ToCanonicalJson()
    {
        var inv = CultureInfo.InvariantCulture;
        return "{"
            + "\"anticipationCurve\":"  + AnticipationCurve.ToString("R", inv) + ","
            + "\"rewardDensity\":"      + RewardDensity.ToString("R", inv) + ","
            + "\"curiosityGradient\":"  + CuriosityGradient.ToString("R", inv) + ","
            + "\"motionSatisfaction\":" + MotionSatisfaction.ToString("R", inv) + ","
            + "\"cognitiveLoad\":"      + CognitiveLoad.ToString("R", inv) + ","
            + "\"rhythmLock\":"         + RhythmLock.ToString("R", inv)
            + "}";
    }
}

public static class EngagementKernel
{
    // Deterministic LCG identical to walk/camera kernels.
    private static double Lcg(long seed, int salt)
    {
        unchecked
        {
            uint state = (uint)((ulong)seed * 2654435761UL) ^ (uint)salt;
            state = 1664525u * state + 1013904223u;
            return state / 4294967296.0;
        }
    }

    public static double AnticipationCurve(IReadOnlyList<BeatTensor> timeline, long seed)
    {
        // rcos.engagement.anticipation: rising intensity arc rewarded;
        // monotonic increase in Intensity * Phase scaled by length.
        if (timeline.Count < 2) return 0.0;
        double rise = 0.0;
        for (int i = 1; i < timeline.Count; i++)
        {
            var d = timeline[i].Intensity - timeline[i - 1].Intensity;
            if (d > 0) rise += d;
        }
        double normalized = rise / (timeline.Count - 1);
        double jitter = 0.05 * Lcg(seed, 0x4E);    // 'N'
        return Clamp01(normalized + jitter);
    }

    public static double RewardDensity(IReadOnlyList<BeatTensor> timeline, long seed)
    {
        // rcos.engagement.reward: count of high-intensity beats per unit.
        if (timeline.Count == 0) return 0.0;
        int high = 0;
        for (int i = 0; i < timeline.Count; i++)
            if (timeline[i].Intensity >= 0.6) high++;
        double density = (double)high / timeline.Count;
        double jitter = 0.05 * Lcg(seed, 0x52);    // 'R'
        return Clamp01(density + jitter);
    }

    public static double CuriosityGradient(IReadOnlyList<BeatTensor> timeline, long seed)
    {
        // rcos.engagement.curiosity: rewards intent transitions
        // (entropy in BeatIntent sequence).
        if (timeline.Count < 2) return 0.0;
        int transitions = 0;
        for (int i = 1; i < timeline.Count; i++)
            if (timeline[i].Intent != timeline[i - 1].Intent) transitions++;
        double rate = (double)transitions / (timeline.Count - 1);
        double jitter = 0.05 * Lcg(seed, 0x43);    // 'C'
        return Clamp01(rate + jitter);
    }

    public static double MotionSatisfaction(IReadOnlyList<BeatTensor> timeline, long seed)
    {
        // rcos.engagement.motion: WalkToward + FightStance beats
        // satisfy motion craving; StandWitness penalises.
        if (timeline.Count == 0) return 0.0;
        double sum = 0.0;
        for (int i = 0; i < timeline.Count; i++)
        {
            sum += timeline[i].Intent switch
            {
                BeatIntent.WalkToward   => 0.7 * timeline[i].Intensity,
                BeatIntent.FightStance  => 1.0 * timeline[i].Intensity,
                BeatIntent.StandWitness => 0.1 * timeline[i].Intensity,
                _ => 0.0,
            };
        }
        double avg = sum / timeline.Count;
        double jitter = 0.04 * Lcg(seed, 0x4D);    // 'M'
        return Clamp01(avg + jitter);
    }

    public static double CognitiveLoad(IReadOnlyList<BeatTensor> timeline, long seed)
    {
        // rcos.engagement.cognitive: penalty for too-rapid intent
        // changes coupled with high intensity (overwhelms viewer).
        if (timeline.Count < 2) return 0.0;
        double load = 0.0;
        for (int i = 1; i < timeline.Count; i++)
        {
            bool intentChange = timeline[i].Intent != timeline[i - 1].Intent;
            double intensitySpike = Math.Abs(timeline[i].Intensity - timeline[i - 1].Intensity);
            if (intentChange) load += 0.5 + 0.5 * intensitySpike;
            else load += intensitySpike;
        }
        double avg = load / (timeline.Count - 1);
        double jitter = 0.03 * Lcg(seed, 0x4C);    // 'L'
        return Clamp01(avg + jitter);
    }

    public static double RhythmLock(IReadOnlyList<BeatTensor> timeline, long seed)
    {
        // rcos.engagement.rhythm: rewards even spacing of Phase
        // values; low variance of inter-beat Phase delta = high lock.
        if (timeline.Count < 3) return 0.0;
        double[] deltas = new double[timeline.Count - 1];
        double mean = 0.0;
        for (int i = 1; i < timeline.Count; i++)
        {
            var d = timeline[i].Phase - timeline[i - 1].Phase;
            deltas[i - 1] = d;
            mean += d;
        }
        mean /= deltas.Length;
        double variance = 0.0;
        for (int i = 0; i < deltas.Length; i++)
        {
            var d = deltas[i] - mean;
            variance += d * d;
        }
        variance /= deltas.Length;
        // Map variance -> rhythm lock: low variance => high lock.
        double lockScore = 1.0 / (1.0 + 10.0 * variance);
        double jitter = 0.03 * Lcg(seed, 0x59);    // 'Y'
        return Clamp01(lockScore + jitter);
    }

    public static EngagementScore ScoreAll(IReadOnlyList<BeatTensor> timeline, long seed)
        => new(
            AnticipationCurve(timeline, seed),
            RewardDensity(timeline, seed),
            CuriosityGradient(timeline, seed),
            MotionSatisfaction(timeline, seed),
            CognitiveLoad(timeline, seed),
            RhythmLock(timeline, seed));

    private static double Clamp01(double v) => v < 0 ? 0 : (v > 1 ? 1 : v);
}
