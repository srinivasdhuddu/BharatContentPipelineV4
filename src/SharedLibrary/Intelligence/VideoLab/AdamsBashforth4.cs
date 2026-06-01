using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>
/// Explicit 4-step Adams-Bashforth multistep integrator. Uses RK4 to
/// bootstrap the first 3 steps (so we have f-values at t_n, t_{n-1},
/// t_{n-2}, t_{n-3}), then steps with
/// y_{n+1} = y_n + h/24 * (55 f_n - 59 f_{n-1} + 37 f_{n-2} - 9 f_{n-3}).
/// 4th-order accurate, no implicit solve.
/// </summary>
public static class AdamsBashforth4
{
    private const string Ns = "VL.cog.ab4";

    public static OdeTrajectory Solve(
        Func<double, double[], double[]> f,
        double[] y0, double t0, double tEnd, int steps)
    {
        if (f is null) throw new ArgumentNullException(nameof(f));
        if (y0 is null) throw new ArgumentNullException(nameof(y0));
        if (y0.Length == 0) throw new ArgumentException("y0 must be non-empty.", nameof(y0));
        if (steps < 4) throw new ArgumentOutOfRangeException(nameof(steps), "AB4 requires steps>=4.");
        if (!(tEnd > t0)) throw new ArgumentException("tEnd must exceed t0.");

        int d = y0.Length;
        double h = (tEnd - t0) / steps;

        // Bootstrap with RK4 for 3 steps.
        var boot = RungeKutta4.Solve(f, y0, t0, t0 + 3 * h, 3);
        var ts = new double[steps + 1];
        var ys = new double[steps + 1][];
        for (int i = 0; i < 4; i++) { ts[i] = boot.Times[i]; ys[i] = (double[])boot.States[i].Clone(); }

        // Cache f values for last 4 indices.
        var f0 = f(ts[0], ys[0]);
        var f1 = f(ts[1], ys[1]);
        var f2 = f(ts[2], ys[2]);
        var f3 = f(ts[3], ys[3]);

        for (int n = 3; n < steps; n++)
        {
            var yNext = new double[d];
            for (int i = 0; i < d; i++)
                yNext[i] = ys[n][i] + h / 24.0 *
                    (55 * f3[i] - 59 * f2[i] + 37 * f1[i] - 9 * f0[i]);
            ts[n + 1] = ts[n] + h;
            ys[n + 1] = yNext;
            f0 = f1; f1 = f2; f2 = f3; f3 = f(ts[n + 1], yNext);
        }
        return new OdeTrajectory(ts, ys, $"{Ns} steps={steps}, h={h:G6}, dim={d}");
    }
}
