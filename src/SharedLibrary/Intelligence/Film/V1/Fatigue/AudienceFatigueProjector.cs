// Bharat Cinema OS · Tier 6.25 — AudienceFatigueProjector.
//
// BEYOND-AIM novelty: signed per-slot audience-fatigue forecast
// computed PLAN-TIME (no live telemetry) by composing the Tier 6.22
// ReleaseOrderPlan AdjacencyResonance with the Tier 6.7
// AudienceTwinRegenPlan bucket lattice (Low/Medium/High/Critical
// ceilings 0.05/0.15/0.30, retune cap clamp[0.10, 0.50]).
//
// For each ReleaseSlot we emit:
//   * AdjacencyResonance (mirrored from Tier 6.22)
//   * PriorityOrdinal/Tag — classified via shared regen-bucket
//   * TriggerRegen — false only when Priority=Low (slot0 always Low)
//   * AxisRetuneCap — clamp(AdjacencyResonance*0.5, [0.10, 0.50])
//
// Whole-plan summary pins: MaxPriorityOrdinal across slots, count of
// TriggerRegen slots. Signed envelope bound to BOTH RegistryHash AND
// PlanHash so a forged shuffle/swap fails.
//
// Pure-static, deterministic, Law-15 additive — does NOT touch
// AudienceTwinRegenPlanner / ReleaseOrderPlanner / registry signer.
//
// Reason-trace Ns "cinema.film.audience.fatigue.projection".

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.AudienceTwinRegen.V1;
using SharedLibrary.Intelligence.Film.V1.Definition;
using SharedLibrary.Intelligence.Film.V1.Release;
using SharedLibrary.Intelligence.Film.V1.Resonance;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Film.V1.Fatigue;

public sealed record FatigueSlot(
    int    SlotIndex,
    string FilmId,
    double AdjacencyResonance,
    int    PriorityOrdinal,
    string PriorityTag,
    bool   TriggerRegen,
    double AxisRetuneCap,
    string SlotHashBlake2b)
{
    public const string SchemaTag = "cinema.film.audience.fatigue.slot.v1";
}

public sealed record AudienceFatigueProjection(
    string                       Schema,
    int                          SlotCount,
    string                       RegistryHashBoundBlake2b,
    string                       ReleasePlanHashBoundBlake2b,
    ImmutableArray<FatigueSlot>  Slots,
    int                          MaxPriorityOrdinal,
    int                          RegenTriggerCount,
    string                       SlotsMerkleBlake2b,
    string                       ProjectionHashBlake2b,
    string                       SignatureHex)
{
    public const string SchemaTag = "cinema.film.audience.fatigue.projection.v1";
}

public static class AudienceFatigueProjector
{
    public const string Ns = "cinema.film.audience.fatigue.projection";

    public static AudienceFatigueProjection Project(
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

        var slots = new List<FatigueSlot>(releasePlan.Slots.Length);
        int maxOrd = 0, trig = 0;
        foreach (var rs in releasePlan.Slots)
        {
            var (ord, tag, trigger, cap) = Classify(rs.AdjacencyResonance);
            if (ord > maxOrd) maxOrd = ord;
            if (trigger) trig++;
            var draft = new FatigueSlot(
                SlotIndex:          rs.SlotIndex,
                FilmId:             rs.FilmId,
                AdjacencyResonance: rs.AdjacencyResonance,
                PriorityOrdinal:    ord,
                PriorityTag:        tag,
                TriggerRegen:       trigger,
                AxisRetuneCap:      cap,
                SlotHashBlake2b:    "");
            slots.Add(draft with { SlotHashBlake2b = ComputeSlotHash(draft) });
        }
        var merkle = ComputeMerkle(slots);
        var draft2 = new AudienceFatigueProjection(
            Schema:                      AudienceFatigueProjection.SchemaTag,
            SlotCount:                   slots.Count,
            RegistryHashBoundBlake2b:    registry.RegistryHashBlake2b,
            ReleasePlanHashBoundBlake2b: releasePlan.PlanHashBlake2b,
            Slots:                       slots.ToImmutableArray(),
            MaxPriorityOrdinal:          maxOrd,
            RegenTriggerCount:           trig,
            SlotsMerkleBlake2b:          merkle,
            ProjectionHashBlake2b:       "",
            SignatureHex:                "");

        var bytes = CanonicalJson(draft2);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft2 with
        {
            ProjectionHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex          = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(
        AudienceFatigueProjection proj,
        FilmDefinitionRegistry    registry,
        FilmResonanceGraph        graph,
        ReleaseOrderPlan          releasePlan,
        BigInteger eExp, BigInteger n)
    {
        if (proj is null || registry is null || graph is null || releasePlan is null) return false;
        if (proj.Schema != AudienceFatigueProjection.SchemaTag) return false;
        if (string.IsNullOrEmpty(proj.ProjectionHashBlake2b) || string.IsNullOrEmpty(proj.SignatureHex)) return false;
        if (proj.Slots.IsDefault) return false;
        if (proj.SlotCount != proj.Slots.Length) return false;
        if (proj.SlotCount != releasePlan.Slots.Length) return false;
        if (!string.Equals(proj.RegistryHashBoundBlake2b,    registry.RegistryHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;
        if (!string.Equals(proj.ReleasePlanHashBoundBlake2b, releasePlan.PlanHashBlake2b,  StringComparison.OrdinalIgnoreCase)) return false;
        if (!FilmDefinitionRegistrySigner.Verify(registry, eExp, n)) return false;
        if (!ReleaseOrderPlanner.Verify(releasePlan, registry, graph, eExp, n)) return false;

        int maxOrd = 0, trig = 0;
        for (int i = 0; i < proj.Slots.Length; i++)
        {
            var s  = proj.Slots[i];
            var rs = releasePlan.Slots[i];
            if (s.SlotIndex != rs.SlotIndex) return false;
            if (!string.Equals(s.FilmId, rs.FilmId, StringComparison.Ordinal)) return false;
            if (Math.Abs(s.AdjacencyResonance - rs.AdjacencyResonance) > 1e-12) return false;
            var (ord, tag, trigger, cap) = Classify(s.AdjacencyResonance);
            if (ord != s.PriorityOrdinal) return false;
            if (!string.Equals(tag, s.PriorityTag, StringComparison.Ordinal)) return false;
            if (trigger != s.TriggerRegen) return false;
            if (Math.Abs(cap - s.AxisRetuneCap) > 1e-12) return false;
            if (ord > maxOrd) maxOrd = ord;
            if (trigger) trig++;
            var fresh = s with { SlotHashBlake2b = "" };
            if (!string.Equals(ComputeSlotHash(fresh), s.SlotHashBlake2b, StringComparison.OrdinalIgnoreCase))
                return false;
        }
        if (proj.MaxPriorityOrdinal != maxOrd) return false;
        if (proj.RegenTriggerCount  != trig)   return false;

        var expectedMerkle = ComputeMerkle(proj.Slots);
        if (!string.Equals(expectedMerkle, proj.SlotsMerkleBlake2b, StringComparison.OrdinalIgnoreCase)) return false;

        var draft = proj with { ProjectionHashBlake2b = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), proj.ProjectionHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + proj.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == msg;
    }

    /// <summary>
    /// Reuses the Tier 6.7 regen-bucket lattice (Low/Medium/High/Critical
    /// ceilings 0.05/0.15/0.30, retune cap clamp[0.10, 0.50]) so the
    /// fatigue projection speaks the same priority language as live
    /// twin-regen runtime — the operator sees one ladder, not two.
    /// </summary>
    public static (int ordinal, string tag, bool trigger, double cap) Classify(double adjacencyResonance)
    {
        var pri = adjacencyResonance < AudienceTwinRegenPlan.LowCeiling    ? RegenPriority.Low
                : adjacencyResonance < AudienceTwinRegenPlan.MediumCeiling ? RegenPriority.Medium
                : adjacencyResonance < AudienceTwinRegenPlan.HighCeiling   ? RegenPriority.High
                :                                                            RegenPriority.Critical;
        string tag = pri switch
        {
            RegenPriority.Low      => "low",
            RegenPriority.Medium   => "medium",
            RegenPriority.High     => "high",
            RegenPriority.Critical => "critical",
            _                      => "low",
        };
        bool trigger = pri != RegenPriority.Low;
        double cap = adjacencyResonance * 0.5;
        if (cap < AudienceTwinRegenPlan.RetuneCapMin) cap = AudienceTwinRegenPlan.RetuneCapMin;
        if (cap > AudienceTwinRegenPlan.RetuneCapMax) cap = AudienceTwinRegenPlan.RetuneCapMax;
        return ((int)pri, tag, trigger, cap);
    }

    private static string ComputeSlotHash(FatigueSlot s)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema",               FatigueSlot.SchemaTag);
            w.WriteNumber("slot_index",           s.SlotIndex);
            w.WriteString("film_id",              s.FilmId);
            w.WriteString("adjacency_resonance",  s.AdjacencyResonance.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteNumber("priority_ordinal",     s.PriorityOrdinal);
            w.WriteString("priority_tag",         s.PriorityTag);
            w.WriteBoolean("trigger_regen",       s.TriggerRegen);
            w.WriteString("axis_retune_cap",      s.AxisRetuneCap.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteEndObject();
        }
        return Convert.ToHexString(Blake2bHash.Hash(ms.ToArray(), 32).Digest);
    }

    private static byte[] CanonicalJson(AudienceFatigueProjection p)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema",                  p.Schema);
            w.WriteNumber("slot_count",              p.SlotCount);
            w.WriteString("registry_hash_bound",     p.RegistryHashBoundBlake2b);
            w.WriteString("release_plan_hash_bound", p.ReleasePlanHashBoundBlake2b);
            w.WriteNumber("max_priority_ordinal",    p.MaxPriorityOrdinal);
            w.WriteNumber("regen_trigger_count",     p.RegenTriggerCount);
            w.WriteString("slots_merkle",            p.SlotsMerkleBlake2b);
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

    private static string ComputeMerkle(IReadOnlyList<FatigueSlot> slots)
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
