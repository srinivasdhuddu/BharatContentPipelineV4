using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record PolicyIterationReport(
    IReadOnlyList<double> Values,
    IReadOnlyList<int> Policy,
    int Iterations,
    bool Converged,
    string Reason);

/// <summary>
/// Tabular policy iteration on a finite MDP (Howard 1960).
/// Alternates: (1) policy evaluation -- iterate V_pi(s) = R(s,pi(s)) + gamma sum P(s'|s,pi(s)) V_pi(s')
///             (2) policy improvement -- pi(s) = argmax_a [ R(s,a) + gamma sum P V ].
/// Terminates in finitely many improvement steps (policy space is finite); each step strictly improves.
/// </summary>
public static class PolicyIterationProjector
{
    private const string Ns = "VL.cog.pi";

    public static PolicyIterationReport Run(
        IReadOnlyList<double[]> rewards,
        IReadOnlyList<double[][]> transitions,
        double gamma,
        double evalTolerance = 1e-9,
        int maxImprovements = 1000,
        int maxEvalIterations = 10000)
    {
        if (rewards is null) throw new ArgumentNullException(nameof(rewards));
        if (transitions is null) throw new ArgumentNullException(nameof(transitions));
        int S = rewards.Count;
        if (S == 0) throw new ArgumentException("rewards is empty", nameof(rewards));
        int A = rewards[0].Length;
        if (A == 0) throw new ArgumentException("zero actions", nameof(rewards));
        if (transitions.Count != S) throw new ArgumentException("transitions row count != S", nameof(transitions));
        if (gamma < 0 || gamma >= 1) throw new ArgumentOutOfRangeException(nameof(gamma));
        if (evalTolerance <= 0) throw new ArgumentOutOfRangeException(nameof(evalTolerance));
        if (maxImprovements <= 0) throw new ArgumentOutOfRangeException(nameof(maxImprovements));
        if (maxEvalIterations <= 0) throw new ArgumentOutOfRangeException(nameof(maxEvalIterations));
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

        var pi = new int[S];
        var V = new double[S];
        bool stable = false;
        int outer;
        for (outer = 0; outer < maxImprovements; outer++)
        {
            // Policy evaluation: iterate until sup-norm change <= evalTolerance.
            for (int it = 0; it < maxEvalIterations; it++)
            {
                double delta = 0;
                for (int s = 0; s < S; s++)
                {
                    int a = pi[s];
                    var p = transitions[s][a];
                    double future = 0;
                    for (int sp = 0; sp < S; sp++) future += p[sp] * V[sp];
                    double v = rewards[s][a] + gamma * future;
                    double d = Math.Abs(v - V[s]);
                    if (d > delta) delta = d;
                    V[s] = v;
                }
                if (delta <= evalTolerance) break;
            }

            // Policy improvement.
            stable = true;
            for (int s = 0; s < S; s++)
            {
                int bestA = pi[s];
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
                if (bestA != pi[s]) { stable = false; pi[s] = bestA; }
            }
            if (stable) { outer++; break; }
        }

        return new PolicyIterationReport(V, pi, outer, stable,
            $"{Ns}: S={S}, A={A}, gamma={gamma}, improvements={outer}, stable={stable}.");
    }
}
