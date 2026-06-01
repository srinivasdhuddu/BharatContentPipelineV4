// Bharat Cinema OS · Master substrate ledger signer.
//
// Mints + verifies signed MasterSubstrateEntry + MasterSubstrateLedger.
// Same NES pattern as every Cinema-OS signer: canonical JSON ->
// Blake2b-256 -> textbook RSA modular sign.
//
// Reason-trace Ns family:
//   "rcos.master.substrate.entry"
//   "rcos.master.substrate.ledger"

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.MasterSubstrate.V1;

public static class MasterSubstrateLedgerSigner
{
    public const string NsEntry  = "rcos.master.substrate.entry";
    public const string NsLedger = "rcos.master.substrate.ledger";

    // ─── entry mint / verify ────────────────────────────────────────

    public static MasterSubstrateEntry MintEntry(
        int    orderIndex,
        string childManifestName,
        string childSchemaTag,
        string childMasterHashBlake2b,
        string childSignatureHex,
        BigInteger d,
        BigInteger eExp,
        BigInteger n)
    {
        if (orderIndex < 1)
            throw new InvalidOperationException(ReasonEntry($"order-index-out-of-range:{orderIndex}"));
        if (string.IsNullOrWhiteSpace(childManifestName))
            throw new InvalidOperationException(ReasonEntry("child-manifest-name-empty"));
        if (string.IsNullOrWhiteSpace(childSchemaTag))
            throw new InvalidOperationException(ReasonEntry("child-schema-tag-empty"));
        if (string.IsNullOrWhiteSpace(childMasterHashBlake2b))
            throw new InvalidOperationException(ReasonEntry("child-master-hash-empty"));
        if (string.IsNullOrWhiteSpace(childSignatureHex))
            throw new InvalidOperationException(ReasonEntry("child-signature-empty"));

        var unsigned = new MasterSubstrateEntry(
            Schema: MasterSubstrateEntry.SchemaTag,
            OrderIndex: orderIndex,
            ChildManifestName: childManifestName,
            ChildSchemaTag: childSchemaTag,
            ChildMasterHashBlake2b: childMasterHashBlake2b,
            ChildSignatureHex: childSignatureHex,
            EntryHashBlake2b: "",
            SignatureHex: "");

        return SignEntry(unsigned, d, eExp, n);
    }

    public static bool VerifyEntry(MasterSubstrateEntry e, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (string.IsNullOrEmpty(e.EntryHashBlake2b)) return false;
        if (string.IsNullOrEmpty(e.SignatureHex))     return false;
        if (!string.Equals(e.Schema, MasterSubstrateEntry.SchemaTag, StringComparison.Ordinal))
            return false;

        var bytes = EntryCanonicalJson(e);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), e.EntryHashBlake2b,
                           StringComparison.OrdinalIgnoreCase))
            return false;

        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + e.SignatureHex,
                                 NumberStyles.HexNumber,
                                 CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    // ─── ledger mint / verify ──────────────────────────────────────

    public static MasterSubstrateLedger MintLedger(
        IReadOnlyList<MasterSubstrateEntry> entries,
        BigInteger d,
        BigInteger eExp,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(entries);
        if (entries.Count != MasterSubstrateLedger.ExpectedEntryCount)
            throw new InvalidOperationException(
                ReasonLedger($"entry-count-must-be-{MasterSubstrateLedger.ExpectedEntryCount}:{entries.Count}"));

        // Order pin: OrderIndex 1..N strict ascending, no gaps/dupes.
        for (var i = 0; i < entries.Count; i++)
        {
            var e = entries[i];
            if (e is null)
                throw new InvalidOperationException(ReasonLedger($"entry-{i + 1}-null"));
            if (e.OrderIndex != i + 1)
                throw new InvalidOperationException(
                    ReasonLedger($"entry-order-violation:slot={i + 1}:got={e.OrderIndex}"));
            if (!VerifyEntry(e, eExp, n))
                throw new InvalidOperationException(
                    ReasonLedger($"entry-{e.OrderIndex}-verify-failed"));
        }

        // Schema-tag uniqueness: no two entries may bind the same child schema.
        var distinctSchemas = entries.Select(e => e.ChildSchemaTag).Distinct(StringComparer.Ordinal).Count();
        if (distinctSchemas != entries.Count)
            throw new InvalidOperationException(ReasonLedger("duplicate-child-schema"));

        var unsigned = new MasterSubstrateLedger(
            Schema: MasterSubstrateLedger.SchemaTag,
            Entries: entries.ToArray(),
            EntryCount: entries.Count,
            MasterHashBlake2b: "",
            SignatureHex: "");

        return SignLedger(unsigned, d, eExp, n);
    }

    public static bool VerifyLedger(MasterSubstrateLedger ledger, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        if (string.IsNullOrEmpty(ledger.MasterHashBlake2b)) return false;
        if (string.IsNullOrEmpty(ledger.SignatureHex))      return false;
        if (!string.Equals(ledger.Schema, MasterSubstrateLedger.SchemaTag, StringComparison.Ordinal))
            return false;
        if (ledger.Entries is null) return false;
        if (ledger.Entries.Count != MasterSubstrateLedger.ExpectedEntryCount) return false;
        if (ledger.EntryCount != ledger.Entries.Count) return false;

        for (var i = 0; i < ledger.Entries.Count; i++)
        {
            var e = ledger.Entries[i];
            if (e is null) return false;
            if (e.OrderIndex != i + 1) return false;
            if (!VerifyEntry(e, eExp, n)) return false;
        }

        var distinctSchemas = ledger.Entries.Select(e => e.ChildSchemaTag).Distinct(StringComparer.Ordinal).Count();
        if (distinctSchemas != ledger.Entries.Count) return false;

        var bytes = LedgerCanonicalJson(ledger);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), ledger.MasterHashBlake2b,
                           StringComparison.OrdinalIgnoreCase))
            return false;

        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + ledger.SignatureHex,
                                 NumberStyles.HexNumber,
                                 CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    // ─── canonical-JSON + sign helpers ─────────────────────────────

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented        = false,
        PropertyNamingPolicy = null,
        DictionaryKeyPolicy  = null,
        NumberHandling       = JsonNumberHandling.Strict,
    };

    private static byte[] EntryCanonicalJson(MasterSubstrateEntry e)
    {
        var stripped = e with { EntryHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        JsonSerializer.Serialize(ms, stripped, JsonOpts);
        return ms.ToArray();
    }

    private static byte[] LedgerCanonicalJson(MasterSubstrateLedger l)
    {
        var stripped = l with { MasterHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        JsonSerializer.Serialize(ms, stripped, JsonOpts);
        return ms.ToArray();
    }

    private static MasterSubstrateEntry SignEntry(
        MasterSubstrateEntry unsigned, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = EntryCanonicalJson(unsigned);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return unsigned with
        {
            EntryHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex     = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    private static MasterSubstrateLedger SignLedger(
        MasterSubstrateLedger unsigned, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = LedgerCanonicalJson(unsigned);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return unsigned with
        {
            MasterHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex      = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static string ReasonEntry(string detail)  => $"{NsEntry}|{detail}";
    public static string ReasonLedger(string detail) => $"{NsLedger}|{detail}";
}
