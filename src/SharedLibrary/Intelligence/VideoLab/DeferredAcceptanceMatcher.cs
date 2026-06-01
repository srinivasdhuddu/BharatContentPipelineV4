using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>
/// Gale-Shapley deferred-acceptance algorithm (proposer-optimal stable matching).
/// Each proposer holds a strict preference list over reviewers and vice versa.
/// In each round every unmatched proposer proposes to its most-preferred
/// reviewer that has not yet rejected it; reviewers tentatively hold their
/// best current proposal and reject the rest. Output is a stable matching
/// (no blocking pair). Pure projection.
/// </summary>
public static class DeferredAcceptanceMatcher
{
    private const string Ns = "VL.cog.galeshapley";

    public static MatchingReport Match(
        IReadOnlyDictionary<string, IReadOnlyList<string>> proposerPrefs,
        IReadOnlyDictionary<string, IReadOnlyList<string>> reviewerPrefs)
    {
        ArgumentNullException.ThrowIfNull(proposerPrefs);
        ArgumentNullException.ThrowIfNull(reviewerPrefs);
        if (proposerPrefs.Count == 0)
            throw new ArgumentException("proposerPrefs must be non-empty.", nameof(proposerPrefs));
        if (reviewerPrefs.Count == 0)
            throw new ArgumentException("reviewerPrefs must be non-empty.", nameof(reviewerPrefs));

        // Reviewer preference -> rank lookup for O(1) comparisons.
        var reviewerRank = new Dictionary<string, Dictionary<string, int>>();
        foreach (var (r, list) in reviewerPrefs)
        {
            if (string.IsNullOrWhiteSpace(r))
                throw new ArgumentException("Reviewer id must be non-blank.", nameof(reviewerPrefs));
            if (list is null)
                throw new ArgumentException($"Reviewer {r} has null preference list.", nameof(reviewerPrefs));
            var rank = new Dictionary<string, int>();
            for (var i = 0; i < list.Count; i++) rank[list[i]] = i;
            reviewerRank[r] = rank;
        }

        // Proposer state: index into preference list of next reviewer to ask.
        var nextChoice = new Dictionary<string, int>();
        foreach (var p in proposerPrefs.Keys) nextChoice[p] = 0;

        // Reviewer -> currently held proposer.
        var heldBy = new Dictionary<string, string>();
        var freeProposers = new Queue<string>(proposerPrefs.Keys);
        var rounds = 0;

        while (freeProposers.Count > 0)
        {
            rounds++;
            var p = freeProposers.Dequeue();
            if (!proposerPrefs.TryGetValue(p, out var prefs) || prefs is null)
                throw new ArgumentException($"Proposer {p} missing preference list.", nameof(proposerPrefs));

            if (nextChoice[p] >= prefs.Count) continue; // exhausted

            var r = prefs[nextChoice[p]];
            nextChoice[p]++;

            if (!reviewerRank.TryGetValue(r, out var rank) || !rank.ContainsKey(p))
            {
                // Reviewer unknown or doesn't accept p -> proposer continues with next choice.
                if (nextChoice[p] < prefs.Count) freeProposers.Enqueue(p);
                continue;
            }

            if (!heldBy.TryGetValue(r, out var current))
            {
                heldBy[r] = p;
            }
            else
            {
                if (rank[p] < rank[current])
                {
                    heldBy[r] = p;
                    if (nextChoice[current] < proposerPrefs[current].Count)
                        freeProposers.Enqueue(current);
                }
                else if (nextChoice[p] < prefs.Count)
                {
                    freeProposers.Enqueue(p);
                }
            }
        }

        var pairs = new List<MatchedPair>();
        foreach (var (r, p) in heldBy) pairs.Add(new MatchedPair(p, r));

        var unmatchedProposers = new List<string>();
        var matchedProposers = new HashSet<string>();
        foreach (var (_, p) in heldBy) matchedProposers.Add(p);
        foreach (var p in proposerPrefs.Keys)
            if (!matchedProposers.Contains(p)) unmatchedProposers.Add(p);

        var reason = $"{Ns}: proposers={proposerPrefs.Count} reviewers={reviewerPrefs.Count} " +
                     $"matched={pairs.Count} rounds={rounds}";
        return new MatchingReport(pairs, unmatchedProposers, rounds, reason);
    }
}

public sealed record MatchedPair(string ProposerId, string ReviewerId);

public sealed record MatchingReport(
    IReadOnlyList<MatchedPair> Pairs,
    IReadOnlyList<string> UnmatchedProposers,
    int Rounds,
    string Reason);
