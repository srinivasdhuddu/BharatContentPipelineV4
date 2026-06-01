// Bharat Cinema OS · Tier 6.4 · Stream12 Cpbr + Erse signers.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.PillarBoundary.V1;

public static class CrossPillarBoundaryReceiptSigner
{
    public const string Ns = "cinema.pillar.boundary.receipt";

    public static CrossPillarBoundaryReceipt Mint(
        long sequenceIndex,
        string beatId,
        PillarId sourcePillar,
        PillarId targetPillar,
        string sourceArtifactHashHex,
        string targetArtifactHashHex,
        IReadOnlyList<BoundaryInvariantCheck> invariants,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (sequenceIndex < 0) throw new InvalidOperationException(Reason($"sequence-negative|{sequenceIndex}"));
        if (string.IsNullOrWhiteSpace(beatId)) throw new InvalidOperationException(Reason("beat-id-blank"));
        if (!Enum.IsDefined(typeof(PillarId), sourcePillar)) throw new InvalidOperationException(Reason($"source-pillar-undef|{sourcePillar}"));
        if (!Enum.IsDefined(typeof(PillarId), targetPillar)) throw new InvalidOperationException(Reason($"target-pillar-undef|{targetPillar}"));
        if (sourcePillar == targetPillar) throw new InvalidOperationException(Reason($"pillar-self-loop|{sourcePillar}"));
        ValidateHex(sourceArtifactHashHex, "source-artifact-hash");
        ValidateHex(targetArtifactHashHex, "target-artifact-hash");
        if (invariants is null || invariants.Count < CrossPillarBoundaryReceipt.MinInvariantCount)
            throw new InvalidOperationException(Reason($"invariant-count|{invariants?.Count ?? 0}"));
        if (invariants.Count > CrossPillarBoundaryReceipt.MaxInvariantCount)
            throw new InvalidOperationException(Reason($"invariant-count-too-many|{invariants.Count}"));
        var nameSeen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var inv in invariants)
        {
            if (inv is null) throw new InvalidOperationException(Reason("invariant-null"));
            if (string.IsNullOrWhiteSpace(inv.InvariantName)
                || inv.InvariantName.Length < BoundaryInvariantCheck.InvariantNameMinLen
                || inv.InvariantName.Length > BoundaryInvariantCheck.InvariantNameMaxLen)
                throw new InvalidOperationException(Reason($"invariant-name-bad|{inv.InvariantName}"));
            if (!nameSeen.Add(inv.InvariantName))
                throw new InvalidOperationException(Reason($"invariant-duplicate|{inv.InvariantName}"));
            // Fail-closed: any invariant must hold to mint.
            if (!inv.Held) throw new InvalidOperationException(Reason($"invariant-failed|{inv.InvariantName}"));
        }

        // Canonical sort by InvariantName.
        var sorted = invariants.OrderBy(i => i.InvariantName, StringComparer.Ordinal).ToList();

        var reasons = new List<string>
        {
            $"{Ns}/source={sourcePillar}|hash={sourceArtifactHashHex[..16]}...",
            $"{Ns}/target={targetPillar}|hash={targetArtifactHashHex[..16]}...",
            $"{Ns}/invariants-held={sorted.Count}|names=[{string.Join(",", sorted.Select(i => i.InvariantName))}]",
        };

        var draft = new CrossPillarBoundaryReceipt(
            Schema:                CrossPillarBoundaryReceipt.SchemaTag,
            SequenceIndex:         sequenceIndex,
            BeatId:                beatId,
            SourcePillar:          sourcePillar,
            SourcePillarOrdinal:   (int)sourcePillar,
            TargetPillar:          targetPillar,
            TargetPillarOrdinal:   (int)targetPillar,
            SourceArtifactHashHex: sourceArtifactHashHex,
            TargetArtifactHashHex: targetArtifactHashHex,
            Invariants:            sorted,
            ReasonTrace:           reasons,
            ReceiptHashBlake2bHex: "",
            SignatureHex:          "");
        var hash = Blake2bHash.Hash(Canonical(draft), 32);
        var msg  = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig  = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            ReceiptHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex          = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(CrossPillarBoundaryReceipt r, BigInteger eExp, BigInteger n)
    {
        if (r is null) return false;
        if (r.Schema != CrossPillarBoundaryReceipt.SchemaTag) return false;
        if (r.SequenceIndex < 0) return false;
        if (string.IsNullOrWhiteSpace(r.BeatId)) return false;
        if (!Enum.IsDefined(typeof(PillarId), r.SourcePillar)) return false;
        if (!Enum.IsDefined(typeof(PillarId), r.TargetPillar)) return false;
        if (r.SourcePillar == r.TargetPillar) return false;
        if (r.SourcePillarOrdinal != (int)r.SourcePillar) return false;
        if (r.TargetPillarOrdinal != (int)r.TargetPillar) return false;
        if (!IsHex(r.SourceArtifactHashHex) || !IsHex(r.TargetArtifactHashHex)) return false;
        if (r.Invariants is null || r.Invariants.Count < CrossPillarBoundaryReceipt.MinInvariantCount) return false;
        if (r.Invariants.Count > CrossPillarBoundaryReceipt.MaxInvariantCount) return false;
        string? prev = null;
        foreach (var inv in r.Invariants)
        {
            if (inv is null) return false;
            if (!inv.Held) return false;
            if (prev is not null && string.CompareOrdinal(inv.InvariantName, prev) <= 0) return false;
            prev = inv.InvariantName;
        }
        if (r.ReasonTrace is null || r.ReasonTrace.Count < CrossPillarBoundaryReceipt.MinReasonTraceCount) return false;
        var draft = r with { ReceiptHashBlake2bHex = "", SignatureHex = "" };
        var hash  = Blake2bHash.Hash(Canonical(draft), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ReceiptHashBlake2bHex, StringComparison.Ordinal)) return false;
        if (!BigInteger.TryParse(r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        return msg == BigInteger.ModPow(sig, eExp, n);
    }

    private static byte[] Canonical(CrossPillarBoundaryReceipt r)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",  r.Schema);
            w.WriteNumber("seq",     r.SequenceIndex);
            w.WriteString("beat",    r.BeatId);
            w.WriteNumber("src",     r.SourcePillarOrdinal);
            w.WriteNumber("dst",     r.TargetPillarOrdinal);
            w.WriteString("srcHash", r.SourceArtifactHashHex);
            w.WriteString("dstHash", r.TargetArtifactHashHex);
            w.WriteStartArray("inv");
            foreach (var inv in r.Invariants)
            {
                w.WriteStartArray();
                w.WriteStringValue(inv.InvariantName);
                w.WriteBooleanValue(inv.Held);
                w.WriteEndArray();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    private static void ValidateHex(string h, string label)
    {
        if (string.IsNullOrWhiteSpace(h) || h.Length != CrossPillarBoundaryReceipt.HashHexBytes || !IsHex(h))
            throw new InvalidOperationException(Reason($"{label}-bad|{h?.Length ?? 0}"));
    }

    private static bool IsHex(string h)
    {
        if (string.IsNullOrEmpty(h) || h.Length != CrossPillarBoundaryReceipt.HashHexBytes) return false;
        foreach (var c in h)
            if (!((c >= '0' && c <= '9') || (c >= 'A' && c <= 'F'))) return false;
        return true;
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}

public static class EpisodicReceiptSyncSigner
{
    public const string Ns = "cinema.pillar.boundary.episodic.sync";

    public static EpisodicReceiptSync Synchronize(
        string episodeId,
        IReadOnlyList<CrossPillarBoundaryReceipt> receipts,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrWhiteSpace(episodeId)) throw new InvalidOperationException(Reason("episode-id-blank"));
        if (receipts is null || receipts.Count < EpisodicReceiptSync.MinReceiptCount)
            throw new InvalidOperationException(Reason($"receipt-count|{receipts?.Count ?? 0}"));
        if (receipts.Count > EpisodicReceiptSync.MaxReceiptCount)
            throw new InvalidOperationException(Reason($"receipt-count-too-many|{receipts.Count}"));

        // Verify each receipt and enforce strict ascending SequenceIndex.
        long expectedSeq = 0;
        foreach (var r in receipts)
        {
            if (!CrossPillarBoundaryReceiptSigner.Verify(r, eExp, n))
                throw new InvalidOperationException(Reason($"receipt-unverified|seq={r?.SequenceIndex}"));
            if (r.SequenceIndex != expectedSeq)
                throw new InvalidOperationException(Reason($"sequence-gap|expected={expectedSeq}|got={r.SequenceIndex}"));
            expectedSeq++;
        }

        // Prev-hash chain: ch[0] = "" (genesis), ch[i] = Blake2b(ch[i-1] || receipts[i-1].ReceiptHashHex).
        var chain = new List<string>(receipts.Count) { "" };
        for (int i = 0; i < receipts.Count - 1; i++)
        {
            var prev = chain[i];
            var leaf = receipts[i].ReceiptHashBlake2bHex;
            var h = Blake2bHash.Hash(System.Text.Encoding.UTF8.GetBytes(prev + "|" + leaf), 32);
            chain.Add(Convert.ToHexString(h.Digest));
        }
        // Episodic root = Blake2b(prevChain[^1] || receipts[^1].ReceiptHashHex).
        var rootBytes = Blake2bHash.Hash(System.Text.Encoding.UTF8.GetBytes(chain[^1] + "|" + receipts[^1].ReceiptHashBlake2bHex), 32);
        var rootHex = Convert.ToHexString(rootBytes.Digest);

        var pillarsTouched = receipts
            .SelectMany(r => new[] { r.SourcePillar, r.TargetPillar })
            .Distinct()
            .OrderBy(p => (int)p)
            .Select(p => p.ToString())
            .ToList();
        var reasons = new List<string>
        {
            $"{Ns}/episode={episodeId}|receipts={receipts.Count}",
            $"{Ns}/pillars-touched=[{string.Join(",", pillarsTouched)}]",
            $"{Ns}/root={rootHex[..16]}...",
        };

        var draft = new EpisodicReceiptSync(
            Schema:                     EpisodicReceiptSync.SchemaTag,
            EpisodeId:                  episodeId,
            Receipts:                   receipts,
            PrevHashChain:              chain,
            EpisodicRootHashBlake2bHex: rootHex,
            ReasonTrace:                reasons,
            SyncHashBlake2bHex:         "",
            SignatureHex:               "");
        var hash = Blake2bHash.Hash(Canonical(draft), 32);
        var msg  = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig  = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            SyncHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex       = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(EpisodicReceiptSync s, BigInteger eExp, BigInteger n)
    {
        if (s is null) return false;
        if (s.Schema != EpisodicReceiptSync.SchemaTag) return false;
        if (string.IsNullOrWhiteSpace(s.EpisodeId)) return false;
        if (s.Receipts is null || s.Receipts.Count < EpisodicReceiptSync.MinReceiptCount) return false;
        if (s.Receipts.Count > EpisodicReceiptSync.MaxReceiptCount) return false;
        if (s.PrevHashChain is null || s.PrevHashChain.Count != s.Receipts.Count) return false;
        if (s.ReasonTrace is null || s.ReasonTrace.Count < EpisodicReceiptSync.MinReasonTraceCount) return false;

        // Re-verify each receipt + sequence.
        long expectedSeq = 0;
        foreach (var r in s.Receipts)
        {
            if (!CrossPillarBoundaryReceiptSigner.Verify(r, eExp, n)) return false;
            if (r.SequenceIndex != expectedSeq) return false;
            expectedSeq++;
        }

        // Re-derive chain and root.
        if (s.PrevHashChain[0] != "") return false;
        for (int i = 1; i < s.Receipts.Count; i++)
        {
            var h = Blake2bHash.Hash(System.Text.Encoding.UTF8.GetBytes(s.PrevHashChain[i - 1] + "|" + s.Receipts[i - 1].ReceiptHashBlake2bHex), 32);
            if (!string.Equals(Convert.ToHexString(h.Digest), s.PrevHashChain[i], StringComparison.Ordinal)) return false;
        }
        var rootBytes = Blake2bHash.Hash(System.Text.Encoding.UTF8.GetBytes(s.PrevHashChain[^1] + "|" + s.Receipts[^1].ReceiptHashBlake2bHex), 32);
        if (!string.Equals(Convert.ToHexString(rootBytes.Digest), s.EpisodicRootHashBlake2bHex, StringComparison.Ordinal)) return false;

        var draft = s with { SyncHashBlake2bHex = "", SignatureHex = "" };
        var hash  = Blake2bHash.Hash(Canonical(draft), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), s.SyncHashBlake2bHex, StringComparison.Ordinal)) return false;
        if (!BigInteger.TryParse(s.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        return msg == BigInteger.ModPow(sig, eExp, n);
    }

    private static byte[] Canonical(EpisodicReceiptSync s)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",  s.Schema);
            w.WriteString("episode", s.EpisodeId);
            w.WriteStartArray("rh");
            foreach (var r in s.Receipts) w.WriteStringValue(r.ReceiptHashBlake2bHex);
            w.WriteEndArray();
            w.WriteStartArray("ch");
            foreach (var c in s.PrevHashChain) w.WriteStringValue(c);
            w.WriteEndArray();
            w.WriteString("root",    s.EpisodicRootHashBlake2bHex);
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
