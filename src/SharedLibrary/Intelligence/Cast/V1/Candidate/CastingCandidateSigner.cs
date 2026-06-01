// Bharat Cinema OS · E19.K1 — Casting candidate signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Cast.V1.Candidate;

public static class CastingCandidateSigner
{
    public const string Ns = "cinema.cast.candidate";

    public static CastingCandidate Assemble(
        string candidateId,
        string morphologyTag,
        string voiceTag,
        string temperamentTag,
        long availabilityMicro)
    {
        if (string.IsNullOrWhiteSpace(candidateId)) throw new InvalidOperationException(Reason("candidate-id-empty"));
        if (string.IsNullOrWhiteSpace(morphologyTag)) throw new InvalidOperationException(Reason("morphology-tag-empty"));
        if (string.IsNullOrWhiteSpace(voiceTag)) throw new InvalidOperationException(Reason("voice-tag-empty"));
        if (string.IsNullOrWhiteSpace(temperamentTag)) throw new InvalidOperationException(Reason("temperament-tag-empty"));
        if (availabilityMicro < 0) throw new InvalidOperationException(Reason("availability-negative"));
        return new CastingCandidate(
            Schema: CastingCandidate.SchemaTag,
            CandidateId: candidateId,
            MorphologyTag: morphologyTag,
            VoiceTag: voiceTag,
            TemperamentTag: temperamentTag,
            AvailabilityMicro: availabilityMicro,
            CandidateHashBlake2b: "",
            SignatureHex: "");
    }

    public static byte[] CanonicalJson(CastingCandidate c)
    {
        ArgumentNullException.ThrowIfNull(c);
        var stripped = c with { CandidateHashBlake2b = "", SignatureHex = "" };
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

    public static CastingCandidate Sign(CastingCandidate c, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(c);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return c with
        {
            CandidateHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(CastingCandidate c, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(c);
        if (string.IsNullOrEmpty(c.CandidateHashBlake2b)) return false;
        if (string.IsNullOrEmpty(c.SignatureHex)) return false;
        var bytes = CanonicalJson(c);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), c.CandidateHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + c.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
