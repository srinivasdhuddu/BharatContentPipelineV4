// ============================================================================
// AutoCalibrator — Innovation 5.9be
// ============================================================================
// 79TH FUSION. The AUTO-TUNE axis. Given a sample-table (parameter x →
// observed y) and a target value T, find the parameter x* such that
// y(x*) ≈ T using bisection over a strictly monotone series.
//
// Algorithm:
//   1. Validate samples sorted ascending by x and y is monotone (either
//      non-decreasing or non-increasing).
//   2. If T outside [y_min..y_max], report Converged=false and return
//      the closest endpoint x.
//   3. Otherwise locate the bracket [x_lo,x_hi] where y crosses T,
//      then run bisection on linear interpolation until |y(x)-T| ≤ tol
//      or maxIters reached.
//
// Pure: no I/O, no clock, no DI.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record CalibrationSample(double X, double Y);

public sealed record AutoCalibrationReport(
    int SampleCount,
    double Target,
    bool Converged,
    double FittedX,
    double FittedY,
    double Residual,
    int Iterations,
    string Direction,
    string Reason);

public static class AutoCalibrator
{
    private const string Ns = "VL.cog.autocalibrate";

    public static AutoCalibrationReport Fit(
        IReadOnlyList<CalibrationSample> samples,
        double target,
        double tolerance = 1e-6,
        int maxIters = 64)
    {
        ArgumentNullException.ThrowIfNull(samples);
        if (samples.Count < 2)
            throw new ArgumentException("At least two samples required.", nameof(samples));
        if (!(tolerance > 0))
            throw new ArgumentOutOfRangeException(nameof(tolerance), "Tolerance must be > 0.");
        if (maxIters < 1)
            throw new ArgumentOutOfRangeException(nameof(maxIters), "maxIters must be >= 1.");

        for (int i = 1; i < samples.Count; i++)
            if (samples[i].X <= samples[i - 1].X)
                throw new ArgumentException($"{Ns}: samples must be strictly increasing in X.");

        bool nonDec = true, nonInc = true;
        for (int i = 1; i < samples.Count; i++)
        {
            if (samples[i].Y < samples[i - 1].Y) nonDec = false;
            if (samples[i].Y > samples[i - 1].Y) nonInc = false;
        }
        if (!nonDec && !nonInc)
            throw new ArgumentException($"{Ns}: Y series must be monotone.");
        string direction = nonDec ? "increasing" : "decreasing";

        double yLo = samples[0].Y, yHi = samples[^1].Y;
        double yMin = Math.Min(yLo, yHi), yMax = Math.Max(yLo, yHi);

        if (target < yMin || target > yMax)
        {
            // Closest endpoint
            var ep = Math.Abs(samples[0].Y - target) <= Math.Abs(samples[^1].Y - target)
                ? samples[0] : samples[^1];
            string reason = $"{Ns}: target {target:F3} outside observed range [{yMin:F3}..{yMax:F3}]; clamped.";
            return new AutoCalibrationReport(samples.Count, target, false, ep.X, ep.Y,
                ep.Y - target, 0, direction, reason);
        }

        // locate bracket
        int idx = -1;
        for (int i = 0; i < samples.Count - 1; i++)
        {
            double a = samples[i].Y, b = samples[i + 1].Y;
            double lo = Math.Min(a, b), hi = Math.Max(a, b);
            if (target >= lo && target <= hi)
            {
                idx = i;
                break;
            }
        }
        if (idx < 0)
        {
            return new AutoCalibrationReport(samples.Count, target, false, samples[0].X, samples[0].Y,
                samples[0].Y - target, 0, direction, $"{Ns}: bracket not found.");
        }

        double xLo = samples[idx].X, xHi = samples[idx + 1].X;
        double yA = samples[idx].Y, yB = samples[idx + 1].Y;
        double xMid = xLo, yMid = yA;
        int iters = 0;
        for (; iters < maxIters; iters++)
        {
            // linear-interp guess on the bracket toward the target
            double frac = (yB - yA) == 0 ? 0.5 : (target - yA) / (yB - yA);
            if (frac < 0) frac = 0;
            if (frac > 1) frac = 1;
            xMid = xLo + frac * (xHi - xLo);
            yMid = yA + frac * (yB - yA);
            if (Math.Abs(yMid - target) <= tolerance) break;

            // shrink toward the side that brackets target
            if ((yA <= target && target <= yMid) || (yA >= target && target >= yMid))
            {
                xHi = xMid; yB = yMid;
            }
            else
            {
                xLo = xMid; yA = yMid;
            }
        }

        double residual = yMid - target;
        bool converged = Math.Abs(residual) <= tolerance;
        string reasonOk = $"{Ns}: bisection on {direction} series; iters={iters}, residual={residual:E3}, converged={converged}.";
        return new AutoCalibrationReport(samples.Count, target, converged, xMid, yMid, residual, iters, direction, reasonOk);
    }
}
