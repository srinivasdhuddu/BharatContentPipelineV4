// Bharat Cinema OS · Tier 4.9 · NoIllusion attestation + audit signers.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.NoIllusionAuditor.V1;

public static class NoIllusionAttestationSigner
{
    public const string Ns = "cinema.attest.noillusion.attestation";

    public static NoIllusionAttestation Mint(
        string characterId, long beatIndex,
        NoIllusionAttestationId attestationId,
        bool satisfied, string proofReason, string evidenceHashHex,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrWhiteSpace(characterId))
            throw new InvalidOperationException(Reason("character-id-blank"));
        if (beatIndex < 0)
            throw new InvalidOperationException(Reason($"beat-negative|{beatIndex}"));
        if (!Enum.IsDefined(typeof(NoIllusionAttestationId), attestationId))
            throw new InvalidOperationException(Reason($"attestation-undef|{attestationId}"));
        if (string.IsNullOrWhiteSpace(proofReason))
            throw new InvalidOperationException(Reason("proof-reason-blank"));
        if (!proofReason.StartsWith(Ns, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason($"proof-reason-missing-ns|{proofReason}"));
        if (string.IsNullOrEmpty(evidenceHashHex) || evidenceHashHex.Length != NoIllusionAttestation.HashHexBytes)
            throw new InvalidOperationException(Reason($"evidence-hex-len|{evidenceHashHex?.Length ?? 0}"));

        var key = string.Join("|", characterId, beatIndex.ToString(CultureInfo.InvariantCulture),
            ((int)attestationId).ToString(CultureInfo.InvariantCulture),
            satisfied ? "T" : "F", evidenceHashHex);
        var cid = Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes(key), 32).Digest);

        var draft = new NoIllusionAttestation(
            Schema:                    NoIllusionAttestation.SchemaTag,
            CharacterId:               characterId,
            BeatIndex:                 beatIndex,
            AttestationId:             attestationId,
            AttestationOrdinal:        (int)attestationId,
            Satisfied:                 satisfied,
            ProofReason:               proofReason,
            EvidenceHashBlake2bHex:    evidenceHashHex,
            ContentIdBlake2bHex:       cid,
            AttestationHashBlake2bHex: "",
            SignatureHex:              "");

        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            AttestationHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex              = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(NoIllusionAttestation a, BigInteger eExp, BigInteger n)
    {
        if (a is null) return false;
        if (a.Schema != NoIllusionAttestation.SchemaTag) return false;
        if ((int)a.AttestationId != a.AttestationOrdinal) return false;
        if (!a.ProofReason.StartsWith(Ns, StringComparison.Ordinal)) return false;

        var key = string.Join("|", a.CharacterId, a.BeatIndex.ToString(CultureInfo.InvariantCulture),
            ((int)a.AttestationId).ToString(CultureInfo.InvariantCulture),
            a.Satisfied ? "T" : "F", a.EvidenceHashBlake2bHex);
        var expectedCid = Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes(key), 32).Digest);
        if (!string.Equals(expectedCid, a.ContentIdBlake2bHex, StringComparison.Ordinal)) return false;

        var draft = a with { AttestationHashBlake2bHex = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), a.AttestationHashBlake2bHex, StringComparison.Ordinal)) return false;

        if (!BigInteger.TryParse(a.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg      = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var verified = BigInteger.ModPow(sig, eExp, n);
        return msg == verified;
    }

    private static byte[] CanonicalJson(NoIllusionAttestation a)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",   a.Schema);
            w.WriteString("char",     a.CharacterId);
            w.WriteNumber("beat",     a.BeatIndex);
            w.WriteNumber("id",       a.AttestationOrdinal);
            w.WriteBoolean("ok",      a.Satisfied);
            w.WriteString("reason",   a.ProofReason);
            w.WriteString("evidence", a.EvidenceHashBlake2bHex);
            w.WriteString("content_id", a.ContentIdBlake2bHex);
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}

public static class NoIllusionAuditor
{
    public const string Ns = "cinema.attest.noillusion.auditor";

    /// <summary>
    /// Refuses unless all 8 canonical attestations are present
    /// (ordinals 1..8, strictly ascending, no duplicates), each verifies
    /// under (e, n), and each shares the same (CharacterId, BeatIndex).
    /// AllSatisfied is the logical AND of every attestation's Satisfied
    /// flag — bundle is signed regardless, but downstream renderer
    /// MUST check AllSatisfied before proceeding.
    /// </summary>
    public static NoIllusionAuditBundle Audit(
        string characterId, long beatIndex,
        IReadOnlyList<NoIllusionAttestation> attestations,
        BigInteger d, BigInteger eExp, BigInteger n,
        BigInteger eForVerify)
    {
        if (string.IsNullOrWhiteSpace(characterId))
            throw new InvalidOperationException(Reason("character-id-blank"));
        if (beatIndex < 0)
            throw new InvalidOperationException(Reason("beat-negative"));
        if (attestations is null || attestations.Count != NoIllusionAuditBundle.RequiredAttestations)
            throw new InvalidOperationException(Reason($"attestation-count-not-8|{attestations?.Count ?? 0}"));

        for (int i = 0; i < attestations.Count; i++)
        {
            var a = attestations[i];
            if (a is null) throw new InvalidOperationException(Reason("attestation-null"));
            if (a.CharacterId != characterId)
                throw new InvalidOperationException(Reason($"character-mismatch|{a.CharacterId}|{characterId}"));
            if (a.BeatIndex != beatIndex)
                throw new InvalidOperationException(Reason($"beat-mismatch|{a.BeatIndex}|{beatIndex}"));
            if (a.AttestationOrdinal != i + 1)
                throw new InvalidOperationException(Reason($"ordinal-not-ascending|{a.AttestationOrdinal}|expected={i + 1}"));
            if (!NoIllusionAttestationSigner.Verify(a, eForVerify, n))
                throw new InvalidOperationException(Reason($"attestation-bad-sig|{a.AttestationOrdinal}"));
        }

        var allOk = attestations.All(a => a.Satisfied);

        var draft = new NoIllusionAuditBundle(
            Schema:              NoIllusionAuditBundle.SchemaTag,
            CharacterId:         characterId,
            BeatIndex:           beatIndex,
            Attestations:        attestations,
            AllSatisfied:        allOk,
            BundleHashBlake2bHex:"",
            SignatureHex:        "");
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            BundleHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex         = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(NoIllusionAuditBundle b, BigInteger eExp, BigInteger n)
    {
        if (b is null) return false;
        if (b.Schema != NoIllusionAuditBundle.SchemaTag) return false;
        if (b.Attestations is null || b.Attestations.Count != NoIllusionAuditBundle.RequiredAttestations) return false;
        for (int i = 0; i < b.Attestations.Count; i++)
        {
            var a = b.Attestations[i];
            if (a.CharacterId != b.CharacterId) return false;
            if (a.BeatIndex   != b.BeatIndex)   return false;
            if (a.AttestationOrdinal != i + 1)  return false;
            if (!NoIllusionAttestationSigner.Verify(a, eExp, n)) return false;
        }
        if (b.AllSatisfied != b.Attestations.All(a => a.Satisfied)) return false;

        var draft = b with { BundleHashBlake2bHex = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), b.BundleHashBlake2bHex, StringComparison.Ordinal)) return false;
        if (!BigInteger.TryParse(b.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg      = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var verified = BigInteger.ModPow(sig, eExp, n);
        return msg == verified;
    }

    private static byte[] CanonicalJson(NoIllusionAuditBundle b)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",     b.Schema);
            w.WriteString("char",       b.CharacterId);
            w.WriteNumber("beat",       b.BeatIndex);
            w.WriteBoolean("all_ok",    b.AllSatisfied);
            w.WriteStartArray("attestations");
            foreach (var a in b.Attestations)
            {
                w.WriteStartObject();
                w.WriteNumber("id",  a.AttestationOrdinal);
                w.WriteString("cid", a.ContentIdBlake2bHex);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
