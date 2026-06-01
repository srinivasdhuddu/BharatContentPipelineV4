using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record ArmijoReport(
    double StepSize,
    int Backtracks,
    double InitialValue,
    double AcceptedValue,
    bool Accepted,
    string Reason);

/// <summary>
/// Armijo (backtracking) line search.
/// Given current x, descent direction d (with grad f(x)^T d &lt; 0), find step alpha
/// satisfying the sufficient-decrease (Armijo) condition:
///   f(x + alpha d) &lt;= f(x) + c1 * alpha * grad^T d.
/// Standard rule: start with alpha0, halve while condition fails (alpha &lt;- shrink * alpha).
/// </summary>
public static class LineSearchArmijo
{
    private const string Ns = "VL.cog.armijo";

    public static ArmijoReport Run(
        double[] x,
        double[] direction,
        double[] gradient,
        Func<double[], double> objective,
        double initialStep = 1.0,
        double c1 = 1e-4,
        double shrink = 0.5,
        int maxBacktracks = 50)
    {
        if (x is null) throw new ArgumentNullException(nameof(x));
        if (direction is null) throw new ArgumentNullException(nameof(direction));
        if (gradient is null) throw new ArgumentNullException(nameof(gradient));
        if (objective is null) throw new ArgumentNullException(nameof(objective));
        if (direction.Length != x.Length) throw new ArgumentException("direction length mismatch", nameof(direction));
        if (gradient.Length != x.Length) throw new ArgumentException("gradient length mismatch", nameof(gradient));
        if (initialStep <= 0) throw new ArgumentOutOfRangeException(nameof(initialStep));
        if (c1 <= 0 || c1 >= 1) throw new ArgumentOutOfRangeException(nameof(c1));
        if (shrink <= 0 || shrink >= 1) throw new ArgumentOutOfRangeException(nameof(shrink));
        if (maxBacktracks < 0) throw new ArgumentOutOfRangeException(nameof(maxBacktracks));

        int n = x.Length;
        double slope = 0;
        for (int i = 0; i < n; i++) slope += gradient[i] * direction[i];
        if (slope >= 0)
            throw new ArgumentException("direction is not a descent direction (grad^T d >= 0).", nameof(direction));

        double f0 = objective(x);
        double alpha = initialStep;
        var trial = new double[n];
        int back = 0;
        double fAlpha = double.NaN;
        bool accepted = false;

        for (back = 0; back <= maxBacktracks; back++)
        {
            for (int i = 0; i < n; i++) trial[i] = x[i] + alpha * direction[i];
            fAlpha = objective(trial);
            if (fAlpha <= f0 + c1 * alpha * slope) { accepted = true; break; }
            alpha *= shrink;
        }

        return new ArmijoReport(
            alpha, back, f0, fAlpha, accepted,
            $"{Ns}: n={n}, c1={c1}, shrink={shrink}, backtracks={back}, accepted={accepted}; sufficient-decrease.");
    }
}
