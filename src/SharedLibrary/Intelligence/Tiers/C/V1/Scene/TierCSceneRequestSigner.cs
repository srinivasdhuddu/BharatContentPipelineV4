// Bharat Cinema OS Â· E3.C1 â€” Tier C scene request signer.
//
// Pure-static. Mirrors TierBDepthRequestSigner. Charter triple.
// Ns `cinema.tier.c.real.scene.request.sign` echoed in reasons.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Tiers.C.V1.Scene;

public static class TierCSceneRequestSigner
{
    public const string Ns = "cinema.tier.c.real.scene.request.sign";

    public static byte[] CanonicalJson(TierCSceneRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var stripped = request with { RequestHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            NumberHandling = JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var writer = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false, SkipValidation = false }))
        {
            JsonSerializer.Serialize(writer, stripped, opts);
        }
        return ms.ToArray();
    }

    public static TierCSceneRequest Sign(TierCSceneRequest request, BigInteger d, BigInteger e, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(request);
        byte[] bytes = CanonicalJson(request);
        var hash = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        string sigHex = sig.ToString("X", CultureInfo.InvariantCulture);
        return request with { RequestHashBlake2b = hashHex, SignatureHex = sigHex };
    }

    public static bool Verify(TierCSceneRequest request, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrEmpty(request.RequestHashBlake2b)) return false;
        if (string.IsNullOrEmpty(request.SignatureHex)) return false;

        byte[] bytes = CanonicalJson(request);
        var hash = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);
        if (!string.Equals(hashHex, request.RequestHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;

        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + request.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        var recovered = BigInteger.ModPow(sig, eExp, n);
        return recovered == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
