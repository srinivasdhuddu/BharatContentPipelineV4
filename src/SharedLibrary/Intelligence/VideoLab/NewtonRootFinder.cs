using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>
/// Newton-Raphson root finder: x_{n+1} = x_n - f(x_n) / f'(x_n).
/// Converges quadratically near simple roots when f' stays bounded away from 0.
/// Pure projection - no I/O, no clock, caller supplies f and f'.
/// </summary>
public static class NewtonRootFinder
{
    private const string Ns = "VL.cog.newton";

    public static NewtonReport Find(
        Func<double, double> f,
        Func<double, double> fPrime,
        double initialGuess,
        double tolerance = 1e-10,
        int maxIterations = 100)
    {
        ArgumentNullException.ThrowIfNull(f);
        ArgumentNullException.ThrowIfNull(fPrime);
        if (tolerance <= 0)
            throw new ArgumentOutOfRangeException(nameof(tolerance), "tolerance must be > 0.");
        if (maxIterations <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxIterations), "maxIterations must be > 0.");
        if (double.IsNaN(initialGuess) || double.IsInfinity(initialGuess))
            throw new ArgumentException("initialGuess must be finite.", nameof(initialGuess));

        var x = initialGuess;
        var iterates = new List<double> { x };
        var converged = false;
        var iters = 0;
        var stalled = false;

        for (var k = 0; k < maxIterations; k++)
        {
            iters = k + 1;
            var fx = f(x);
            if (Math.Abs(fx) < tolerance) { converged = true; break; }

            var dfx = fPrime(x);
            if (dfx == 0.0 || double.IsNaN(dfx))
            {
                stalled = true;
                break;
            }

            var step = fx / dfx;
            var xNext = x - step;
            iterates.Add(xNext);

            if (Math.Abs(xNext - x) < tolerance)
            {
                x = xNext;
                if (Math.Abs(f(x)) < tolerance) converged = true;
                break;
            }
            x = xNext;
        }

        var residual = converged || !stalled ? f(x) : double.NaN;
        var reason = $"{Ns}: iters={iters} converged={converged} stalled={stalled} " +
                     $"root={x:F12} residual={residual:F3e}";
        return new NewtonReport(x, iters, converged, residual, iterates, reason);
    }
}

public sealed record NewtonReport(
    double Root,
    int Iterations,
    bool Converged,
    double Residual,
    IReadOnlyList<double> Iterates,
    string Reason);
