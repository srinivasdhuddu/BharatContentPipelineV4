// Bharat Cinema OS · N2 sub-step N2.4 · EncodedMaster signer.
//
// NES pattern. Ns "cinema.render.master". Canonical JSON →
// Blake2b-256 → textbook RSA.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Render.V1.Rarg;

public static class RarMasterSigner
{
    public const string Ns = "cinema.render.master";

    public static EncodedMaster Assemble(
        string tier,
        int    width,
        int    height,
        int    frameRate,
        int    frameCount,
        string bpfIntermediateHashBlake2b,
        string filmId)
    {
        if (string.IsNullOrWhiteSpace(tier))
            throw new InvalidOperationException(Reason("tier-empty"));
        if (string.IsNullOrWhiteSpace(filmId))
            throw new InvalidOperationException(Reason("film-id-empty"));
        if (string.IsNullOrWhiteSpace(bpfIntermediateHashBlake2b))
            throw new InvalidOperationException(Reason("bpf-hash-empty"));
        if (width <= 0 || height <= 0 || frameRate <= 0 || frameCount <= 0)
            throw new InvalidOperationException(Reason("dimensions-non-positive"));

        return new EncodedMaster(
            Schema:                     EncodedMaster.SchemaTag,
            Tier:                       tier,
            Width:                      width,
            Height:                     height,
            FrameRate:                  frameRate,
            FrameCount:                 frameCount,
            BpfIntermediateHashBlake2b: bpfIntermediateHashBlake2b,
            FilmId:                     filmId,
            MasterHashBlake2b:          "",
            SignatureHex:               "");
    }

    private static byte[] CanonicalJson(EncodedMaster r)
    {
        var stripped = r with { MasterHashBlake2b = "", SignatureHex = "" };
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

    public static EncodedMaster Sign(EncodedMaster r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            MasterHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex      = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(EncodedMaster r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.MasterHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex))      return false;
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.MasterHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
