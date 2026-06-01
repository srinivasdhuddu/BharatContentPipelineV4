// ============================================================================
// MonteCarloProjector — Innovation 5.9ao
// ============================================================================
// 63RD FUSION. The MONTE-CARLO axis. Given a baseline value, a
// per-sample relative volatility σ ∈ [0..1], a sample count N ≥ 1, and
// a deterministic UInt64 seed, draw N samples using a linear
// congruential generator producing standard-normal-ish variates via
// the central limit theorem (sum of 12 uniform U(-0.5, 0.5)).
// Returns sample stats: mean, stdev, min, max, plus the 5th and 95th
// percentiles from the sorted samples.
//
// Pure: no I/O, no clock, no DI. Same seed ⇒ same samples.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record MonteCarloInput(double Baseline, double Volatility, int SampleCount, ulong Seed)
{
    public double Volatility { get; init; } = Volatility is >= 0 and <= 1
        ? Volatility : throw new ArgumentOutOfRangeException(nameof(Volatility));

    public int SampleCount { get; init; } = SampleCount >= 1
        ? SampleCount : throw new ArgumentOutOfRangeException(nameof(SampleCount));

    public double Baseline { get; init; } = !double.IsNaN(Baseline)
        ? Baseline : throw new ArgumentOutOfRangeException(nameof(Baseline));
}

public sealed record MonteCarloReport(
    int SampleCount,
    double Baseline,
    double Volatility,
    ulong Seed,
    double Mean,
    double StdDev,
    double Min,
    double Max,
    double P5,
    double P95,
    string Reason);

public static class MonteCarloProjector
{
    private const string Ns = "VL.cog.montecarlo";

    public static MonteCarloReport Project(MonteCarloInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        ulong state = input.Seed == 0 ? 0x9E3779B97F4A7C15UL : input.Seed;
        var samples = new double[input.SampleCount];
        for (int i = 0; i < input.SampleCount; i++)
        {
            double sum = 0;
            for (int j = 0; j < 12; j++) sum += NextUniform(ref state) - 0.5;
            // sum has mean 0, variance 1 ⇒ approx N(0,1)
            samples[i] = input.Baseline * (1 + input.Volatility * sum);
        }

        double mean = 0;
        double minV = samples[0], maxV = samples[0];
        for (int i = 0; i < samples.Length; i++)
        {
            mean += samples[i];
            if (samples[i] < minV) minV = samples[i];
            if (samples[i] > maxV) maxV = samples[i];
        }
        mean /= samples.Length;

        double variance = 0;
        for (int i = 0; i < samples.Length; i++)
        {
            double d = samples[i] - mean;
            variance += d * d;
        }
        variance /= samples.Length;
        double stdev = Math.Sqrt(variance);

        var sorted = (double[])samples.Clone();
        Array.Sort(sorted);
        double p5 = Percentile(sorted, 0.05);
        double p95 = Percentile(sorted, 0.95);

        return new MonteCarloReport(
            SampleCount: samples.Length,
            Baseline: input.Baseline,
            Volatility: input.Volatility,
            Seed: input.Seed,
            Mean: mean,
            StdDev: stdev,
            Min: minV,
            Max: maxV,
            P5: p5,
            P95: p95,
            Reason: $"{Ns}: n={samples.Length}, baseline={input.Baseline:0.000}, σ={input.Volatility:0.000}, seed={input.Seed:x16}; mean={mean:0.000}, std={stdev:0.000}, p5={p5:0.000}, p95={p95:0.000}.");
    }

    private static double NextUniform(ref ulong state)
    {
        state = state * 6364136223846793005UL + 1442695040888963407UL;
        // Use top 53 bits to form a double in [0,1).
        ulong top = state >> 11;
        return (top & ((1UL << 53) - 1)) / (double)(1UL << 53);
    }

    private static double Percentile(double[] sorted, double q)
    {
        if (sorted.Length == 1) return sorted[0];
        double pos = q * (sorted.Length - 1);
        int lo = (int)Math.Floor(pos);
        int hi = (int)Math.Ceiling(pos);
        if (lo == hi) return sorted[lo];
        double frac = pos - lo;
        return sorted[lo] + frac * (sorted[hi] - sorted[lo]);
    }
}
