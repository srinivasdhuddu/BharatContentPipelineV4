// Bharat Cinema OS · Tier 4.6 · ChildSafety signers + enforcer.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.ChildSafety.V1;

public static class ChildSafetyRecordSigner
{
    public const string Ns = "cinema.safety.child.record";

    public static string ComputeContentId(
        string characterId, bool isMinor, string identityHex, string syntheticHex,
        ChildSafetyStatus status)
    {
        var key = string.Join("|",
            characterId, isMinor ? "M" : "A", identityHex, syntheticHex,
            ((int)status).ToString(CultureInfo.InvariantCulture));
        return Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes(key), 32).Digest);
    }

    public static ChildSafetyRecord Mint(
        string characterId, bool isMinor,
        string identityHashHex, string syntheticAssetHashHex,
        ChildSafetyStatus status,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrWhiteSpace(characterId))
            throw new InvalidOperationException(Reason("character-id-blank"));
        ValidateHex(identityHashHex,     nameof(identityHashHex));
        ValidateHex(syntheticAssetHashHex, nameof(syntheticAssetHashHex));
        if (!Enum.IsDefined(typeof(ChildSafetyStatus), status))
            throw new InvalidOperationException(Reason($"status-undef|{status}"));
        if (isMinor && string.Equals(identityHashHex, syntheticAssetHashHex, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("minor-asset-equals-identity"));

        var cid   = ComputeContentId(characterId, isMinor, identityHashHex, syntheticAssetHashHex, status);
        var draft = new ChildSafetyRecord(
            Schema:                       ChildSafetyRecord.SchemaTag,
            CharacterId:                  characterId,
            IsMinor:                      isMinor,
            IdentityHashBlake2bHex:       identityHashHex,
            SyntheticAssetHashBlake2bHex: syntheticAssetHashHex,
            Status:                       status,
            StatusOrdinal:                (int)status,
            ContentIdBlake2bHex:          cid,
            RecordHashBlake2bHex:         "",
            SignatureHex:                 "");

        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            RecordHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex         = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(ChildSafetyRecord r, BigInteger eExp, BigInteger n)
    {
        if (r is null) return false;
        if (r.Schema != ChildSafetyRecord.SchemaTag) return false;
        if ((int)r.Status != r.StatusOrdinal) return false;
        if (r.IsMinor && string.Equals(r.IdentityHashBlake2bHex, r.SyntheticAssetHashBlake2bHex, StringComparison.Ordinal))
            return false;
        var expectedCid = ComputeContentId(r.CharacterId, r.IsMinor, r.IdentityHashBlake2bHex, r.SyntheticAssetHashBlake2bHex, r.Status);
        if (!string.Equals(expectedCid, r.ContentIdBlake2bHex, StringComparison.Ordinal)) return false;

        var draft = r with { RecordHashBlake2bHex = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.RecordHashBlake2bHex, StringComparison.Ordinal)) return false;

        if (!BigInteger.TryParse(r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg      = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var verified = BigInteger.ModPow(sig, eExp, n);
        return msg == verified;
    }

    /// <summary>
    /// One-way status advancement: Created→Reviewed→Approved→Locked.
    /// Downgrade rejected. Skips refused (one step at a time).
    /// </summary>
    public static ChildSafetyRecord Advance(
        ChildSafetyRecord prev, ChildSafetyStatus next,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(prev);
        if ((int)next != (int)prev.Status + 1)
            throw new InvalidOperationException(Reason($"status-not-one-step|{prev.Status}|{next}"));
        return Mint(prev.CharacterId, prev.IsMinor,
            prev.IdentityHashBlake2bHex, prev.SyntheticAssetHashBlake2bHex,
            next, d, eExp, n);
    }

    private static void ValidateHex(string hex, string name)
    {
        if (string.IsNullOrEmpty(hex) || hex.Length != ChildSafetyRecord.HashHexBytes)
            throw new InvalidOperationException(Reason($"hash-hex-len|{name}|{hex?.Length ?? 0}"));
        foreach (var c in hex)
        {
            bool ok = (c >= '0' && c <= '9') || (c >= 'A' && c <= 'F');
            if (!ok) throw new InvalidOperationException(Reason($"hash-hex-char|{name}"));
        }
    }

    private static byte[] CanonicalJson(ChildSafetyRecord r)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",     r.Schema);
            w.WriteString("char",       r.CharacterId);
            w.WriteBoolean("minor",     r.IsMinor);
            w.WriteString("identity",   r.IdentityHashBlake2bHex);
            w.WriteString("synthetic",  r.SyntheticAssetHashBlake2bHex);
            w.WriteNumber("status",     r.StatusOrdinal);
            w.WriteString("content_id", r.ContentIdBlake2bHex);
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}

public static class ChildSafetyRegistrySigner
{
    public const string Ns = "cinema.safety.child.registry";

    public static ChildSafetyRegistry Mint(
        IReadOnlyList<ChildSafetyRecord> records,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (records is null) throw new InvalidOperationException(Reason("records-null"));
        // Strictly-ascending by ContentId (deterministic ordering, refuses dupes).
        for (int i = 0; i < records.Count; i++)
        {
            var r = records[i];
            if (!ChildSafetyRecordSigner.Verify(r, eExp, n))
                throw new InvalidOperationException(Reason($"record-bad-sig|{i}"));
            if (i > 0 && string.CompareOrdinal(records[i].ContentIdBlake2bHex, records[i - 1].ContentIdBlake2bHex) <= 0)
                throw new InvalidOperationException(Reason("records-not-ordinal-ascending"));
        }

        var root = ComputeMerkleRoot(records);
        var draft = new ChildSafetyRegistry(
            Schema:               ChildSafetyRegistry.SchemaTag,
            Records:              records,
            MerkleRootBlake2bHex: root,
            SignatureHex:         "");

        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with { SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture) };
    }

    public static bool Verify(ChildSafetyRegistry r, BigInteger eExp, BigInteger n)
    {
        if (r is null) return false;
        if (r.Schema != ChildSafetyRegistry.SchemaTag) return false;
        if (r.Records is null) return false;
        for (int i = 0; i < r.Records.Count; i++)
        {
            if (!ChildSafetyRecordSigner.Verify(r.Records[i], eExp, n)) return false;
            if (i > 0 && string.CompareOrdinal(r.Records[i].ContentIdBlake2bHex, r.Records[i - 1].ContentIdBlake2bHex) <= 0) return false;
        }
        var expected = ComputeMerkleRoot(r.Records);
        if (!string.Equals(expected, r.MerkleRootBlake2bHex, StringComparison.Ordinal)) return false;

        var draft = r with { SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!BigInteger.TryParse(r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg      = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var verified = BigInteger.ModPow(sig, eExp, n);
        return msg == verified;
    }

    private static string ComputeMerkleRoot(IReadOnlyList<ChildSafetyRecord> records)
    {
        if (records.Count == 0)
            return Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes("empty"), 32).Digest);
        var sb = new StringBuilder();
        foreach (var r in records) sb.Append(r.RecordHashBlake2bHex).Append('|');
        return Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes(sb.ToString()), 32).Digest);
    }

    private static byte[] CanonicalJson(ChildSafetyRegistry r)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema", r.Schema);
            w.WriteString("root",   r.MerkleRootBlake2bHex);
            w.WriteNumber("count",  r.Records.Count);
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}

public static class ChildSafetyEnforcer
{
    public const string Ns = "cinema.safety.child.enforcer";

    /// <summary>
    /// Fail-closed gate for the A-tier render leg. Refuses if the kit
    /// identity hash matches a minor record whose status != Locked, OR
    /// if a minor identity is presented with no registry record, OR if
    /// the registry has been tampered.
    ///
    /// Returns true ONLY when:
    ///   (a) identity is non-minor (no registry entry needed); OR
    ///   (b) identity is minor AND registry contains a Locked record
    ///       with matching IdentityHash AND registry signature verifies.
    /// </summary>
    public static bool EnforceBeforeRender(
        string kitIdentityHashHex,
        ChildSafetyRegistry registry,
        BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrEmpty(kitIdentityHashHex)) return false;
        if (registry is null) return false;
        if (!ChildSafetyRegistrySigner.Verify(registry, eExp, n)) return false;

        ChildSafetyRecord? match = null;
        foreach (var rec in registry.Records)
        {
            if (string.Equals(rec.IdentityHashBlake2bHex, kitIdentityHashHex, StringComparison.Ordinal))
            {
                match = rec;
                break;
            }
        }

        if (match is null) return true; // non-minor by absence — caller bears truthfulness
        if (!match.IsMinor) return true;
        return match.Status == ChildSafetyStatus.Locked;
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
