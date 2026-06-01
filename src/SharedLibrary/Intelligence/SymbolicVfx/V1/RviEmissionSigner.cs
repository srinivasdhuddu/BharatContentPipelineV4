// Bharat Cinema OS · Tier 6.3 · Stream09 VFX Symbolic Rvi emitter.
//
// Pure-static: emits a signed `RviEmission` of reaction-handle impulses keyed
// to a (beat, terrainArchetype, anchor) triple. Determinism via canonical sort
// (TimeMs, SlotOrdinal). Fail-closed on bad anchor.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.Brf.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.SymbolicVfx.V1;

public static class RviEmissionSigner
{
    public const string Ns = "cinema.vfx.symbolic.rvi.emission";

    public static RviEmission Emit(
        string beatId,
        LokaAnchor anchor,
        string terrainArchetypeRef,
        IReadOnlyList<RviImpulse> impulses,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrWhiteSpace(beatId)) throw new InvalidOperationException(Reason("beat-id-blank"));
        if (anchor is null) throw new InvalidOperationException(Reason("anchor-null"));
        if (!LokaAnchorSigner.Verify(anchor, eExp, n))
            throw new InvalidOperationException(Reason("anchor-unverified"));
        if (string.IsNullOrWhiteSpace(terrainArchetypeRef))
            throw new InvalidOperationException(Reason("terrain-ref-blank"));
        if (impulses is null || impulses.Count < RviEmission.MinImpulseCount)
            throw new InvalidOperationException(Reason($"impulse-count|{impulses?.Count ?? 0}"));
        if (impulses.Count > RviEmission.MaxImpulseCount)
            throw new InvalidOperationException(Reason($"impulse-count-too-many|{impulses.Count}"));

        var sorted = impulses
            .OrderBy(i => i.TimeMs)
            .ThenBy(i => i.SlotOrdinal)
            .ToList();

        long prevTime = -1; int prevSlot = -1;
        foreach (var i in sorted)
        {
            if (!Enum.IsDefined(typeof(ReactionHandleSlot), i.Slot))
                throw new InvalidOperationException(Reason($"slot-undef|{i.Slot}"));
            if (i.SlotOrdinal != (int)i.Slot)
                throw new InvalidOperationException(Reason($"slot-ordinal-mismatch|{i.Slot}|{i.SlotOrdinal}"));
            if (i.TimeMs < RviImpulse.TimeMin || i.TimeMs > RviImpulse.TimeMax)
                throw new InvalidOperationException(Reason($"time-oor|{i.TimeMs}"));
            if (double.IsNaN(i.Amplitude) || double.IsInfinity(i.Amplitude))
                throw new InvalidOperationException(Reason($"amplitude-not-finite|{i.Amplitude}"));
            if (i.Amplitude < RviImpulse.AmplitudeMin || i.Amplitude > RviImpulse.AmplitudeMax)
                throw new InvalidOperationException(Reason($"amplitude-oor|{i.Amplitude}"));
            if (double.IsNaN(i.DurationMs) || double.IsInfinity(i.DurationMs))
                throw new InvalidOperationException(Reason($"duration-not-finite|{i.DurationMs}"));
            if (i.DurationMs < RviImpulse.DurationMin || i.DurationMs > RviImpulse.DurationMax)
                throw new InvalidOperationException(Reason($"duration-oor|{i.DurationMs}"));
            if (i.TimeMs == prevTime && i.SlotOrdinal == prevSlot)
                throw new InvalidOperationException(Reason($"duplicate-impulse|{i.TimeMs}|{i.SlotOrdinal}"));
            prevTime = i.TimeMs; prevSlot = i.SlotOrdinal;
        }

        var bySlot = sorted.GroupBy(i => i.SlotOrdinal)
            .OrderBy(g => g.Key)
            .Select(g => $"slot{g.Key}={g.Count()}")
            .ToList();
        var reasons = new List<string>
        {
            $"{Ns}/anchor={anchor.AnchorHashBlake2bHex}|loka={anchor.Loka}",
            $"{Ns}/terrain={terrainArchetypeRef}|impulses={sorted.Count}",
            $"{Ns}/by-slot=[{string.Join(",", bySlot)}]",
        };

        var draft = new RviEmission(
            Schema:                 RviEmission.SchemaTag,
            BeatId:                 beatId,
            TerrainArchetypeRef:    terrainArchetypeRef,
            AnchorHashHex:          anchor.AnchorHashBlake2bHex,
            Impulses:               sorted,
            ReasonTrace:            reasons,
            EmissionHashBlake2bHex: "",
            SignatureHex:           "");
        var hash = Blake2bHash.Hash(Canonical(draft), 32);
        var msg  = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig  = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            EmissionHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex           = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(RviEmission e, BigInteger eExp, BigInteger n)
    {
        if (e is null) return false;
        if (e.Schema != RviEmission.SchemaTag) return false;
        if (string.IsNullOrWhiteSpace(e.BeatId)) return false;
        if (string.IsNullOrWhiteSpace(e.TerrainArchetypeRef)) return false;
        if (e.Impulses is null || e.Impulses.Count < RviEmission.MinImpulseCount) return false;
        if (e.Impulses.Count > RviEmission.MaxImpulseCount) return false;
        if (e.ReasonTrace is null || e.ReasonTrace.Count < RviEmission.MinReasonTraceCount) return false;
        long prevTime = -1; int prevSlot = -1;
        foreach (var i in e.Impulses)
        {
            if (!Enum.IsDefined(typeof(ReactionHandleSlot), i.Slot)) return false;
            if (i.SlotOrdinal != (int)i.Slot) return false;
            if (i.Amplitude < RviImpulse.AmplitudeMin || i.Amplitude > RviImpulse.AmplitudeMax) return false;
            if (i.DurationMs < RviImpulse.DurationMin || i.DurationMs > RviImpulse.DurationMax) return false;
            if (i.TimeMs < prevTime) return false;
            if (i.TimeMs == prevTime && i.SlotOrdinal <= prevSlot) return false;
            prevTime = i.TimeMs; prevSlot = i.SlotOrdinal;
        }
        var draft = e with { EmissionHashBlake2bHex = "", SignatureHex = "" };
        var hash  = Blake2bHash.Hash(Canonical(draft), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), e.EmissionHashBlake2bHex, StringComparison.Ordinal)) return false;
        if (!BigInteger.TryParse(e.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        return msg == BigInteger.ModPow(sig, eExp, n);
    }

    private static byte[] Canonical(RviEmission e)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",  e.Schema);
            w.WriteString("beat",    e.BeatId);
            w.WriteString("terrain", e.TerrainArchetypeRef);
            w.WriteString("anchor",  e.AnchorHashHex);
            w.WriteStartArray("imp");
            foreach (var i in e.Impulses)
            {
                w.WriteStartArray();
                w.WriteNumberValue(i.TimeMs);
                w.WriteNumberValue(i.SlotOrdinal);
                w.WriteNumberValue(i.Amplitude);
                w.WriteNumberValue(i.DurationMs);
                w.WriteEndArray();
            }
            w.WriteEndArray();
            w.WriteStartArray("reasons");
            foreach (var r in e.ReasonTrace) w.WriteStringValue(r);
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
