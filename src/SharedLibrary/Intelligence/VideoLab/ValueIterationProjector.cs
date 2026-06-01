using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record ValueIterationReport(
    IReadOnlyList<double> Values,
    IReadOnlyList<int> GreedyPolicy,
    int Iterations,
    double FinalDelta,
    bool Converged,
    string Reason);

/// <summary>
/// Tabular value iteration on a finite MDP (Bellman 1957).
/// Update: V(s) &lt;- max_a [ R(s,a) + gamma sum_{s'} P(s'|s,a) V(s') ].
/// gamma in [0,1) =&gt; Bellman operator is a gamma-contraction in sup-norm
/// =&gt; ||V_{k+1} - V*||_inf &lt;= gamma ||V_k - V*||_inf.
/// Inputs: rewards[s][a], transitions[s][a][s'].
/// </summary>
public static class ValueIterationProjector
{
    private const string Ns = "VL.cog.vi";

    public static ValueIterationReport Run(
        IReadOnlyList<double[]> rewards,
        IReadOnlyList<double[][]> transitions,
        double gamma,
        double tolerance = 1e-9,
        int maxIterations = 10000)
    {
        if (rewards is null) throw new ArgumentNullException(nameof(rewards));
        if (transitions is null) throw new ArgumentNullException(nameof(transitions));
        int S = rewards.Count;
        if (S == 0) throw new ArgumentException("rewards is empty", nameof(rewards));
        int A = rewards[0].Length;
        if (A == 0) throw new ArgumentException("zero actions", nameof(rewards));
        if (transitions.Count != S) throw new ArgumentException("transitions row count != S", nameof(transitions));
        if (gamma < 0 || gamma >= 1) throw new ArgumentOutOfRangeException(nameof(gamma));
        if (tolerance <= 0) throw new ArgumentOutOfRangeException(nameof(tolerance));
        if (maxIterations <= 0) throw new ArgumentOutOfRangeException(nameof(maxIterations));
        for (int s = 0; s < S; s++)
        {
            if (rewards[s] is null || rewards[s].Length != A) throw new ArgumentException($"rewards[{s}] shape", nameof(rewards));
            if (transitions[s] is null || transitions[s].Length != A) throw new ArgumentException($"transitions[{s}] shape", nameof(transitions));
            for (int a = 0; a < A; a++)
            {
                var p = transitions[s][a];
                if (p is null || p.Length != S) throw new ArgumentException($"transitions[{s}][{a}] shape", nameof(transitions));
                double sum = 0;
                for (int sp = 0; sp < S; sp++)
                {
                    if (p[sp] < 0) throw new ArgumentOutOfRangeException(nameof(transitions), "negative probability");
                    sum += p[sp];
                }
                if (Math.Abs(sum - 1.0) > 1e-6)
                    throw new ArgumentException($"transitions[{s}][{a}] does not sum to 1 (={sum}).", nameof(transitions));
            }
        }

        var V = new double[S];
        var Vnew = new double[S];
        double delta = 0;
        bool converged = false;
        int k;
        for (k = 0; k < maxIterations; k++)
        {
            delta = 0;
            for (int s = 0; s < S; s++)
            {
                double best = double.NegativeInfinity;
                for (int a = 0; a < A; a++)
                {
                    double q = rewards[s][a];
                    var p = transitions[s][a];
                    double future = 0;
                    for (int sp = 0; sp < S; sp++) future += p[sp] * V[sp];
                    q += gamma * future;
                    if (q > best) best = q;
                }
                Vnew[s] = best;
                double d = Math.Abs(Vnew[s] - V[s]);
                if (d > delta) delta = d;
            }
            (V, Vnew) = (Vnew, V);
            if (delta <= tolerance) { converged = true; k++; break; }
        }

        // Extract greedy policy.
        var pi = new int[S];
        for (int s = 0; s < S; s++)
        {
            int bestA = 0;
            double bestQ = double.NegativeInfinity;
            for (int a = 0; a < A; a++)
            {
                double q = rewards[s][a];
                var p = transitions[s][a];
                double future = 0;
                for (int sp = 0; sp < S; sp++) future += p[sp] * V[sp];
                q += gamma * future;
                if (q > bestQ) { bestQ = q; bestA = a; }
            }
            pi[s] = bestA;
        }

        return new ValueIterationReport(V, pi, k, delta, converged,
            $"{Ns}: S={S}, A={A}, gamma={gamma}, iters={k}, converged={converged}; Bellman gamma-contraction.");
    }
}
