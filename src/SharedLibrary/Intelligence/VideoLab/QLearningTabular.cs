using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record QLearningReport(
    IReadOnlyList<double[]> Q,
    IReadOnlyList<int> GreedyPolicy,
    int Updates,
    string Reason);

/// <summary>
/// Tabular Q-learning (Watkins 1989), off-policy TD control.
/// Update on observed (s, a, r, s'):
///   Q(s,a) &lt;- Q(s,a) + alpha [ r + gamma * max_a' Q(s', a') - Q(s,a) ].
/// Pure: caller supplies the trajectory; no clock, no RNG, no I/O.
/// </summary>
public static class QLearningTabular
{
    private const string Ns = "VL.cog.qlearn";

    public sealed record Transition(int State, int Action, double Reward, int NextState, bool Terminal);

    public static QLearningReport Run(
        int states,
        int actions,
        IReadOnlyList<Transition> trajectory,
        double alpha,
        double gamma)
    {
        if (states <= 0) throw new ArgumentOutOfRangeException(nameof(states));
        if (actions <= 0) throw new ArgumentOutOfRangeException(nameof(actions));
        if (trajectory is null) throw new ArgumentNullException(nameof(trajectory));
        if (alpha <= 0 || alpha > 1) throw new ArgumentOutOfRangeException(nameof(alpha));
        if (gamma < 0 || gamma >= 1) throw new ArgumentOutOfRangeException(nameof(gamma));

        var Q = new double[states][];
        for (int s = 0; s < states; s++) Q[s] = new double[actions];

        for (int t = 0; t < trajectory.Count; t++)
        {
            var tr = trajectory[t];
            if (tr is null) throw new ArgumentException($"trajectory[{t}] is null", nameof(trajectory));
            if (tr.State < 0 || tr.State >= states) throw new ArgumentOutOfRangeException(nameof(trajectory), $"State[{t}]");
            if (tr.Action < 0 || tr.Action >= actions) throw new ArgumentOutOfRangeException(nameof(trajectory), $"Action[{t}]");
            if (tr.NextState < 0 || tr.NextState >= states) throw new ArgumentOutOfRangeException(nameof(trajectory), $"NextState[{t}]");

            double bootstrap = 0;
            if (!tr.Terminal)
            {
                double best = double.NegativeInfinity;
                for (int a = 0; a < actions; a++) if (Q[tr.NextState][a] > best) best = Q[tr.NextState][a];
                bootstrap = best;
            }
            double target = tr.Reward + gamma * bootstrap;
            Q[tr.State][tr.Action] += alpha * (target - Q[tr.State][tr.Action]);
        }

        var pi = new int[states];
        for (int s = 0; s < states; s++)
        {
            int bestA = 0;
            double bestQ = Q[s][0];
            for (int a = 1; a < actions; a++) if (Q[s][a] > bestQ) { bestQ = Q[s][a]; bestA = a; }
            pi[s] = bestA;
        }

        return new QLearningReport(Q, pi, trajectory.Count,
            $"{Ns}: S={states}, A={actions}, alpha={alpha}, gamma={gamma}, T={trajectory.Count}; off-policy TD.");
    }
}
