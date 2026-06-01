using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record InteriorPointResult(
    double[] X,
    double Objective,
    int OuterIters,
    string Reason);

/// <summary>
/// Log-barrier interior-point method for box-constrained QP:
/// minimise (1/2) x^T Q x + c^T x s.t. lo &lt;= x &lt;= hi.
/// Builds the barrier f_t(x) = t * obj(x) - sum log(x - lo) - sum log(hi - x)
/// and solves a sequence (t = mu^k * t0) by Newton's method on the
/// unconstrained barrier subproblem. Newton system is symmetric positive
/// definite: H = t * Q + diag(1/(x-lo)^2 + 1/(hi-x)^2). Outer iterations
/// stop when 2n/t &lt;= eps (duality-gap-style guarantee). Q must be PSD.
/// </summary>
public static class InteriorPointBarrier
{
    private const string Ns = "VL.cog.ipm";
    private const int InnerMax = 50;
    private const double InnerTol = 1e-10;

    public static InteriorPointResult Solve(
        double[,] Q, double[] c, double[] lo, double[] hi,
        double tol = 1e-8, double mu = 10.0, double t0 = 1.0)
    {
        if (Q is null) throw new ArgumentNullException(nameof(Q));
        if (c is null) throw new ArgumentNullException(nameof(c));
        if (lo is null) throw new ArgumentNullException(nameof(lo));
        if (hi is null) throw new ArgumentNullException(nameof(hi));
        int n = c.Length;
        if (n == 0) throw new ArgumentException("c must be non-empty.", nameof(c));
        if (Q.GetLength(0) != n || Q.GetLength(1) != n) throw new ArgumentException("Q must be n x n.", nameof(Q));
        if (lo.Length != n || hi.Length != n) throw new ArgumentException("lo,hi length mismatch.");
        for (int i = 0; i < n; i++) if (!(lo[i] < hi[i])) throw new ArgumentException("require lo[i] < hi[i].", nameof(lo));
        if (!(tol > 0)) throw new ArgumentOutOfRangeException(nameof(tol));
        if (!(mu > 1)) throw new ArgumentOutOfRangeException(nameof(mu));
        if (!(t0 > 0)) throw new ArgumentOutOfRangeException(nameof(t0));

        // Strictly feasible start: midpoint.
        var x = new double[n];
        for (int i = 0; i < n; i++) x[i] = 0.5 * (lo[i] + hi[i]);

        double t = t0;
        int outer = 0;
        while (2.0 * n / t > tol)
        {
            // Newton on f_t(x).
            for (int it = 0; it < InnerMax; it++)
            {
                // Gradient: t*(Q x + c) + sum [-1/(x-lo) + 1/(hi-x)]
                var g = new double[n];
                for (int i = 0; i < n; i++)
                {
                    double qx = 0;
                    for (int j = 0; j < n; j++) qx += Q[i, j] * x[j];
                    g[i] = t * (qx + c[i]) - 1.0 / (x[i] - lo[i]) + 1.0 / (hi[i] - x[i]);
                }
                // Hessian: t*Q + diag(1/(x-lo)^2 + 1/(hi-x)^2).
                var H = new double[n, n];
                for (int i = 0; i < n; i++)
                {
                    for (int j = 0; j < n; j++) H[i, j] = t * Q[i, j];
                    double dl = x[i] - lo[i], du = hi[i] - x[i];
                    H[i, i] += 1.0 / (dl * dl) + 1.0 / (du * du);
                }
                var dx = SolveLinear(H, g, n);
                // Newton decrement squared lambda^2 = g^T (-dx) (since dx solves H dx = g, step is -dx).
                double dec2 = 0; for (int i = 0; i < n; i++) dec2 += g[i] * dx[i];
                if (dec2 / 2.0 < InnerTol) break;
                // Backtracking line search to remain strictly feasible.
                double step = 1.0;
                for (int i = 0; i < n; i++)
                {
                    if (dx[i] > 0) step = Math.Min(step, 0.99 * (x[i] - lo[i]) / dx[i]);
                    else if (dx[i] < 0) step = Math.Min(step, 0.99 * (x[i] - hi[i]) / dx[i]);
                }
                // Armijo on f_t.
                double f0 = BarrierObj(Q, c, lo, hi, x, t, n);
                while (step > 1e-20)
                {
                    var xt = new double[n];
                    bool feas = true;
                    for (int i = 0; i < n; i++)
                    {
                        xt[i] = x[i] - step * dx[i];
                        if (xt[i] <= lo[i] || xt[i] >= hi[i]) { feas = false; break; }
                    }
                    if (feas)
                    {
                        double f1 = BarrierObj(Q, c, lo, hi, xt, t, n);
                        if (f1 <= f0 - 0.25 * step * dec2) { x = xt; break; }
                    }
                    step *= 0.5;
                }
            }
            outer++;
            t *= mu;
            if (outer > 200) break;
        }

        double obj = 0;
        for (int i = 0; i < n; i++)
        {
            double qx = 0;
            for (int j = 0; j < n; j++) qx += Q[i, j] * x[j];
            obj += 0.5 * x[i] * qx + c[i] * x[i];
        }
        return new InteriorPointResult(x, obj, outer, $"{Ns} n={n}, outer={outer}, obj={obj:G6}");
    }

    private static double BarrierObj(double[,] Q, double[] c, double[] lo, double[] hi, double[] x, double t, int n)
    {
        double f = 0;
        for (int i = 0; i < n; i++)
        {
            double qx = 0; for (int j = 0; j < n; j++) qx += Q[i, j] * x[j];
            f += 0.5 * x[i] * qx + c[i] * x[i];
        }
        f *= t;
        for (int i = 0; i < n; i++)
        {
            f -= Math.Log(x[i] - lo[i]);
            f -= Math.Log(hi[i] - x[i]);
        }
        return f;
    }

    private static double[] SolveLinear(double[,] A, double[] b, int d)
    {
        var M = new double[d, d + 1];
        for (int i = 0; i < d; i++) { for (int j = 0; j < d; j++) M[i, j] = A[i, j]; M[i, d] = b[i]; }
        for (int k = 0; k < d; k++)
        {
            int piv = k; double max = Math.Abs(M[k, k]);
            for (int i = k + 1; i < d; i++) if (Math.Abs(M[i, k]) > max) { max = Math.Abs(M[i, k]); piv = i; }
            if (piv != k) for (int j = 0; j <= d; j++) (M[k, j], M[piv, j]) = (M[piv, j], M[k, j]);
            if (M[k, k] == 0) M[k, k] = 1e-300;
            for (int i = k + 1; i < d; i++)
            {
                double f = M[i, k] / M[k, k];
                for (int j = k; j <= d; j++) M[i, j] -= f * M[k, j];
            }
        }
        var x = new double[d];
        for (int i = d - 1; i >= 0; i--)
        {
            double s = M[i, d];
            for (int j = i + 1; j < d; j++) s -= M[i, j] * x[j];
            x[i] = s / M[i, i];
        }
        return x;
    }
}
