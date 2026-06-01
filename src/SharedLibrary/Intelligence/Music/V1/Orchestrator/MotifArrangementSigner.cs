// Bharat Cinema OS · E7.M2 — Motif arrangement signer.
//
// Mirrors MotifIdentitySigner / AssetLedgerSigner / SelfCertReceiptSigner.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Music.V1.Orchestrator;

public static class MotifArrangementSigner
{
    public const string Ns = "cinema.music.real.orchestrator.sign";

    public static byte[] CanonicalJson(MotifArrangement arr)
    {
        ArgumentNullException.ThrowIfNull(arr);
        var stripped = arr with { ArrangementHashBlake2b = "", SignatureHex = "" };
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

    public static MotifArrangement Sign(MotifArrangement arr, BigInteger d, BigInteger e, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(arr);
        byte[] bytes = CanonicalJson(arr);
        var hash = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);

        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        string sigHex = sig.ToString("X", CultureInfo.InvariantCulture);

        return arr with { ArrangementHashBlake2b = hashHex, SignatureHex = sigHex };
    }

    public static bool Verify(MotifArrangement arr, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(arr);
        if (string.IsNullOrEmpty(arr.ArrangementHashBlake2b)) return false;
        if (string.IsNullOrEmpty(arr.SignatureHex)) return false;

        byte[] bytes = CanonicalJson(arr);
        var hash = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);
        if (!string.Equals(hashHex, arr.ArrangementHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;

        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + arr.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        var recovered = BigInteger.ModPow(sig, eExp, n);
        return recovered == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
