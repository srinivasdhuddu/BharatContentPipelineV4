using System;
using System.Collections.Generic;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Parallax;

/// <summary>
/// INNOVATION-LOCK Phase 4.3 — deterministic parallax camera rig.
///
/// Computes a Catmull–Rom spline through N seed-derived control points
/// and samples it at sampleCount poses to drive the per-layer parallax
/// displacement. Same seed -> identical pose list (byte-equal).
///
/// Each pose produces a per-layer (dx, dy, scale) tuple where:
///   - foreground gets the largest displacement (closest -> moves most)
///   - background gets ~1/4 of that displacement
///   - midground sits in between
/// </summary>
public static class ParallaxCameraRig
{
    private const string Ns = "VL.cog.parallax.camera";
    public const double FgGain = 1.00;
    public const double MgGain = 0.50;
    public const double BgGain = 0.25;

    public static ParallaxCameraPath BuildPath(int seed, int controlPoints, int sampleCount,
        double maxDisplacement = 60.0)
    {
        if (controlPoints < 4) throw new ArgumentOutOfRangeException(nameof(controlPoints), "need >=4 control points for Catmull-Rom.");
        if (sampleCount < controlPoints) throw new ArgumentOutOfRangeException(nameof(sampleCount));
        if (!(maxDisplacement > 0)) throw new ArgumentOutOfRangeException(nameof(maxDisplacement));

        var rng = new Random(seed);
        var ctrl = new (double x, double y)[controlPoints];
        for (int i = 0; i < controlPoints; i++)
        {
            ctrl[i] = (
                (rng.NextDouble() * 2 - 1) * maxDisplacement,
                (rng.NextDouble() * 2 - 1) * maxDisplacement);
        }

        var poses = new List<ParallaxPose>(sampleCount);
        // Sample within segments [1..controlPoints-2], inclusive of endpoints.
        int segments = controlPoints - 3;
        for (int s = 0; s < sampleCount; s++)
        {
            double tGlobal = (double)s / Math.Max(1, sampleCount - 1) * segments;
            int seg = (int)Math.Floor(tGlobal);
            if (seg >= segments) seg = segments - 1;
            double t = tGlobal - seg;

            var p0 = ctrl[seg];
            var p1 = ctrl[seg + 1];
            var p2 = ctrl[seg + 2];
            var p3 = ctrl[seg + 3];
            var (cx, cy) = CatmullRom(p0, p1, p2, p3, t);

            poses.Add(new ParallaxPose(
                Index: s,
                FgDx: cx * FgGain, FgDy: cy * FgGain,
                MgDx: cx * MgGain, MgDy: cy * MgGain,
                BgDx: cx * BgGain, BgDy: cy * BgGain,
                Scale: 1.0 + 0.05 * Math.Sin(Math.Tau * s / sampleCount)));
        }

        return new ParallaxCameraPath(seed, controlPoints, sampleCount, maxDisplacement, poses,
            Reason: $"{Ns} seed={seed} ctrl={controlPoints} samples={sampleCount} maxD={maxDisplacement}");
    }

    private static (double, double) CatmullRom(
        (double x, double y) p0, (double x, double y) p1,
        (double x, double y) p2, (double x, double y) p3, double t)
    {
        double t2 = t * t, t3 = t2 * t;
        double x = 0.5 * ((2 * p1.x) +
                          (-p0.x + p2.x) * t +
                          (2 * p0.x - 5 * p1.x + 4 * p2.x - p3.x) * t2 +
                          (-p0.x + 3 * p1.x - 3 * p2.x + p3.x) * t3);
        double y = 0.5 * ((2 * p1.y) +
                          (-p0.y + p2.y) * t +
                          (2 * p0.y - 5 * p1.y + 4 * p2.y - p3.y) * t2 +
                          (-p0.y + 3 * p1.y - 3 * p2.y + p3.y) * t3);
        return (x, y);
    }
}

public sealed record ParallaxPose(
    int Index,
    double FgDx, double FgDy,
    double MgDx, double MgDy,
    double BgDx, double BgDy,
    double Scale);

public sealed record ParallaxCameraPath(
    int Seed,
    int ControlPoints,
    int SampleCount,
    double MaxDisplacement,
    IReadOnlyList<ParallaxPose> Poses,
    string Reason);

/// <summary>
/// INNOVATION-LOCK Phase 4.4 — Markov-chain pacing policy.
///
/// Wraps <see cref="MarkovChainStationary"/> over a 3-state shot-length
/// chain (Short/Medium/Long). Stationary distribution drives expected
/// shot-length mix; per-shot states are sampled deterministically from
/// the chain to produce a SEQUENCE of shot lengths that converges (in
/// distribution) to pi.
/// </summary>
public static class MarkovPacingPolicy
{
    private const string Ns = "VL.cog.parallax.pacing";

    public static readonly double[] ShotLengthsSeconds = { 2.5, 4.5, 7.0 }; // short / medium / long

    /// <summary>
    /// Returns shot-length sequence for `numShots` shots using the
    /// supplied row-stochastic transition matrix `P`. The seed seeds an
    /// internal RNG used to pick transitions.
    /// </summary>
    public static MarkovPacingResult Plan(double[,] P, int numShots, int seed)
    {
        if (P is null) throw new ArgumentNullException(nameof(P));
        if (numShots <= 0) throw new ArgumentOutOfRangeException(nameof(numShots));
        int n = P.GetLength(0);
        if (n != 3 || P.GetLength(1) != 3)
            throw new ArgumentException("P must be 3x3 over {Short,Medium,Long}.", nameof(P));

        var stat = MarkovChainStationary.Solve(P);
        var rng = new Random(seed);
        var states = new int[numShots];
        var lengths = new double[numShots];
        // Initial state sampled from stationary for ergodic burn-in.
        states[0] = SampleFromDist(stat.Pi, rng);
        lengths[0] = ShotLengthsSeconds[states[0]];
        for (int i = 1; i < numShots; i++)
        {
            int prev = states[i - 1];
            var row = new double[3] { P[prev, 0], P[prev, 1], P[prev, 2] };
            states[i] = SampleFromDist(row, rng);
            lengths[i] = ShotLengthsSeconds[states[i]];
        }

        return new MarkovPacingResult(
            States: states,
            Lengths: lengths,
            StationaryDist: stat.Pi,
            TotalSeconds: Sum(lengths),
            Reason: $"{Ns} shots={numShots} seed={seed} pi=[{stat.Pi[0]:F3},{stat.Pi[1]:F3},{stat.Pi[2]:F3}] iters={stat.Iters}");
    }

    private static int SampleFromDist(double[] dist, Random rng)
    {
        double u = rng.NextDouble();
        double acc = 0;
        for (int i = 0; i < dist.Length; i++)
        {
            acc += dist[i];
            if (u < acc) return i;
        }
        return dist.Length - 1;
    }

    private static double Sum(double[] a) { double s = 0; foreach (var v in a) s += v; return s; }
}

public sealed record MarkovPacingResult(
    int[] States,
    double[] Lengths,
    double[] StationaryDist,
    double TotalSeconds,
    string Reason);
