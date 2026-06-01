// ============================================================================
// RetentionCurveFitter — Innovation 5.9bw
// ============================================================================
// 97TH FUSION. The RETENTION-CURVE axis. Given a set of (t, retention)
// observations where retention ∈ (0,1], fit an exponential decay
//
//   r(t) = r0 * exp(-lambda * t)
//
// via linear regression on (t, ln(retention)):
//
//   slope     = ( n * Σ(t_i * y_i) - Σt_i * Σy_i ) / ( n * Σt_i^2 - (Σt_i)^2 )
//   intercept = mean(y) - slope * mean(t)
//   r0     = exp(intercept)
//   lambda = -slope
//   half-life = ln(2) / lambda   (NaN when lambda <= 0)
//   r-squared computed against ln(retention) targets.
//
// Reports r0, lambda, halfLife, rSquared, sample count.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record RetentionSample(double T, double Retention)
{
    public double T { get; } = T < 0
        ? throw new ArgumentOutOfRangeException(nameof(T), "T must be >= 0.")
        : T;
    public double Retention { get; } = Retention <= 0 || Retention > 1
        ? throw new ArgumentOutOfRangeException(nameof(Retention), "Retention must be in (0,1].")
        : Retention;
}

public sealed record RetentionFitReport(
    int SampleCount,
    double R0,
    double Lambda,
    double HalfLife,
    double RSquared,
    bool Fitted,
    string Reason);

public static class RetentionCurveFitter
{
    private const string Ns = "VL.cog.retention";

    public static RetentionFitReport Fit(IEnumerable<RetentionSample> samples)
    {
        ArgumentNullException.ThrowIfNull(samples);
        var arr = samples.ToArray();
        int n = arr.Length;

        if (n < 2)
        {
            return new RetentionFitReport(n, 0, 0, double.NaN, 0, false,
                $"{Ns}: need >= 2 samples to fit; got {n}.");
        }

        double[] xs = arr.Select(s => s.T).ToArray();
        double[] ys = arr.Select(s => Math.Log(s.Retention)).ToArray();

        double sx = xs.Sum();
        double sy = ys.Sum();
        double sxx = xs.Sum(x => x * x);
        double sxy = xs.Zip(ys, (x, y) => x * y).Sum();

        double denom = n * sxx - sx * sx;
        if (Math.Abs(denom) < 1e-12)
        {
            return new RetentionFitReport(n, 0, 0, double.NaN, 0, false,
                $"{Ns}: degenerate t-values (zero variance); cannot fit.");
        }

        double slope = (n * sxy - sx * sy) / denom;
        double intercept = (sy - slope * sx) / n;
        double r0 = Math.Exp(intercept);
        double lambda = -slope;
        double halfLife = lambda > 0 ? Math.Log(2) / lambda : double.NaN;

        // r-squared on ln(retention)
        double meanY = sy / n;
        double ssTot = ys.Sum(y => (y - meanY) * (y - meanY));
        double ssRes = 0;
        for (int i = 0; i < n; i++)
        {
            double pred = intercept + slope * xs[i];
            ssRes += (ys[i] - pred) * (ys[i] - pred);
        }
        double r2 = ssTot < 1e-12 ? 1.0 : 1.0 - ssRes / ssTot;

        string reason = $"{Ns}: fitted over {n} sample(s); r0={r0:F4}, lambda={lambda:F4}, halfLife={(double.IsNaN(halfLife) ? "NaN" : halfLife.ToString("F2"))}, R^2={r2:F4}.";
        return new RetentionFitReport(n, r0, lambda, halfLife, r2, true, reason);
    }
}
