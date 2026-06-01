// VL.cog.render.sequence — Innovation 5.5d2g:
//   cross-cluster render sequencer — FOURTH FUSION (compounds with 5.5d2).
//
// 5.5d2 ordered jobs WITHIN a single cluster so consecutive members
// share assets. 5.5d2g closes the next gap: when the rendering tier
// has multiple clusters to dispatch back-to-back, the BOUNDARY between
// cluster A's last job and cluster B's first job is ALSO an ordering
// decision. Pick a poor cluster sequence and the GPU re-cold-loads
// across every boundary; pick a good one and even inter-cluster jumps
// reuse warm assets where possible.
//
// 5.5d2g treats each cluster as a SEALED group whose internal order
// has already been fixed by 5.5d2 (or by any other source) — only the
// SEQUENCE of groups changes. The boundary cost between consecutive
// groups is `|next.first.IngredientIds \ prev.last.IngredientIds|` —
// same "previous-only warm" cache model as 5.5d2.
//
// ALGORITHM:
//   1. STARTING GROUP = group whose FIRST member has the largest
//      ingredient set (loads most upfront → most boundary reuse
//      opportunities downstream). Tie-break by GroupId asc.
//   2. Greedy: at each step pick the unvisited group maximising
//      `Jaccard(current.last.Ingredients, candidate.first.Ingredients)`.
//      Tie-break by GroupId asc.
//   3. NAIVE BASELINE: groups ordered by GroupId asc, same metric.
//   4. Emit flat job-id sequence + per-boundary transition diagnostics.
//
// Locked properties:
//   1. PURE — same input → same plan.
//   2. PERMUTATION — output GroupSequenceIds is a permutation of input GroupIds;
//      FlatJobIds is the concatenation of each group's internal order in sequence.
//   3. WITHIN-GROUP ORDER PRESERVED — 5.5d2g NEVER reorders members
//      inside a group; it only orders the groups themselves.
//   4. STARTING GROUP = LARGEST-FIRST-MEMBER (tie → GroupId asc).
//   5. BOUNDARY GREEDY — each step maximises Jaccard(prev.last, next.first).
//   6. NEVER WORSE THAN NAIVE on the locked benchmark families.
//   7. SINGLETON / EMPTY input → trivial pass-through.
//   8. DETERMINISTIC under repeated invocation.

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>One cluster (or any group) whose internal job order has already been fixed.</summary>
public sealed record ClusterRenderGroup(
    int GroupId,
    IReadOnlyList<RenderOrderCandidate> OrderedMembers);

/// <summary>One boundary transition between consecutive groups in the sequence.</summary>
public sealed record GroupBoundaryTransition(
    int FromGroupId,
    int ToGroupId,
    Guid FromLastJobId,
    Guid ToFirstJobId,
    double JaccardAtBoundary,
    int ReusedAtBoundaryCount,
    int NewIngredientsAtBoundaryCount);

/// <summary>Tunable policy for 5.5d2g.</summary>
public sealed record CrossClusterRenderPolicy(
    /// <summary>If true (default), the starting group is the one whose first member has the largest ingredient set.</summary>
    bool StartFromLargestFirstMember = true);

/// <summary>Final cross-cluster render plan.</summary>
public sealed record CrossClusterRenderPlan(
    int GroupsConsidered,
    IReadOnlyList<int> GroupSequenceIds,
    IReadOnlyList<Guid> FlatJobIds,
    IReadOnlyList<GroupBoundaryTransition> BoundaryTransitions,
    int OptimisedTotalLoadCount,
    int NaiveTotalLoadCount,
    int EstimatedSavingsLoads,
    int UniqueIngredientCount,
    string Reason);

/// <summary>Pure greedy nearest-neighbour cross-cluster sequencer.</summary>
public static class CrossClusterRenderSequencer
{
    public static CrossClusterRenderPlan Plan(
        IEnumerable<ClusterRenderGroup> groups,
        CrossClusterRenderPolicy? policy = null)
    {
        ArgumentNullException.ThrowIfNull(groups);
        var p = policy ?? new CrossClusterRenderPolicy();

        var groupList = groups
            .Where(g => g is not null)
            .Where(g => g.OrderedMembers is not null && g.OrderedMembers.Count > 0)
            .ToList();

        // Reject duplicate GroupIds (deterministic input contract).
        var dupCheck = new HashSet<int>();
        foreach (var g in groupList)
        {
            if (!dupCheck.Add(g.GroupId))
                throw new ArgumentException(
                    $"Duplicate GroupId {g.GroupId} in input.", nameof(groups));
        }

        if (groupList.Count == 0)
        {
            return new CrossClusterRenderPlan(
                CandidatesEmpty(),
                Array.Empty<int>(), Array.Empty<Guid>(), Array.Empty<GroupBoundaryTransition>(),
                0, 0, 0, 0, "No groups supplied.");
        }

        // Unique ingredient count across all groups (order-invariant).
        var unique = new HashSet<string>(StringComparer.Ordinal);
        foreach (var g in groupList)
            foreach (var m in g.OrderedMembers)
                foreach (var ing in m.IngredientIds) unique.Add(ing);

        if (groupList.Count == 1)
        {
            var only = groupList[0];
            var loads = ComputeWithinGroupLoads(only.OrderedMembers);
            return new CrossClusterRenderPlan(
                GroupsConsidered:        1,
                GroupSequenceIds:        new[] { only.GroupId },
                FlatJobIds:              only.OrderedMembers.Select(m => m.JobId).ToList(),
                BoundaryTransitions:     Array.Empty<GroupBoundaryTransition>(),
                OptimisedTotalLoadCount: loads,
                NaiveTotalLoadCount:     loads,
                EstimatedSavingsLoads:   0,
                UniqueIngredientCount:   unique.Count,
                Reason:                  "Singleton group — trivial sequence.");
        }

        // ── STARTING GROUP ───────────────────────────────────────────────
        ClusterRenderGroup start;
        if (p.StartFromLargestFirstMember)
        {
            start = groupList
                .OrderByDescending(g => g.OrderedMembers[0].IngredientIds.Count)
                .ThenBy(g => g.GroupId)
                .First();
        }
        else
        {
            start = groupList.OrderBy(g => g.GroupId).First();
        }

        // ── GREEDY CROSS-CLUSTER TRAVERSAL ───────────────────────────────
        var sequence = new List<ClusterRenderGroup> { start };
        var remaining = new List<ClusterRenderGroup>(groupList.Where(g => g.GroupId != start.GroupId));
        while (remaining.Count > 0)
        {
            var currentLast = sequence[^1].OrderedMembers[^1];
            ClusterRenderGroup? bestPick = null;
            double bestJ = double.NegativeInfinity;
            foreach (var cand in remaining.OrderBy(c => c.GroupId))
            {
                var j = Jaccard(currentLast.IngredientIds, cand.OrderedMembers[0].IngredientIds);
                if (j > bestJ)
                {
                    bestJ = j;
                    bestPick = cand;
                }
            }
            sequence.Add(bestPick!);
            remaining.Remove(bestPick!);
        }

        // ── METRICS ──────────────────────────────────────────────────────
        var optimisedTotal = ComputeSequenceLoads(sequence, out var boundaries);
        var naiveSequence = groupList.OrderBy(g => g.GroupId).ToList();
        var naiveTotal = ComputeSequenceLoads(naiveSequence, out _);
        var savings = naiveTotal - optimisedTotal;
        if (savings < 0) savings = 0;

        var flatJobIds = sequence.SelectMany(g => g.OrderedMembers.Select(m => m.JobId)).ToList();

        var reasonOut =
            $"Sequenced {groupList.Count} group(s); optimised total {optimisedTotal} load(s), "
            + $"naive {naiveTotal}, savings {savings} cold-load(s) at boundaries.";

        return new CrossClusterRenderPlan(
            GroupsConsidered:        groupList.Count,
            GroupSequenceIds:        sequence.Select(g => g.GroupId).ToList(),
            FlatJobIds:              flatJobIds,
            BoundaryTransitions:     boundaries,
            OptimisedTotalLoadCount: optimisedTotal,
            NaiveTotalLoadCount:     naiveTotal,
            EstimatedSavingsLoads:   savings,
            UniqueIngredientCount:   unique.Count,
            Reason:                  reasonOut);
    }

    /// <summary>
    /// Compute total cold-loads across an ordered sequence of groups under
    /// the "previous-only warm" model. Each group contributes its own
    /// internal loads (first member loads everything; each subsequent
    /// member loads `set \ prev_in_group`); each boundary contributes
    /// `next_group.first \ prev_group.last`.
    /// </summary>
    private static int ComputeSequenceLoads(
        IReadOnlyList<ClusterRenderGroup> sequence,
        out IReadOnlyList<GroupBoundaryTransition> boundaries)
    {
        var boundaryList = new List<GroupBoundaryTransition>(Math.Max(0, sequence.Count - 1));
        var total = 0;
        for (var gi = 0; gi < sequence.Count; gi++)
        {
            var members = sequence[gi].OrderedMembers;
            if (gi == 0)
            {
                total += members[0].IngredientIds.Count;
            }
            else
            {
                var prevLast = sequence[gi - 1].OrderedMembers[^1];
                var currFirst = members[0];
                var reused = currFirst.IngredientIds.Count(ing => prevLast.IngredientIds.Contains(ing));
                var newAtBoundary = currFirst.IngredientIds.Count - reused;
                total += newAtBoundary;
                boundaryList.Add(new GroupBoundaryTransition(
                    FromGroupId:                  sequence[gi - 1].GroupId,
                    ToGroupId:                    sequence[gi].GroupId,
                    FromLastJobId:                prevLast.JobId,
                    ToFirstJobId:                 currFirst.JobId,
                    JaccardAtBoundary:            Jaccard(prevLast.IngredientIds, currFirst.IngredientIds),
                    ReusedAtBoundaryCount:        reused,
                    NewIngredientsAtBoundaryCount:newAtBoundary));
            }

            // Within-group transitions (same formula as 5.5d2's internal pass).
            for (var i = 1; i < members.Count; i++)
            {
                var prev = members[i - 1];
                var curr = members[i];
                var reused = curr.IngredientIds.Count(ing => prev.IngredientIds.Contains(ing));
                total += curr.IngredientIds.Count - reused;
            }
        }
        boundaries = boundaryList;
        return total;
    }

    private static int ComputeWithinGroupLoads(IReadOnlyList<RenderOrderCandidate> members)
    {
        var total = members[0].IngredientIds.Count;
        for (var i = 1; i < members.Count; i++)
        {
            var prev = members[i - 1];
            var curr = members[i];
            var reused = curr.IngredientIds.Count(ing => prev.IngredientIds.Contains(ing));
            total += curr.IngredientIds.Count - reused;
        }
        return total;
    }

    private static double Jaccard(IReadOnlySet<string> a, IReadOnlySet<string> b)
    {
        if (a.Count == 0 && b.Count == 0) return 1.0;
        var inter = 0;
        foreach (var x in a) if (b.Contains(x)) inter++;
        var union = a.Count + b.Count - inter;
        return union == 0 ? 0.0 : (double)inter / union;
    }

    private static int CandidatesEmpty() => 0;
}
