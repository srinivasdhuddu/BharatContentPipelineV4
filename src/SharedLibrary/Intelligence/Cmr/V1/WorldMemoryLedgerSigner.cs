// Bharat Cinema OS - Epic H1. World-memory ledger signer.
// Pure-static. Two builder paths:
//   - Empty(request) -> genesis ledger (zero entries, head =
//     GenesisHead, story/nativity flow from signed request).
//   - Append(request, prevLedger, residue) -> new ledger with
//     one entry appended; prev ledger must be signed, residue
//     receipt must be signed, story/nativity axes must match
//     across all three. Entry hash =
//     Blake2b("cinema.cmr.world-memory|"+beat+"|"+prev+"|"+
//     residue).
// Standard Canonical-JSON + Blake2b + textbook RSA sign/verify
// matches the rest of the kernel. Reason-trace cinema.cmr.world.
// Retires substitution debt D7 (no cross-beat memory).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Cmr.V1;

public static class WorldMemoryLedgerSigner
{
    public const string Ns = "cinema.cmr.world";

    /// <summary>
    /// Build the genesis (empty) world-memory ledger for a signed
    /// request. Story / nativity axis tags flow from the signed
    /// request. HeadEntryHash = GenesisHead. Caller signs via
    /// <see cref="Sign"/>.
    /// </summary>
    public static WorldMemoryLedgerReceipt Empty(CinemaOsRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrEmpty(request.RequestHashBlake2b))
            throw new InvalidOperationException(Reason("request-unsigned"));

        return new WorldMemoryLedgerReceipt(
            Schema: WorldMemoryLedgerReceipt.SchemaTag,
            StoryAxisTag: request.StoryCategory.ToString(),
            NativityAxisTag: request.NativityLane.ToString(),
            Entries: Array.Empty<WorldMemoryEntry>(),
            HeadEntryHash: WorldMemoryLedgerReceipt.GenesisHead,
            LedgerHashBlake2b: "",
            SignatureHex: "");
    }

    /// <summary>
    /// Append one beat's residue to a signed prev ledger. Both
    /// request + prev ledger + residue must be signed. Story /
    /// nativity axis tags must match across all three (so a
    /// ledger cannot be hijacked across stories). New entry's
    /// hash becomes the new HeadEntryHash. Caller signs via
    /// <see cref="Sign"/>.
    /// </summary>
    public static WorldMemoryLedgerReceipt Append(
        CinemaOsRequest request,
        WorldMemoryLedgerReceipt prev,
        CmrResidueReceipt residue)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(prev);
        ArgumentNullException.ThrowIfNull(residue);
        if (string.IsNullOrEmpty(request.RequestHashBlake2b))
            throw new InvalidOperationException(Reason("request-unsigned"));
        if (string.IsNullOrEmpty(prev.LedgerHashBlake2b))
            throw new InvalidOperationException(Reason("prev-ledger-unsigned"));
        if (string.IsNullOrEmpty(residue.ResidueHashBlake2b))
            throw new InvalidOperationException(Reason("residue-unsigned"));

        var storyTag = request.StoryCategory.ToString();
        var nativityTag = request.NativityLane.ToString();
        if (!string.Equals(prev.StoryAxisTag, storyTag, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("prev-ledger-story-mismatch"));
        if (!string.Equals(prev.NativityAxisTag, nativityTag, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("prev-ledger-nativity-mismatch"));
        if (!string.Equals(residue.StoryAxisTag, storyTag, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("residue-story-mismatch"));
        if (!string.Equals(residue.NativityAxisTag, nativityTag, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("residue-nativity-mismatch"));
        if (string.IsNullOrWhiteSpace(residue.SourceBeatId))
            throw new InvalidOperationException(Reason("residue-beat-empty"));

        var entryHash = ComputeEntryHash(residue.SourceBeatId, prev.HeadEntryHash, residue.ResidueHashBlake2b);
        var nextEntries = new List<WorldMemoryEntry>(prev.Entries.Count + 1);
        nextEntries.AddRange(prev.Entries);
        nextEntries.Add(new WorldMemoryEntry(
            BeatId: residue.SourceBeatId,
            PrevLedgerHash: prev.HeadEntryHash,
            ResidueHashBlake2b: residue.ResidueHashBlake2b,
            EntryHashBlake2b: entryHash));

        return new WorldMemoryLedgerReceipt(
            Schema: WorldMemoryLedgerReceipt.SchemaTag,
            StoryAxisTag: storyTag,
            NativityAxisTag: nativityTag,
            Entries: nextEntries,
            HeadEntryHash: entryHash,
            LedgerHashBlake2b: "",
            SignatureHex: "");
    }

    private static string ComputeEntryHash(string beatId, string prevHead, string residueHash)
    {
        var bytes = Encoding.UTF8.GetBytes($"{Ns}|{beatId}|{prevHead}|{residueHash}");
        var hash = Blake2bHash.Hash(bytes, 32);
        return Convert.ToHexString(hash.Digest);
    }

    private static byte[] CanonicalJson(WorldMemoryLedgerReceipt r)
    {
        var stripped = r with { LedgerHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            NumberHandling = JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    public static WorldMemoryLedgerReceipt Sign(WorldMemoryLedgerReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            LedgerHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(WorldMemoryLedgerReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.LedgerHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;

        // Recompute chain to defend against entry tampering.
        var prevHead = WorldMemoryLedgerReceipt.GenesisHead;
        for (int i = 0; i < r.Entries.Count; i++)
        {
            var e = r.Entries[i];
            if (!string.Equals(e.PrevLedgerHash, prevHead, StringComparison.OrdinalIgnoreCase))
                return false;
            var recomputed = ComputeEntryHash(e.BeatId, e.PrevLedgerHash, e.ResidueHashBlake2b);
            if (!string.Equals(recomputed, e.EntryHashBlake2b, StringComparison.OrdinalIgnoreCase))
                return false;
            prevHead = e.EntryHashBlake2b;
        }
        if (r.Entries.Count == 0)
        {
            if (!string.Equals(r.HeadEntryHash, WorldMemoryLedgerReceipt.GenesisHead, StringComparison.OrdinalIgnoreCase))
                return false;
        }
        else if (!string.Equals(r.HeadEntryHash, prevHead, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.LedgerHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
