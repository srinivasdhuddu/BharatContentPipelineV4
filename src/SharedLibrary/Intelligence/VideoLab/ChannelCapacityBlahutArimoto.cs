using System;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record ChannelCapacityResult(
    double[] InputDistribution,
    double Capacity,
    int Iters,
    string Reason);

/// <summary>
/// Blahut-Arimoto algorithm for computing the capacity of a discrete
/// memoryless channel given transition matrix Q[x,y] = p(y|x). Iterates:
///   r_x = p_x * exp( sum_y Q[x,y] * log(Q[x,y] / sum_x' p_x' Q[x',y]) )
///   p_x = r_x / sum_x' r_x'
/// Capacity in nats; convergence is monotone with rate O(log|X| / t).
/// </summary>
public static class ChannelCapacityBlahutArimoto
{
    private const string Ns = "VL.cog.bacap";

    public static ChannelCapacityResult Compute(double[,] q, int maxIter = 1000, double tol = 1e-10)
    {
        if (q is null) throw new ArgumentNullException(nameof(q));
        int X = q.GetLength(0), Y = q.GetLength(1);
        if (X == 0 || Y == 0) throw new ArgumentException("q must be non-empty.", nameof(q));
        if (maxIter <= 0) throw new ArgumentOutOfRangeException(nameof(maxIter));
        if (!(tol > 0)) throw new ArgumentOutOfRangeException(nameof(tol));
        for (int x = 0; x < X; x++)
        {
            double s = 0;
            for (int y = 0; y < Y; y++) { if (!(q[x, y] >= 0)) throw new ArgumentOutOfRangeException(nameof(q)); s += q[x, y]; }
            if (Math.Abs(s - 1.0) > 1e-9) throw new ArgumentException("rows of q must sum to 1.", nameof(q));
        }

        var p = new double[X];
        for (int x = 0; x < X; x++) p[x] = 1.0 / X;
        double cap = 0;
        int it = 0;
        for (it = 0; it < maxIter; it++)
        {
            // q_y = sum_x p_x * Q[x,y].
            var qy = new double[Y];
            for (int y = 0; y < Y; y++)
            {
                double s = 0;
                for (int x = 0; x < X; x++) s += p[x] * q[x, y];
                qy[y] = s;
            }
            // r_x = p_x * exp(D(Q[x,.] || q_y)).
            var r = new double[X];
            double rSum = 0;
            for (int x = 0; x < X; x++)
            {
                double d = 0;
                for (int y = 0; y < Y; y++)
                {
                    if (q[x, y] > 0 && qy[y] > 0) d += q[x, y] * Math.Log(q[x, y] / qy[y]);
                }
                r[x] = p[x] * Math.Exp(d);
                rSum += r[x];
            }
            if (rSum <= 0) break;
            double newCap = Math.Log(rSum);
            double diff = Math.Abs(newCap - cap);
            cap = newCap;
            for (int x = 0; x < X; x++) p[x] = r[x] / rSum;
            if (diff < tol) { it++; break; }
        }
        return new ChannelCapacityResult(p, cap, it, $"{Ns} X={X}, Y={Y}, C={cap:G6} nats, iters={it}");
    }
}
