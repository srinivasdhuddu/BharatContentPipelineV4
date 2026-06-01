using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>
/// Jacobi iterative solver for linear systems A x = b.
/// Update rule: x_i^{k+1} = (b_i - sum_{j != i} A_ij * x_j^k) / A_ii.
/// Converges when A is strictly diagonally dominant (|A_ii| > sum_{j!=i} |A_ij|).
/// Pure projection - matrix is row-major IReadOnlyList&lt;IReadOnlyList&lt;double&gt;&gt;.
/// </summary>
public static class JacobiLinearSolver
{
    private const string Ns = "VL.cog.jacobi";

    public static JacobiReport Solve(
        IReadOnlyList<IReadOnlyList<double>> a,
        IReadOnlyList<double> b,
        double tolerance = 1e-10,
        int maxIterations = 1000)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        var n = a.Count;
        if (n == 0)
            throw new ArgumentException("Matrix must be non-empty.", nameof(a));
        if (b.Count != n)
            throw new ArgumentException("b length must match matrix dimension.", nameof(b));
        if (tolerance <= 0)
            throw new ArgumentOutOfRangeException(nameof(tolerance));
        if (maxIterations <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxIterations));

        for (var i = 0; i < n; i++)
        {
            if (a[i] is null || a[i].Count != n)
                throw new ArgumentException($"Matrix row {i} must have length {n}.", nameof(a));
            if (a[i][i] == 0.0)
                throw new ArgumentException($"Zero diagonal at row {i}.", nameof(a));
        }

        // Diagonal dominance projection.
        var dominant = true;
        for (var i = 0; i < n; i++)
        {
            double off = 0;
            for (var j = 0; j < n; j++) if (j != i) off += Math.Abs(a[i][j]);
            if (Math.Abs(a[i][i]) <= off) { dominant = false; break; }
        }

        var x = new double[n];
        var xNext = new double[n];
        var iters = 0;
        var converged = false;
        var maxDelta = double.PositiveInfinity;

        for (var k = 0; k < maxIterations; k++)
        {
            iters = k + 1;
            for (var i = 0; i < n; i++)
            {
                double s = 0;
                for (var j = 0; j < n; j++) if (j != i) s += a[i][j] * x[j];
                xNext[i] = (b[i] - s) / a[i][i];
            }

            maxDelta = 0;
            for (var i = 0; i < n; i++)
            {
                var d = Math.Abs(xNext[i] - x[i]);
                if (d > maxDelta) maxDelta = d;
            }

            // Swap buffers.
            (x, xNext) = (xNext, x);

            if (maxDelta < tolerance) { converged = true; break; }
        }

        // Residual ||Ax - b||_inf
        double residual = 0;
        for (var i = 0; i < n; i++)
        {
            double row = 0;
            for (var j = 0; j < n; j++) row += a[i][j] * x[j];
            var r = Math.Abs(row - b[i]);
            if (r > residual) residual = r;
        }

        var reason = $"{Ns}: n={n} iters={iters} converged={converged} dominant={dominant} " +
                     $"max_delta={maxDelta:F3e} residual_inf={residual:F3e}";
        return new JacobiReport(x, iters, converged, dominant, residual, reason);
    }
}

public sealed record JacobiReport(
    IReadOnlyList<double> Solution,
    int Iterations,
    bool Converged,
    bool DiagonallyDominant,
    double ResidualInf,
    string Reason);
