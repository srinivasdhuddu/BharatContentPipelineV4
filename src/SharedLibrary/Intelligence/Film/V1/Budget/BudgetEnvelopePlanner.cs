// Bharat Cinema OS · Tier 6.24 — BudgetEnvelopePlanner.
//
// BEYOND-AIM novelty: signed multi-slot budget envelope across a
// release plan. Walks the Tier 6.22 ReleaseOrderPlan slot by slot
// and from the Tier 6.18 registry pulls each film's
// RenderCostCeilingInr. Emits per-slot SlotCost + CumulativeCost +
// signed summary (Total / Max / Mean).
//
// Pure-static, deterministic, Law-15 additive.
// Reason-trace Ns "cinema.film.budget.envelope".

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.Film.V1.Definition;
using SharedLibrary.Intelligence.Film.V1.Release;
using SharedLibrary.Intelligence.Film.V1.Resonance;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Film.V1.Budget;

public sealed record BudgetSlot(
    int    SlotIndex,
    string FilmId,
    long   SlotCostInr,
    long   CumulativeCostInr,
    string SlotHashBlake2b)
{
    public const string SchemaTag = "cinema.film.budget.slot.v1";
}

public sealed record BudgetEnvelope(
    string                      Schema,
    int                         SlotCount,
    string                      RegistryHashBoundBlake2b,
    string                      ReleasePlanHashBoundBlake2b,
    ImmutableArray<BudgetSlot>  Slots,
    long                        TotalBudgetInr,
    long                        MaxSingleSlotInr,
    long                        MeanSlotInr,
    string                      SlotsMerkleBlake2b,
    string                      EnvelopeHashBlake2b,
    string                      SignatureHex)
{
    public const string SchemaTag = "cinema.film.budget.envelope.v1";
}

public static class BudgetEnvelopePlanner
{
    public const string Ns = "cinema.film.budget.envelope";

    public static BudgetEnvelope Plan(
        FilmDefinitionRegistry registry,
        FilmResonanceGraph     graph,
        ReleaseOrderPlan       releasePlan,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(releasePlan);
        if (!FilmDefinitionRegistrySigner.Verify(registry, eExp, n))
            throw new InvalidOperationException(Reason("registry-unverified"));
        if (!ReleaseOrderPlanner.Verify(releasePlan, registry, graph, eExp, n))
            throw new InvalidOperationException(Reason("release-plan-unverified"));

        var lookup = registry.Entries.ToDictionary(f => f.FilmId, f => f, StringComparer.Ordinal);
        long running = 0, maxSlot = 0;
        var slots = new List<BudgetSlot>(releasePlan.Slots.Length);
        foreach (var rs in releasePlan.Slots)
        {
            if (!lookup.TryGetValue(rs.FilmId, out var film))
                throw new InvalidOperationException(Reason($"film-id-missing|{rs.FilmId}"));
            long cost = film.RenderCostCeilingInr;
            if (cost < 0) throw new InvalidOperationException(Reason($"cost-negative|{rs.FilmId}|{cost}"));
            running += cost;
            if (cost > maxSlot) maxSlot = cost;
            var draft = new BudgetSlot(
                SlotIndex:         rs.SlotIndex,
                FilmId:            rs.FilmId,
                SlotCostInr:       cost,
                CumulativeCostInr: running,
                SlotHashBlake2b:   "");
            slots.Add(draft with { SlotHashBlake2b = ComputeSlotHash(draft) });
        }
        long mean = slots.Count == 0 ? 0 : running / slots.Count;

        var merkle = ComputeMerkle(slots);
        var draft2 = new BudgetEnvelope(
            Schema:                      BudgetEnvelope.SchemaTag,
            SlotCount:                   slots.Count,
            RegistryHashBoundBlake2b:    registry.RegistryHashBlake2b,
            ReleasePlanHashBoundBlake2b: releasePlan.PlanHashBlake2b,
            Slots:                       slots.ToImmutableArray(),
            TotalBudgetInr:              running,
            MaxSingleSlotInr:            maxSlot,
            MeanSlotInr:                 mean,
            SlotsMerkleBlake2b:          merkle,
            EnvelopeHashBlake2b:         "",
            SignatureHex:                "");

        var bytes = CanonicalJson(draft2);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft2 with
        {
            EnvelopeHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex        = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(
        BudgetEnvelope         envelope,
        FilmDefinitionRegistry registry,
        FilmResonanceGraph     graph,
        ReleaseOrderPlan       releasePlan,
        BigInteger eExp, BigInteger n)
    {
        if (envelope is null || registry is null || graph is null || releasePlan is null) return false;
        if (envelope.Schema != BudgetEnvelope.SchemaTag) return false;
        if (string.IsNullOrEmpty(envelope.EnvelopeHashBlake2b) || string.IsNullOrEmpty(envelope.SignatureHex)) return false;
        if (envelope.Slots.IsDefault) return false;
        if (envelope.SlotCount != envelope.Slots.Length) return false;
        if (envelope.SlotCount != releasePlan.Slots.Length) return false;
        if (!string.Equals(envelope.RegistryHashBoundBlake2b,    registry.RegistryHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;
        if (!string.Equals(envelope.ReleasePlanHashBoundBlake2b, releasePlan.PlanHashBlake2b,  StringComparison.OrdinalIgnoreCase)) return false;
        if (!FilmDefinitionRegistrySigner.Verify(registry, eExp, n)) return false;
        if (!ReleaseOrderPlanner.Verify(releasePlan, registry, graph, eExp, n)) return false;

        var lookup = registry.Entries.ToDictionary(f => f.FilmId, f => f, StringComparer.Ordinal);
        long running = 0, maxSlot = 0;
        for (int i = 0; i < envelope.Slots.Length; i++)
        {
            var s  = envelope.Slots[i];
            var rs = releasePlan.Slots[i];
            if (s.SlotIndex != rs.SlotIndex) return false;
            if (!string.Equals(s.FilmId, rs.FilmId, StringComparison.Ordinal)) return false;
            if (!lookup.TryGetValue(s.FilmId, out var film)) return false;
            if (s.SlotCostInr != film.RenderCostCeilingInr) return false;
            if (s.SlotCostInr < 0) return false;
            running += s.SlotCostInr;
            if (s.SlotCostInr > maxSlot) maxSlot = s.SlotCostInr;
            if (s.CumulativeCostInr != running) return false;
            var fresh = s with { SlotHashBlake2b = "" };
            if (!string.Equals(ComputeSlotHash(fresh), s.SlotHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;
        }
        if (envelope.TotalBudgetInr   != running) return false;
        if (envelope.MaxSingleSlotInr != maxSlot) return false;
        long expectedMean = envelope.SlotCount == 0 ? 0 : running / envelope.SlotCount;
        if (envelope.MeanSlotInr != expectedMean) return false;

        var expectedMerkle = ComputeMerkle(envelope.Slots);
        if (!string.Equals(expectedMerkle, envelope.SlotsMerkleBlake2b, StringComparison.OrdinalIgnoreCase)) return false;

        var draft = envelope with { EnvelopeHashBlake2b = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), envelope.EnvelopeHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + envelope.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == msg;
    }

    private static string ComputeSlotHash(BudgetSlot s)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema",              BudgetSlot.SchemaTag);
            w.WriteNumber("slot_index",          s.SlotIndex);
            w.WriteString("film_id",             s.FilmId);
            w.WriteNumber("slot_cost_inr",       s.SlotCostInr);
            w.WriteNumber("cumulative_cost_inr", s.CumulativeCostInr);
            w.WriteEndObject();
        }
        return Convert.ToHexString(Blake2bHash.Hash(ms.ToArray(), 32).Digest);
    }

    private static byte[] CanonicalJson(BudgetEnvelope env)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema",                  env.Schema);
            w.WriteNumber("slot_count",              env.SlotCount);
            w.WriteString("registry_hash_bound",     env.RegistryHashBoundBlake2b);
            w.WriteString("release_plan_hash_bound", env.ReleasePlanHashBoundBlake2b);
            w.WriteNumber("total_budget_inr",        env.TotalBudgetInr);
            w.WriteNumber("max_single_slot_inr",     env.MaxSingleSlotInr);
            w.WriteNumber("mean_slot_inr",           env.MeanSlotInr);
            w.WriteString("slots_merkle",            env.SlotsMerkleBlake2b);
            w.WriteStartArray("slots");
            foreach (var s in env.Slots)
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

    private static string ComputeMerkle(IReadOnlyList<BudgetSlot> slots)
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
