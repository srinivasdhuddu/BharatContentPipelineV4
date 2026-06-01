using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record OdeTrajectory(IReadOnlyList<double> Times, IReadOnlyList<double[]> States, string Reason);

/// <summary>
/// Classical 4th-order Runge-Kutta integrator (RK4) for vector ODEs y' = f(t, y).
/// One step: k1 = f(t, y); k2 = f(t+h/2, y+h k1/2); k3 = f(t+h/2, y+h k2/2);
/// k4 = f(t+h, y+h k3); y_{n+1} = y_n + h(k1 + 2k2 + 2k3 + k4)/6.
/// Local truncation error O(h^5), global O(h^4).
/// </summary>
public static class RungeKutta4
{
    private const string Ns = "VL.cog.rk4";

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

        var y = (double[])y0.Clone();
        double t = t0;
        for (int n = 0; n < steps; n++)
        {
            var k1 = f(t, y);
            var k2 = f(t + h / 2, Add(y, k1, h / 2));
            var k3 = f(t + h / 2, Add(y, k2, h / 2));
            var k4 = f(t + h, Add(y, k3, h));
            for (int i = 0; i < d; i++)
                y[i] = y[i] + h * (k1[i] + 2 * k2[i] + 2 * k3[i] + k4[i]) / 6.0;
            t += h;
            ts[n + 1] = t;
            ys[n + 1] = (double[])y.Clone();
        }
        return new OdeTrajectory(ts, ys, $"{Ns} steps={steps}, h={h:G6}, dim={d}");
    }

    private static double[] Add(double[] y, double[] k, double s)
    {
        var r = new double[y.Length];
        for (int i = 0; i < y.Length; i++) r[i] = y[i] + s * k[i];
        return r;
    }
}
