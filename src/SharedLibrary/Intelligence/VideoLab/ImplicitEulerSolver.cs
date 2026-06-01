using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>
/// Implicit (backward) Euler integrator y_{n+1} = y_n + h f(t_{n+1}, y_{n+1}).
/// Solves the implicit equation by Newton-Raphson with finite-difference
/// Jacobian: at each step we drive G(y) = y - y_n - h f(t_{n+1}, y) to zero.
/// The Jacobian J = I - h * df/dy is approximated by forward differences with
/// step eps_i = sqrt(eps_machine) * max(1, |y_i|), then solved by Gaussian
/// elimination with partial pivoting. A-stable: stable for all h on
/// Re(lambda) &lt; 0 (does not blow up like fixed-point would).
/// </summary>
public static class ImplicitEulerSolver
{
    private const string Ns = "VL.cog.beuler";
    private const int MaxIter = 50;
    private const double Tol = 1e-12;

    public static OdeTrajectory Solve(
        Func<double, double[], double[]> f,
        double[] y0, double t0, double tEnd, int steps)
    {
        if (f is null) throw new ArgumentNullException(nameof(f));
        if (y0 is null) throw new ArgumentNullException(nameof(y0));
        if (y0.Length == 0) throw new ArgumentException("y0 must be non-empty.", nameof(y0));
        if (steps <= 0) throw new ArgumentOutOfRangeException(nameof(steps), "steps must be positive.");
        if (!(tEnd > t0)) throw new ArgumentException("tEnd must exceed t0.");

        int d = y0.Length;
        double h = (tEnd - t0) / steps;
        var ts = new double[steps + 1];
        var ys = new double[steps + 1][];
        ts[0] = t0; ys[0] = (double[])y0.Clone();

        for (int n = 0; n < steps; n++)
        {
            double tNext = ts[n] + h;
            var yPrev = ys[n];
            var y = (double[])yPrev.Clone(); // initial guess

            for (int it = 0; it < MaxIter; it++)
            {
                var fy = f(tNext, y);
                var G = new double[d];
                for (int i = 0; i < d; i++) G[i] = y[i] - yPrev[i] - h * fy[i];

                double maxG = 0;
                for (int i = 0; i < d; i++) if (Math.Abs(G[i]) > maxG) maxG = Math.Abs(G[i]);
                if (maxG < Tol) break;

                // Finite-difference Jacobian J = I - h * df/dy.
                double sqrtEps = Math.Sqrt(2.220446049250313e-16);
                var J = new double[d, d];
                for (int j = 0; j < d; j++)
                {
                    double eps = sqrtEps * Math.Max(1.0, Math.Abs(y[j]));
                    var yPert = (double[])y.Clone();
                    yPert[j] += eps;
                    var fPert = f(tNext, yPert);
                    for (int i = 0; i < d; i++)
                        J[i, j] = (i == j ? 1.0 : 0.0) - h * (fPert[i] - fy[i]) / eps;
                }

                var delta = SolveLinear(J, G, d);
                double maxDelta = 0;
                for (int i = 0; i < d; i++)
                {
                    y[i] -= delta[i];
                    if (Math.Abs(delta[i]) > maxDelta) maxDelta = Math.Abs(delta[i]);
                }
                if (maxDelta < Tol) break;
            }

            ts[n + 1] = tNext;
            ys[n + 1] = y;
        }
        return new OdeTrajectory(ts, ys, $"{Ns} steps={steps}, h={h:G6}, dim={d}");
    }

    /// <summary>Solve A x = b in place via Gaussian elimination with partial pivoting.</summary>
    private static double[] SolveLinear(double[,] A, double[] b, int d)
    {
        var M = new double[d, d + 1];
        for (int i = 0; i < d; i++)
        {
            for (int j = 0; j < d; j++) M[i, j] = A[i, j];
            M[i, d] = b[i];
        }
        for (int k = 0; k < d; k++)
        {
            int piv = k;
            double max = Math.Abs(M[k, k]);
            for (int i = k + 1; i < d; i++) if (Math.Abs(M[i, k]) > max) { max = Math.Abs(M[i, k]); piv = i; }
            if (piv != k) for (int j = 0; j <= d; j++) (M[k, j], M[piv, j]) = (M[piv, j], M[k, j]);
            if (M[k, k] == 0) M[k, k] = 1e-300;
            for (int i = k + 1; i < d; i++)
            {
                double factor = M[i, k] / M[k, k];
                for (int j = k; j <= d; j++) M[i, j] -= factor * M[k, j];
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
