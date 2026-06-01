using System;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record DivergenceResult(
    double KlPq,
    double KlQp,
    double SymmetricKl,
    double JensenShannon,
    string Reason);

/// <summary>
/// Symmetrised divergences between two discrete probability distributions:
///   D_KL(P||Q) = sum P log(P/Q)
///   J(P,Q) = D_KL(P||Q) + D_KL(Q||P)         (Jeffreys / symmetric KL)
///   JSD(P,Q) = 0.5 D_KL(P||M) + 0.5 D_KL(Q||M),  M = (P+Q)/2
/// JSD is bounded in [0, log 2] (nats) and its square root is a metric.
/// </summary>
public static class KullbackLeiblerSymmetrisedJsd
{
    private const string Ns = "VL.cog.jsd";

    public static DivergenceResult Compute(double[] p, double[] q)
    {
        if (p is null) throw new ArgumentNullException(nameof(p));
        if (q is null) throw new ArgumentNullException(nameof(q));
        if (p.Length == 0) throw new ArgumentException("p must be non-empty.", nameof(p));
        if (p.Length != q.Length) throw new ArgumentException("p and q must have the same length.", nameof(q));
        double sP = 0, sQ = 0;
        for (int i = 0; i < p.Length; i++)
        {
            if (!(p[i] >= 0)) throw new ArgumentOutOfRangeException(nameof(p), "non-negative required.");
            if (!(q[i] >= 0)) throw new ArgumentOutOfRangeException(nameof(q), "non-negative required.");
            sP += p[i]; sQ += q[i];
        }
        if (Math.Abs(sP - 1.0) > 1e-9) throw new ArgumentException("p must sum to 1.", nameof(p));
        if (Math.Abs(sQ - 1.0) > 1e-9) throw new ArgumentException("q must sum to 1.", nameof(q));

        double klPq = 0, klQp = 0, jsd = 0;
        for (int i = 0; i < p.Length; i++)
        {
            double m = 0.5 * (p[i] + q[i]);
            if (p[i] > 0)
            {
                if (!(q[i] > 0)) throw new ArgumentException("D_KL(P||Q) undefined: q has zero where p>0.", nameof(q));
                klPq += p[i] * Math.Log(p[i] / q[i]);
                if (m > 0) jsd += 0.5 * p[i] * Math.Log(p[i] / m);
            }
            if (q[i] > 0)
            {
                if (!(p[i] > 0)) throw new ArgumentException("D_KL(Q||P) undefined: p has zero where q>0.", nameof(p));
                klQp += q[i] * Math.Log(q[i] / p[i]);
                if (m > 0) jsd += 0.5 * q[i] * Math.Log(q[i] / m);
            }
        }
        double sym = klPq + klQp;
        return new DivergenceResult(klPq, klQp, sym, jsd, $"{Ns} n={p.Length}, KL(p||q)={klPq:G6}, KL(q||p)={klQp:G6}, JSD={jsd:G6}");
    }
}
