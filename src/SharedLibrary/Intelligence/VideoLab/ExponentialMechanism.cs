using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record ExponentialMechanismReport<TCandidate>(
    TCandidate Selected,
    int SelectedIndex,
    IReadOnlyList<double> Probabilities,
    double Epsilon,
    double SensitivityU,
    string Reason);

/// <summary>
/// McSherry-Talwar exponential mechanism: pick candidate r with probability
/// proportional to exp(eps * u(r) / (2 * Delta_u)), satisfying eps-DP.
/// Pure projection: caller supplies a uniform[0,1) draw to invert the CDF.
/// </summary>
public static class ExponentialMechanism
{
    private const string Ns = "VL.cog.expmech";

    public static ExponentialMechanismReport<TCandidate> Select<TCandidate>(
        IReadOnlyList<TCandidate> candidates,
        IReadOnlyList<double> utilities,
        double sensitivityU,
        double epsilon,
        double uniformSample)
    {
        if (candidates is null) throw new ArgumentNullException(nameof(candidates));
        if (utilities is null) throw new ArgumentNullException(nameof(utilities));
        if (candidates.Count == 0) throw new ArgumentException("candidates must be non-empty.", nameof(candidates));
        if (utilities.Count != candidates.Count)
            throw new ArgumentException("utilities count must match candidates count.", nameof(utilities));
        if (!double.IsFinite(sensitivityU) || sensitivityU <= 0)
            throw new ArgumentOutOfRangeException(nameof(sensitivityU), "sensitivityU must be > 0.");
        if (!double.IsFinite(epsilon) || epsilon <= 0)
            throw new ArgumentOutOfRangeException(nameof(epsilon), "epsilon must be > 0.");
        if (!double.IsFinite(uniformSample) || uniformSample < 0 || uniformSample >= 1)
            throw new ArgumentOutOfRangeException(nameof(uniformSample), "must be in [0,1).");

        // Subtract max for numerical stability: softmax invariance.
        double maxU = utilities.Max();
        double k = epsilon / (2.0 * sensitivityU);

        var weights = new double[utilities.Count];
        double sum = 0;
        for (int i = 0; i < utilities.Count; i++)
        {
            double w = Math.Exp(k * (utilities[i] - maxU));
            weights[i] = w;
            sum += w;
        }

        var probs = new double[utilities.Count];
        double cumulative = 0;
        int chosen = utilities.Count - 1;
        bool found = false;
        for (int i = 0; i < utilities.Count; i++)
        {
            probs[i] = weights[i] / sum;
            cumulative += probs[i];
            if (!found && uniformSample < cumulative)
            {
                chosen = i;
                found = true;
            }
        }

        return new ExponentialMechanismReport<TCandidate>(
            candidates[chosen], chosen, probs, epsilon, sensitivityU,
            $"{Ns}: |R|={candidates.Count}, k=eps/(2*Delta_u)={k:R}, picked idx {chosen}.");
    }
}
