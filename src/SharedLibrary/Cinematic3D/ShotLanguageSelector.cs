using System;
using System.Collections.Generic;
using SharedLibrary.Intelligence.VideoLab;
using static SharedLibrary.Intelligence.VideoLab.QLearningTabular;

namespace SharedLibrary.Cinematic3D;

/// <summary>
/// INNOVATION-LOCK Phase 5.2 — Shot-language rules engine.
///
/// 4 actions: medium / close / wide / OTS. The selector trains a tabular
/// Q-policy on a deterministic synthetic trajectory derived from the
/// shot-narrative role (intro/conflict/reveal/resolution) so the same
/// recipe always picks the same shot at the same beat. Caller can
/// override the role-state mapping but the underlying QLearningTabular
/// run is pure + reproducible.
///
/// State enum (4):
///   0 = intro       (prefer wide/medium)
///   1 = conflict    (prefer close/OTS)
///   2 = reveal      (prefer close)
///   3 = resolution  (prefer medium/wide)
/// Action enum (4):
///   0 = medium  · 1 = close  · 2 = wide  · 3 = ots
/// </summary>
public static class ShotLanguageSelector
{
    private const string Ns = "VL.cog.cine.shotlang";
    public static readonly string[] Actions = { "medium", "close", "wide", "ots" };
    public static readonly string[] States = { "intro", "conflict", "reveal", "resolution" };

    /// <summary>Reward table reflecting cinematic conventions.</summary>
    private static readonly double[,] Reward =
    {
        // medium  close  wide   ots
        {  0.6,    0.2,   1.0,   0.2 }, // intro
        {  0.3,    0.9,   0.1,   0.8 }, // conflict
        {  0.4,    1.0,   0.2,   0.5 }, // reveal
        {  0.8,    0.2,   0.9,   0.1 }, // resolution
    };

    public static ShotLanguagePolicy Train(double alpha = 0.2, double gamma = 0.85, int repeats = 6)
    {
        if (repeats <= 0) throw new ArgumentOutOfRangeException(nameof(repeats));
        // Build a deterministic trajectory: round-robin through (state,action)
        // pairs `repeats` times. Each transition jumps to (state+1)%4 with
        // the corresponding reward.
        var trajectory = new List<Transition>(States.Length * Actions.Length * repeats);
        for (int r = 0; r < repeats; r++)
        {
            for (int s = 0; s < States.Length; s++)
            {
                for (int a = 0; a < Actions.Length; a++)
                {
                    int next = (s + 1) % States.Length;
                    bool terminal = (r == repeats - 1) && (s == States.Length - 1) && (a == Actions.Length - 1);
                    trajectory.Add(new Transition(s, a, Reward[s, a], next, terminal));
                }
            }
        }

        var report = QLearningTabular.Run(States.Length, Actions.Length, trajectory, alpha, gamma);
        var picks = new string[States.Length];
        for (int s = 0; s < States.Length; s++) picks[s] = Actions[report.GreedyPolicy[s]];
        return new ShotLanguagePolicy(report.GreedyPolicy, picks, report.Reason);
    }

    /// <summary>
    /// Map a shot index in [0, totalShots) to a narrative state via a
    /// deterministic 4-bucket split.
    /// </summary>
    public static int RoleForShot(int index, int totalShots)
    {
        if (totalShots <= 0) throw new ArgumentOutOfRangeException(nameof(totalShots));
        if (index < 0 || index >= totalShots) throw new ArgumentOutOfRangeException(nameof(index));
        double t = (double)index / Math.Max(1, totalShots - 1);
        if (t < 0.25) return 0;       // intro
        if (t < 0.55) return 1;       // conflict
        if (t < 0.80) return 2;       // reveal
        return 3;                     // resolution
    }
}

public sealed record ShotLanguagePolicy(
    IReadOnlyList<int> GreedyAction,
    IReadOnlyList<string> StateToShot,
    string Reason);
