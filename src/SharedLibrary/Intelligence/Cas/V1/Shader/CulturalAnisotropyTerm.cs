// Bharat Cinema OS · N13 sub-step N13.2 · CulturalAnisotropyTerm + signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Cas.V1.Shader;

public sealed record CulturalAnisotropyTerm(
    string Schema,
    string NativityLane,
    int    AnisotropyAlphaBp,
    int    AnisotropyBetaBp,
    int    RotationMilliDegrees,
    string TermHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.cas.term.v1";
}

public static class CulturalAnisotropyTermSigner
{
    public const string Ns = "cinema.cas.term";

    public static CulturalAnisotropyTerm Assemble(
        string nativityLane,
        int    anisotropyAlphaBp,
        int    anisotropyBetaBp,
        int    rotationMilliDegrees)
    {
        if (!CasNativityLanes.IsLane(nativityLane))
            throw new InvalidOperationException(Reason("nativity-lane-not-in-catalogue"));
        if (anisotropyAlphaBp < 0 || anisotropyAlphaBp > 10000)
            throw new InvalidOperationException(Reason("alpha-out-of-range"));
        if (anisotropyBetaBp  < 0 || anisotropyBetaBp  > 10000)
            throw new InvalidOperationException(Reason("beta-out-of-range"));
        if (rotationMilliDegrees < -360000 || rotationMilliDegrees > 360000)
            throw new InvalidOperationException(Reason("rotation-out-of-range"));

        return new CulturalAnisotropyTerm(
            Schema:               CulturalAnisotropyTerm.SchemaTag,
            NativityLane:         nativityLane,
            AnisotropyAlphaBp:    anisotropyAlphaBp,
            AnisotropyBetaBp:     anisotropyBetaBp,
            RotationMilliDegrees: rotationMilliDegrees,
            TermHashBlake2b:      "",
            SignatureHex:         "");
    }

    private static byte[] CanonicalJson(CulturalAnisotropyTerm t)
    {
        var stripped = t with { TermHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false, PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null, NumberHandling = JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    public static CulturalAnisotropyTerm Sign(CulturalAnisotropyTerm t, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(t);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return t with
        {
            TermHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex    = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(CulturalAnisotropyTerm t, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(t);
        if (string.IsNullOrEmpty(t.TermHashBlake2b)) return false;
        if (string.IsNullOrEmpty(t.SignatureHex))    return false;
        var bytes = CanonicalJson(t);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), t.TermHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + t.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
