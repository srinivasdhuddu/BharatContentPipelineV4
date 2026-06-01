// Bharat Cinema OS · Tier 6.22 — ReleaseOrderPlanner.
//
// BEYOND-AIM novelty (the AIM has no concept of multi-film
// release scheduling): given a verified FilmDefinitionRegistry
// and its CrossFilmResonanceGraph, plan a deterministic release
// order that minimises audience fatigue by maximising the minimum
// composite-resonance distance between adjacent releases.
//
// Algorithm — closed-form anti-resonance ordering:
//   1.  Verify both registry + graph and confirm registry-binding.
//   2.  Seed: pick the unordered film-pair with the LOWEST
//       CompositeScore (most-different two films) as the first two
//       slots; assign them as (slot0, slot1) by ordinal of FilmIdA
//       so the seed is stable.
//   3.  Greedy farthest-insertion: while unscheduled films remain,
//       pick the film whose minimum-resonance to ANY already-
//       scheduled film is the HIGHEST possible (i.e. the
//       least-similar-to-its-future-neighbours candidate). Tie-
//       break by FilmId ordinal-asc.
//   4.  Append. Record per-slot the resonance to the immediately
//       previous slot as AdjacencyResonance (this is the "fatigue
//       cost" of that adjacency).
//   5.  Whole-plan fatigue metric = max adjacent resonance over the
//       schedule (lower is better). Pinned in the receipt.
//
// Pure-static, deterministic, Law-15 additive — does NOT touch
// CrossFilmResonanceGraphSigner / FilmDefinitionRegistrySigner.
//
// Reason-trace Ns "cinema.film.release.planner".

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.Film.V1.Definition;
using SharedLibrary.Intelligence.Film.V1.Resonance;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Film.V1.Release;

public sealed record ReleaseSlot(
    int    SlotIndex,             // 0-based
    string FilmId,
    double AdjacencyResonance,    // [0,1]; slot0 = 0.0 (no predecessor)
    string SlotHashBlake2b)
{
    public const string SchemaTag = "cinema.film.release.slot.v1";
}

public sealed record ReleaseOrderPlan(
    string                      Schema,
    int                         FilmCount,
    string                      RegistryHashBoundBlake2b,
    string                      GraphHashBoundBlake2b,
    ImmutableArray<ReleaseSlot> Slots,
    double                      MaxAdjacencyResonance,   // worst-case fatigue
    double                      MeanAdjacencyResonance,  // average fatigue
    string                      SlotsMerkleBlake2b,
    string                      PlanHashBlake2b,
    string                      SignatureHex)
{
    public const string SchemaTag = "cinema.film.release.order.plan.v1";
    public const int    MinFilms  = 2;
}

public static class ReleaseOrderPlanner
{
    public const string Ns = "cinema.film.release.planner";

    public static ReleaseOrderPlan Plan(
        FilmDefinitionRegistry registry,
        FilmResonanceGraph     graph,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(graph);
        if (!FilmDefinitionRegistrySigner.Verify(registry, eExp, n))
            throw new InvalidOperationException(Reason("registry-unverified"));
        if (!CrossFilmResonanceGraphSigner.Verify(graph, registry, eExp, n))
            throw new InvalidOperationException(Reason("graph-unverified"));
        if (registry.Entries.Length < ReleaseOrderPlan.MinFilms)
            throw new InvalidOperationException(Reason($"film-count-below-min|{registry.Entries.Length}|min={ReleaseOrderPlan.MinFilms}"));

        var order = ComputeOrder(registry, graph);

        var slots = new List<ReleaseSlot>(order.Count);
        double maxAdj = 0.0, sumAdj = 0.0;
        for (int i = 0; i < order.Count; i++)
        {
            double adj;
            if (i == 0) adj = 0.0;
            else
            {
                adj = LookupComposite(graph, order[i - 1], order[i]);
                if (adj > maxAdj) maxAdj = adj;
                sumAdj += adj;
            }
            var draft = new ReleaseSlot(
                SlotIndex:          i,
                FilmId:             order[i],
                AdjacencyResonance: adj,
                SlotHashBlake2b:    "");
            slots.Add(draft with { SlotHashBlake2b = ComputeSlotHash(draft) });
        }

        double meanAdj = order.Count <= 1 ? 0.0 : sumAdj / (order.Count - 1);
        var merkle = ComputeMerkle(slots);
        var draft2 = new ReleaseOrderPlan(
            Schema:                   ReleaseOrderPlan.SchemaTag,
            FilmCount:                order.Count,
            RegistryHashBoundBlake2b: registry.RegistryHashBlake2b,
            GraphHashBoundBlake2b:    graph.GraphHashBlake2b,
            Slots:                    slots.ToImmutableArray(),
            MaxAdjacencyResonance:    maxAdj,
            MeanAdjacencyResonance:   meanAdj,
            SlotsMerkleBlake2b:       merkle,
            PlanHashBlake2b:          "",
            SignatureHex:             "");

        var bytes = CanonicalJson(draft2);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft2 with
        {
            PlanHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex    = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(
        ReleaseOrderPlan       plan,
        FilmDefinitionRegistry registry,
        FilmResonanceGraph     graph,
        BigInteger eExp, BigInteger n)
    {
        if (plan is null || registry is null || graph is null) return false;
        if (plan.Schema != ReleaseOrderPlan.SchemaTag) return false;
        if (string.IsNullOrEmpty(plan.PlanHashBlake2b) || string.IsNullOrEmpty(plan.SignatureHex)) return false;
        if (plan.Slots.IsDefault || plan.Slots.Length != plan.FilmCount) return false;
        if (plan.FilmCount != registry.EntryCount) return false;
        if (!string.Equals(plan.RegistryHashBoundBlake2b, registry.RegistryHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;
        if (!string.Equals(plan.GraphHashBoundBlake2b,    graph.GraphHashBlake2b,       StringComparison.OrdinalIgnoreCase)) return false;
        if (!FilmDefinitionRegistrySigner.Verify(registry, eExp, n)) return false;
        if (!CrossFilmResonanceGraphSigner.Verify(graph, registry, eExp, n)) return false;

        // Slot indices must be strictly 0..N-1 and FilmIds must be a
        // permutation of the registry's FilmIds.
        var regIds = registry.Entries.Select(e => e.FilmId).ToHashSet(StringComparer.Ordinal);
        var seen   = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < plan.Slots.Length; i++)
        {
            var s = plan.Slots[i];
            if (s.SlotIndex != i) return false;
            if (!regIds.Contains(s.FilmId)) return false;
            if (!seen.Add(s.FilmId)) return false;
            var expectedAdj = i == 0 ? 0.0 : LookupComposite(graph, plan.Slots[i - 1].FilmId, s.FilmId);
            if (s.AdjacencyResonance != expectedAdj) return false;
            var fresh = s with { SlotHashBlake2b = "" };
            if (!string.Equals(ComputeSlotHash(fresh), s.SlotHashBlake2b, StringComparison.OrdinalIgnoreCase))
                return false;
        }

        // Recompute the order via the deterministic planner and confirm
        // exact match — this proves the plan is the canonical anti-
        // resonance ordering (not a forged shuffle).
        var expectedOrder = ComputeOrder(registry, graph);
        for (int i = 0; i < expectedOrder.Count; i++)
            if (expectedOrder[i] != plan.Slots[i].FilmId) return false;

        // Recompute summary stats.
        double maxAdj = 0.0, sumAdj = 0.0;
        for (int i = 1; i < plan.Slots.Length; i++)
        {
            var a = plan.Slots[i].AdjacencyResonance;
            if (a > maxAdj) maxAdj = a;
            sumAdj += a;
        }
        double meanAdj = plan.Slots.Length <= 1 ? 0.0 : sumAdj / (plan.Slots.Length - 1);
        if (plan.MaxAdjacencyResonance  != maxAdj)  return false;
        if (plan.MeanAdjacencyResonance != meanAdj) return false;

        var expectedMerkle = ComputeMerkle(plan.Slots);
        if (!string.Equals(expectedMerkle, plan.SlotsMerkleBlake2b, StringComparison.OrdinalIgnoreCase)) return false;

        var draft = plan with { PlanHashBlake2b = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), plan.PlanHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + plan.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == msg;
    }

    // ── deterministic anti-resonance order ─────────────────────────
    private static List<string> ComputeOrder(
        FilmDefinitionRegistry registry, FilmResonanceGraph graph)
    {
        var all = registry.Entries
            .Select(f => f.FilmId)
            .OrderBy(s => s, StringComparer.Ordinal)
            .ToList();

        // Seed = unordered pair with LOWEST composite (most-different).
        // Tie-break: smaller FilmIdA ordinal, then smaller FilmIdB.
        var seed = graph.Edges
            .OrderBy(e => e.CompositeScore)
            .ThenBy(e => e.FilmIdA, StringComparer.Ordinal)
            .ThenBy(e => e.FilmIdB, StringComparer.Ordinal)
            .First();
        var order = new List<string> { seed.FilmIdA, seed.FilmIdB };
        var inOrder = new HashSet<string>(order, StringComparer.Ordinal);

        while (order.Count < all.Count)
        {
            string? bestCandidate = null;
            double  bestScore = double.NegativeInfinity;
            // For each unscheduled film, score = min composite to any
            // already-scheduled film. Pick the HIGHEST such score (the
            // candidate whose nearest neighbour in the catalogue is
            // furthest away).
            foreach (var candidate in all)
            {
                if (inOrder.Contains(candidate)) continue;
                double minToScheduled = double.PositiveInfinity;
                foreach (var scheduled in order)
                {
                    var r = LookupComposite(graph, candidate, scheduled);
                    if (r < minToScheduled) minToScheduled = r;
                }
                if (minToScheduled > bestScore
                    || (minToScheduled == bestScore
                        && (bestCandidate is null
                            || string.CompareOrdinal(candidate, bestCandidate) < 0)))
                {
                    bestScore     = minToScheduled;
                    bestCandidate = candidate;
                }
            }
            order.Add(bestCandidate!);
            inOrder.Add(bestCandidate!);
        }
        return order;
    }

    private static double LookupComposite(FilmResonanceGraph g, string idA, string idB)
    {
        var (lo, hi) = string.CompareOrdinal(idA, idB) <= 0 ? (idA, idB) : (idB, idA);
        foreach (var e in g.Edges)
            if (e.FilmIdA == lo && e.FilmIdB == hi)
                return e.CompositeScore;
        throw new InvalidOperationException(Reason($"edge-missing|{lo}|{hi}"));
    }

    private static string ComputeSlotHash(ReleaseSlot s)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema",              ReleaseSlot.SchemaTag);
            w.WriteNumber("slot_index",          s.SlotIndex);
            w.WriteString("film_id",             s.FilmId);
            w.WriteString("adjacency_resonance", s.AdjacencyResonance.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteEndObject();
        }
        return Convert.ToHexString(Blake2bHash.Hash(ms.ToArray(), 32).Digest);
    }

    private static byte[] CanonicalJson(ReleaseOrderPlan p)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema",              p.Schema);
            w.WriteNumber("film_count",          p.FilmCount);
            w.WriteString("registry_hash_bound", p.RegistryHashBoundBlake2b);
            w.WriteString("graph_hash_bound",    p.GraphHashBoundBlake2b);
            w.WriteString("max_adj",             p.MaxAdjacencyResonance .ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("mean_adj",            p.MeanAdjacencyResonance.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("slots_merkle",        p.SlotsMerkleBlake2b);
            w.WriteStartArray("slots");
            foreach (var s in p.Slots)
            {
                w.WriteStartObject();
                w.WriteNumber("slot_index", s.SlotIndex);
                w.WriteString("slot_hash",  s.SlotHashBlake2b);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    private static string ComputeMerkle(IReadOnlyList<ReleaseSlot> slots)
    {
        if (slots.Count == 0)
            return Convert.ToHexString(Blake2bHash.Hash(Array.Empty<byte>(), 32).Digest);
        var level = slots.Select(s => HexToBytes(s.SlotHashBlake2b)).ToList();
        while (level.Count > 1)
        {
            var next = new List<byte[]>((level.Count + 1) / 2);
            for (int i = 0; i < level.Count; i += 2)
            {
                var left  = level[i];
                var right = (i + 1 < level.Count) ? level[i + 1] : level[i];
                var buf = new byte[left.Length + right.Length];
                Buffer.BlockCopy(left,  0, buf, 0,           left.Length);
                Buffer.BlockCopy(right, 0, buf, left.Length, right.Length);
                next.Add(Blake2bHash.Hash(buf, 32).Digest);
            }
            level = next;
        }
        return Convert.ToHexString(level[0]);
    }

    private static byte[] HexToBytes(string hex)
    {
        var b = new byte[hex.Length / 2];
        for (int i = 0; i < b.Length; i++)
            b[i] = byte.Parse(hex.AsSpan(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return b;
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
