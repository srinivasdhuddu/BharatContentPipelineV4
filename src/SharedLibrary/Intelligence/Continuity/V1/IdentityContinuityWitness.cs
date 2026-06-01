// Bharat Cinema OS - Epic L4 - IdentityContinuityWitness.
//
// Pure-static. Two surfaces:
//
//   1. Snapshot(beatId, storyAxisTag, nativityAxisTag, identity)
//      Pure kernel. Derives VoiceDnaHashBlake2b and
//      AppearanceVectorHashBlake2b deterministically from a
//      CharacterIdentity from Cinematic3D.CharacterIdentityRegistry,
//      cross-bound to the (story, nativity) cell. Returns an
//      unsigned IdentityContinuityReceipt; caller signs via Sign.
//
//   2. Witness(a, b)
//      Pure kernel. Verifies two SIGNED continuity receipts and
//      asserts they describe the same character in the same
//      (story, nativity) cell. Emits a signed
//      IdentityContinuityWitnessReceipt with Pass=true iff
//      CharacterId, StoryAxisTag, NativityAxisTag, IdentityHash,
//      VoiceDnaHash, and AppearanceVectorHash all match across A
//      and B. First failing axis is named in FailedAxis + Reason.
//
// Reason-trace Ns = "cinema.identity.continuity".

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Cinematic3D;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Continuity.V1;

public static class IdentityContinuityWitness
{
    public const string Ns = "cinema.identity.continuity";

    /// <summary>
    /// Pure kernel - snapshot a character's three-axis identity for
    /// a single beat in a (story, nativity) cell. Caller signs the
    /// returned receipt via <see cref="SignReceipt"/>.
    /// </summary>
    public static IdentityContinuityReceipt Snapshot(
        string beatId,
        string storyAxisTag,
        string nativityAxisTag,
        CharacterIdentity identity)
    {
        ArgumentNullException.ThrowIfNull(identity);
        if (string.IsNullOrWhiteSpace(beatId))
            throw new InvalidOperationException(Reason("beat-id-empty"));
        if (string.IsNullOrWhiteSpace(storyAxisTag))
            throw new InvalidOperationException(Reason("story-axis-tag-empty"));
        if (string.IsNullOrWhiteSpace(nativityAxisTag))
            throw new InvalidOperationException(Reason("nativity-axis-tag-empty"));
        if (string.IsNullOrEmpty(identity.IdentityHash))
            throw new InvalidOperationException(Reason("identity-hash-empty"));
        if (identity.Features is null || identity.Features.Length == 0)
            throw new InvalidOperationException(Reason("appearance-features-empty"));

        // VoiceDNA = Blake2b("cinema.identity.voice|" + id + "|" + nativity).
        // Same (id, nativity) -> same VoiceDNA hash across beats.
        string voiceDnaHex = Convert.ToHexString(Blake2bHash.Hash(
            Encoding.UTF8.GetBytes($"cinema.identity.voice|{identity.Id}|{nativityAxisTag}"),
            32).Digest);

        // AppearanceVector = Blake2b(utf8(F0;F1;...;F7)) with invariant
        // round-trip ("R") format so byte-identity is guaranteed.
        var sb = new StringBuilder();
        for (int i = 0; i < identity.Features.Length; i++)
        {
            if (i > 0) sb.Append(';');
            sb.Append(identity.Features[i].ToString("R", CultureInfo.InvariantCulture));
        }
        string appearanceHex = Convert.ToHexString(Blake2bHash.Hash(
            Encoding.UTF8.GetBytes(sb.ToString()), 32).Digest);

        return new IdentityContinuityReceipt(
            Schema: IdentityContinuityReceipt.SchemaTag,
            BeatId: beatId,
            CharacterId: identity.Id,
            StoryAxisTag: storyAxisTag,
            NativityAxisTag: nativityAxisTag,
            Archetype: identity.Archetype,
            Outfit: identity.Outfit,
            IdentityHash: identity.IdentityHash,
            VoiceDnaHashBlake2b: voiceDnaHex,
            AppearanceVectorHashBlake2b: appearanceHex,
            ContinuityHashBlake2b: "",
            SignatureHex: "");
    }

    /// <summary>
    /// Witness two signed continuity receipts. Returns a signed
    /// witness receipt; the caller verifies via <see cref="VerifyWitness"/>.
    /// </summary>
    public static IdentityContinuityWitnessReceipt Witness(
        IdentityContinuityReceipt a,
        IdentityContinuityReceipt b,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        if (string.IsNullOrEmpty(a.ContinuityHashBlake2b) || string.IsNullOrEmpty(a.SignatureHex))
            throw new InvalidOperationException(Reason("receipt-a-unsigned"));
        if (string.IsNullOrEmpty(b.ContinuityHashBlake2b) || string.IsNullOrEmpty(b.SignatureHex))
            throw new InvalidOperationException(Reason("receipt-b-unsigned"));
        if (!VerifyReceipt(a, eExp, n))
            throw new InvalidOperationException(Reason("receipt-a-signature-invalid"));
        if (!VerifyReceipt(b, eExp, n))
            throw new InvalidOperationException(Reason("receipt-b-signature-invalid"));
        if (string.Equals(a.BeatId, b.BeatId, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason($"beat-ids-equal|beat={a.BeatId}"));

        (bool pass, string axis, string detail) = Compare(a, b);

        string reason = pass
            ? Ns + $"|continuous|character={a.CharacterId}|story={a.StoryAxisTag}|nativity={a.NativityAxisTag}|beat-a={a.BeatId}|beat-b={b.BeatId}"
            : Ns + $"|broken|axis={axis}|detail={detail}|beat-a={a.BeatId}|beat-b={b.BeatId}";

        var draft = new IdentityContinuityWitnessReceipt(
            Schema: IdentityContinuityWitnessReceipt.SchemaTag,
            CharacterId: a.CharacterId,
            StoryAxisTag: a.StoryAxisTag,
            NativityAxisTag: a.NativityAxisTag,
            BeatIdA: a.BeatId,
            BeatIdB: b.BeatId,
            SourceReceiptAHashBlake2b: a.ContinuityHashBlake2b,
            SourceReceiptBHashBlake2b: b.ContinuityHashBlake2b,
            Pass: pass,
            FailedAxis: pass ? IdentityContinuityWitnessReceipt.AxisNone : axis,
            Reason: reason,
            WitnessHashBlake2b: "",
            SignatureHex: "");

        return SignWitness(draft, d, eExp, n);
    }

    private static (bool pass, string axis, string detail) Compare(
        IdentityContinuityReceipt a, IdentityContinuityReceipt b)
    {
        // Declaration order matters for FailedAxis - walk
        // identifying axes first, then per-axis hashes.
        if (!string.Equals(a.CharacterId, b.CharacterId, StringComparison.Ordinal))
            return (false, IdentityContinuityWitnessReceipt.AxisCharacterId,
                    $"a={a.CharacterId}|b={b.CharacterId}");
        if (!string.Equals(a.StoryAxisTag, b.StoryAxisTag, StringComparison.Ordinal))
            return (false, IdentityContinuityWitnessReceipt.AxisStoryTag,
                    $"a={a.StoryAxisTag}|b={b.StoryAxisTag}");
        if (!string.Equals(a.NativityAxisTag, b.NativityAxisTag, StringComparison.Ordinal))
            return (false, IdentityContinuityWitnessReceipt.AxisNativityTag,
                    $"a={a.NativityAxisTag}|b={b.NativityAxisTag}");
        if (!string.Equals(a.IdentityHash, b.IdentityHash, StringComparison.OrdinalIgnoreCase))
            return (false, IdentityContinuityWitnessReceipt.AxisIdentityHash,
                    $"a={a.IdentityHash[..Math.Min(16, a.IdentityHash.Length)]}|b={b.IdentityHash[..Math.Min(16, b.IdentityHash.Length)]}");
        if (!string.Equals(a.VoiceDnaHashBlake2b, b.VoiceDnaHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return (false, IdentityContinuityWitnessReceipt.AxisVoiceDna,
                    $"a={a.VoiceDnaHashBlake2b[..Math.Min(16, a.VoiceDnaHashBlake2b.Length)]}|b={b.VoiceDnaHashBlake2b[..Math.Min(16, b.VoiceDnaHashBlake2b.Length)]}");
        if (!string.Equals(a.AppearanceVectorHashBlake2b, b.AppearanceVectorHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return (false, IdentityContinuityWitnessReceipt.AxisAppearance,
                    $"a={a.AppearanceVectorHashBlake2b[..Math.Min(16, a.AppearanceVectorHashBlake2b.Length)]}|b={b.AppearanceVectorHashBlake2b[..Math.Min(16, b.AppearanceVectorHashBlake2b.Length)]}");
        return (true, IdentityContinuityWitnessReceipt.AxisNone, "");
    }

    // ---- canonical JSON + sign/verify (mirrors L2/L3 kernel) ----

    private static byte[] CanonicalJsonReceipt(IdentityContinuityReceipt r)
    {
        var stripped = r with { ContinuityHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            NumberHandling = JsonNumberHandling.Strict,
            Converters = { new JsonStringEnumConverter() },
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    private static byte[] CanonicalJsonWitness(IdentityContinuityWitnessReceipt r)
    {
        var stripped = r with { WitnessHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            NumberHandling = JsonNumberHandling.Strict,
            Converters = { new JsonStringEnumConverter() },
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    public static IdentityContinuityReceipt SignReceipt(
        IdentityContinuityReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJsonReceipt(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            ContinuityHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool VerifyReceipt(IdentityContinuityReceipt r, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrEmpty(r.ContinuityHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex))
            return false;
        var bytes = CanonicalJsonReceipt(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ContinuityHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse(r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static IdentityContinuityWitnessReceipt SignWitness(
        IdentityContinuityWitnessReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJsonWitness(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            WitnessHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool VerifyWitness(IdentityContinuityWitnessReceipt r, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrEmpty(r.WitnessHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex))
            return false;
        var bytes = CanonicalJsonWitness(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.WitnessHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse(r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    private static string Reason(string detail) => Ns + "|" + detail;
}
