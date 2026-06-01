using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record SetCoverReport(
    IReadOnlyList<int> ChosenSets,
    int UniverseSize,
    int CoveredCount,
    string Reason);

/// <summary>
/// Greedy Set Cover: at each step pick the set covering the most uncovered elements.
/// Achieves the H_n = 1 + 1/2 + ... + 1/n &lt;= ln n + 1 approximation ratio (Chvatal 1979),
/// which is asymptotically optimal under P != NP (Feige 1998).
/// Deterministic tie-break on lower set index.
/// </summary>
public static class SetCoverGreedy
{
    private const string Ns = "VL.cog.setcover";

    public static SetCoverReport Cover(int universeSize, IReadOnlyList<IReadOnlyList<int>> sets)
    {
        if (universeSize <= 0) throw new ArgumentOutOfRangeException(nameof(universeSize));
        if (sets is null) throw new ArgumentNullException(nameof(sets));
        for (int i = 0; i < sets.Count; i++)
        {
            if (sets[i] is null) throw new ArgumentException("set is null", nameof(sets));
            foreach (var e in sets[i])
                if (e < 0 || e >= universeSize) throw new ArgumentOutOfRangeException(nameof(sets), "element out of universe");
        }

        var setMembers = new HashSet<int>[sets.Count];
        for (int i = 0; i < sets.Count; i++) setMembers[i] = new HashSet<int>(sets[i]);
        var covered = new bool[universeSize];
        int coveredCount = 0;
        var chosen = new List<int>();

        while (true)
        {
            int bestIdx = -1, bestGain = 0;
            for (int i = 0; i < setMembers.Length; i++)
            {
                int gain = 0;
                foreach (var e in setMembers[i]) if (!covered[e]) gain++;
                if (gain > bestGain)
                {
                    bestGain = gain;
                    bestIdx = i;
                }
            }
            if (bestIdx < 0 || bestGain == 0) break;
            chosen.Add(bestIdx);
            foreach (var e in setMembers[bestIdx])
                if (!covered[e]) { covered[e] = true; coveredCount++; }
        }

        return new SetCoverReport(
            chosen,
            universeSize,
            coveredCount,
            $"{Ns}: greedy max-gain; |chosen|={chosen.Count}, coverage={coveredCount}/{universeSize}; ratio <= H_n <= ln n + 1.");
    }
}
