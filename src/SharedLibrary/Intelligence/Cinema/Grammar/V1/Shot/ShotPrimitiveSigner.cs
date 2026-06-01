// Bharat Cinema OS · E18.G1 — Shot primitive signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Cinema.Grammar.V1.Shot;

public static class ShotPrimitiveSigner
{
    public const string Ns = "cinema.cinema.grammar.shot";

    public static ShotPrimitive Assemble(string shotId, string framingTag, long lensMmMicro, string movementTag, long durationMicro)
    {
        if (string.IsNullOrWhiteSpace(shotId)) throw new InvalidOperationException(Reason("shot-id-empty"));
        if (string.IsNullOrWhiteSpace(framingTag)) throw new InvalidOperationException(Reason("framing-tag-empty"));
        if (lensMmMicro <= 0) throw new InvalidOperationException(Reason("lens-mm-non-positive"));
        if (string.IsNullOrWhiteSpace(movementTag)) throw new InvalidOperationException(Reason("movement-tag-empty"));
        if (durationMicro <= 0) throw new InvalidOperationException(Reason("duration-non-positive"));
        return new ShotPrimitive(
            Schema: ShotPrimitive.SchemaTag,
            ShotId: shotId,
            FramingTag: framingTag,
            LensMmMicro: lensMmMicro,
            MovementTag: movementTag,
            DurationMicro: durationMicro,
            ShotHashBlake2b: "",
            SignatureHex: "");
    }

    public static byte[] CanonicalJson(ShotPrimitive s)
    {
        ArgumentNullException.ThrowIfNull(s);
        var stripped = s with { ShotHashBlake2b = "", SignatureHex = "" };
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

    public static ShotPrimitive Sign(ShotPrimitive s, BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(s);
        var bytes = CanonicalJson(s);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return s with
        {
            ShotHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(ShotPrimitive s, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(s);
        if (string.IsNullOrEmpty(s.ShotHashBlake2b)) return false;
        if (string.IsNullOrEmpty(s.SignatureHex)) return false;
        var bytes = CanonicalJson(s);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), s.ShotHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + s.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
