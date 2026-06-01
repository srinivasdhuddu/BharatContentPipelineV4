// VL.cog.affinity.cluster — Innovation 5.5: job affinity clusterer.
//
// The rendering tier processes the queue in PRIORITY ORDER, but
// priority order doesn't respect cache locality. Job 1 needs
// (vishnu, lakshmi, garuda); Job 2 needs (news_intro, news_outro);
// Job 3 needs (vishnu, lakshmi). Running 1→2→3 cold-loads the
// mythological bundle TWICE (once for Job 1, once for Job 3,
// with a full eviction in between for Job 2). Running 1→3→2 only
// loads it once.
//
// 5.5 mines the pending queue and groups jobs by INGREDIENT-SET
// SIMILARITY (Jaccard ≥ threshold) AND identical (Intent, Mode)
// so the rendering tier can schedule clusters back-to-back. Each
// cluster's `SharedIngredients` is the intersection of all member
// sets — the truly shared subset that needs to be cache-warm for
// the entire cluster duration.
//
// ALGORITHM: union-find connected-components under pairwise Jaccard
// threshold. Within a single (Intent, Mode) bucket, every pair (i, j)
// whose Jaccard(ingredientsI, ingredientsJ) ≥ τ gets merged. This
// is "single-link" clustering — transitive: if A~B and B~C, then
// A, B, C all end up in the same cluster even when Jaccard(A, C) < τ.
//
// Locked properties:
//
//   1. PURE — same candidates + policy → same report.
//   2. NO I/O, NO DI, NO DB.
//   3. INTENT × MODE IS A HARD PARTITION — jobs with different
//      (Intent, Mode) NEVER cluster together regardless of
//      ingredient overlap.
//   4. JACCARD = |A ∩ B| / |A ∪ B| (standard).
//   5. THRESHOLD=0 → every same-shape job-pair links → one giant
//      cluster per (Intent, Mode) bucket.
//   6. THRESHOLD=1 → only IDENTICAL ingredient sets link.
//   7. SharedIngredients = intersection across ALL cluster members.
//   8. AverageJaccard = mean pairwise Jaccard within the cluster.
//   9. Clusters below MinClusterSize are dropped (singletons are
//      not "clusters" in any useful sense).
//  10. Clusters above MaxClusterSize are truncated to top-N by
//      JobId ordinal (deterministic).
//  11. Empty IngredientIds candidates dropped (can't cluster on
//      nothing).
//  12. DETERMINISTIC ranking — clusters by member count desc,
//      ties → ClusterId asc; member JobIds within a cluster
//      ordered ordinal asc.

using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Enums;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>One pending job's clustering shape.</summary>
public sealed record JobAffinityCandidate(
    Guid JobId,
    IReadOnlySet<string> IngredientIds,
    UserRenderIntent Intent,
    RenderMode Mode);

/// <summary>One discovered cluster.</summary>
public sealed record JobAffinityCluster(
    int ClusterId,
    int MemberCount,
    IReadOnlyList<Guid> JobIds,
    IReadOnlySet<string> SharedIngredients,
    UserRenderIntent Intent,
    RenderMode Mode,
    double AverageJaccard);

/// <summary>Tunable policy.</summary>
public sealed record JobAffinityPolicy(
    /// <summary>Minimum jobs per cluster. Default 2 (singletons aren't clusters).</summary>
    int MinClusterSize = 2,
    /// <summary>Maximum jobs per cluster — truncates oversized components. Default 20.</summary>
    int MaxClusterSize = 20,
    /// <summary>Jaccard similarity threshold for pair-linking. Default 0.5.</summary>
    double JaccardThreshold = 0.5);

/// <summary>Final report.</summary>
public sealed record JobAffinityReport(
    int CandidatesConsidered,
    int ClusterCount,
    int ClusteredJobCount,
    int UnclusteredJobCount,
    IReadOnlyList<JobAffinityCluster> Clusters,
    string Reason)
{
    public static JobAffinityReport Empty(string reason) => new(
        CandidatesConsidered: 0,
        ClusterCount:         0,
        ClusteredJobCount:    0,
        UnclusteredJobCount:  0,
        Clusters:             Array.Empty<JobAffinityCluster>(),
        Reason:               reason);
}

/// <summary>Pure single-link Jaccard clusterer over (Intent × Mode) partitioned candidates.</summary>
public static class JobAffinityClusterer
{
    public static JobAffinityReport Cluster(
        IEnumerable<JobAffinityCandidate> candidates,
        JobAffinityPolicy? policy = null)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        var p = policy ?? new JobAffinityPolicy();
        if (p.MinClusterSize < 2)
            throw new ArgumentOutOfRangeException(nameof(policy), "MinClusterSize must be ≥ 2.");
        if (p.MaxClusterSize < p.MinClusterSize)
            throw new ArgumentOutOfRangeException(nameof(policy), "MaxClusterSize must be ≥ MinClusterSize.");
        if (p.JaccardThreshold < 0 || p.JaccardThreshold > 1)
            throw new ArgumentOutOfRangeException(nameof(policy), "JaccardThreshold must be in [0, 1].");

        // Normalise: drop nulls, empty ingredient sets, missing JobId
        var list = candidates
            .Where(c => c is not null
                        && c.IngredientIds is not null
                        && c.IngredientIds.Count > 0)
            .ToList();

        var totalIn = list.Count;
        if (totalIn == 0)
            return JobAffinityReport.Empty("No candidates with non-empty ingredient sets.");

        // Partition by (Intent, Mode) — hard boundary
        var partitions = list
            .GroupBy(c => (c.Intent, c.Mode))
            .ToList();

        var allClusters = new List<JobAffinityCluster>();
        var clusterIdCounter = 0;

        foreach (var part in partitions)
        {
            var members = part.OrderBy(c => c.JobId).ToList();
            var n = members.Count;

            // Union-find with path compression
            var parent = Enumerable.Range(0, n).ToArray();
            int Find(int x)
            {
                while (parent[x] != x)
                {
                    parent[x] = parent[parent[x]];
                    x = parent[x];
                }
                return x;
            }
            void Union(int a, int b)
            {
                var ra = Find(a);
                var rb = Find(b);
                if (ra != rb) parent[ra] = rb;
            }

            // Pairwise Jaccard threshold linking
            for (var i = 0; i < n; i++)
            {
                for (var j = i + 1; j < n; j++)
                {
                    var sim = Jaccard(members[i].IngredientIds, members[j].IngredientIds);
                    if (sim >= p.JaccardThreshold) Union(i, j);
                }
            }

            // Group by component root
            var components = new Dictionary<int, List<int>>();
            for (var i = 0; i < n; i++)
            {
                var root = Find(i);
                if (!components.TryGetValue(root, out var bucket))
                    components[root] = bucket = new List<int>();
                bucket.Add(i);
            }

            foreach (var bucket in components.Values)
            {
                if (bucket.Count < p.MinClusterSize) continue;

                // Truncate to MaxClusterSize by JobId ordinal asc (members already JobId-ordered)
                var ordered = bucket.OrderBy(idx => members[idx].JobId).ToList();
                if (ordered.Count > p.MaxClusterSize)
                    ordered = ordered.Take(p.MaxClusterSize).ToList();

                var jobIds = ordered.Select(idx => members[idx].JobId).ToList();
                var ingredientSets = ordered.Select(idx => members[idx].IngredientIds).ToList();

                // Shared = intersection across ALL members of the (truncated) cluster
                var shared = new HashSet<string>(ingredientSets[0], StringComparer.Ordinal);
                for (var k = 1; k < ingredientSets.Count; k++)
                    shared.IntersectWith(ingredientSets[k]);

                // Average pairwise Jaccard
                double avgJ;
                if (ordered.Count < 2)
                {
                    avgJ = 0.0;
                }
                else
                {
                    double sum = 0;
                    int pairs = 0;
                    for (var i = 0; i < ordered.Count; i++)
                    {
                        for (var j = i + 1; j < ordered.Count; j++)
                        {
                            sum += Jaccard(ingredientSets[i], ingredientSets[j]);
                            pairs++;
                        }
                    }
                    avgJ = pairs > 0 ? sum / pairs : 0.0;
                }

                allClusters.Add(new JobAffinityCluster(
                    ClusterId:         clusterIdCounter++,
                    MemberCount:       ordered.Count,
                    JobIds:            jobIds,
                    SharedIngredients: shared,
                    Intent:            part.Key.Intent,
                    Mode:              part.Key.Mode,
                    AverageJaccard:    avgJ));
            }
        }

        // Final ordering: member count desc, ties → ClusterId asc
        var ordered2 = allClusters
            .OrderByDescending(c => c.MemberCount)
            .ThenBy(c => c.ClusterId)
            .ToList();

        var clusteredJobs = ordered2.Sum(c => c.MemberCount);

        return new JobAffinityReport(
            CandidatesConsidered: totalIn,
            ClusterCount:         ordered2.Count,
            ClusteredJobCount:    clusteredJobs,
            UnclusteredJobCount:  totalIn - clusteredJobs,
            Clusters:             ordered2,
            Reason:               $"Clustered {clusteredJobs}/{totalIn} job(s) into {ordered2.Count} cluster(s).");
    }

    private static double Jaccard(IReadOnlySet<string> a, IReadOnlySet<string> b)
    {
        if (a.Count == 0 && b.Count == 0) return 0.0;
        var smaller = a.Count <= b.Count ? a : b;
        var larger  = a.Count <= b.Count ? b : a;
        var inter = 0;
        foreach (var x in smaller)
            if (larger.Contains(x)) inter++;
        var union = a.Count + b.Count - inter;
        return union == 0 ? 0.0 : (double)inter / union;
    }
}
