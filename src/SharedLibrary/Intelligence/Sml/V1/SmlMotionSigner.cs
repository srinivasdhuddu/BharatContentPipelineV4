// Bharat Cinema OS · E42 — SML signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Sml.V1;

public static class SmlMotionSigner
{
    public const string Ns = "cinema.sml.motion";

    /// <summary>
    /// Archetype-driven motion-symbolism:
    ///   Hero    : angular=0.1, circular=0.9, continuity=0.9, interruption=0.1
    ///   Villain : angular=0.9, circular=0.1, continuity=0.2, interruption=0.9
    ///   Neutral : 0.5 / 0.5 / 0.5 / 0.5
    /// </summary>
    public static SmlMotionReceipt Assemble(string shotId, string embodimentId, ArchetypeKind archetype)
    {
        if (string.IsNullOrWhiteSpace(shotId)) throw new InvalidOperationException(Reason("shot-id-empty"));
        if (string.IsNullOrWhiteSpace(embodimentId)) throw new InvalidOperationException(Reason("embodiment-id-empty"));

        double angular, circular, continuity, interruption;
        switch (archetype)
        {
            case ArchetypeKind.Hero:
                angular = 0.1; circular = 0.9; continuity = 0.9; interruption = 0.1; break;
            case ArchetypeKind.Villain:
                angular = 0.9; circular = 0.1; continuity = 0.2; interruption = 0.9; break;
            case ArchetypeKind.Neutral:
                angular = 0.5; circular = 0.5; continuity = 0.5; interruption = 0.5; break;
            default:
                throw new InvalidOperationException(Reason("archetype-unknown"));
        }

        return new SmlMotionReceipt(
            Schema: SmlMotionReceipt.SchemaTag,
            ShotId: shotId,
            EmbodimentId: embodimentId,
            Archetype: archetype,
            AngularPathBias: angular,
            CircularPathBias: circular,
            RhythmContinuity: continuity,
            InterruptionFrequency: interruption,
            MotionHashBlake2b: "",
            SignatureHex: "");
    }

    private static byte[] CanonicalJson(SmlMotionReceipt r)
    {
        var stripped = r with { MotionHashBlake2b = "", SignatureHex = "" };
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

    public static SmlMotionReceipt Sign(SmlMotionReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            MotionHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(SmlMotionReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.MotionHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.MotionHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
