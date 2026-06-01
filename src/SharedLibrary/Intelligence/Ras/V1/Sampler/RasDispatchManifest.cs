// Bharat Cinema OS · N12 sub-step N12.3 · RasDispatchManifest + signer.
//
// Charter Rule 13: NO `pixel`/`frame`/`video` substring on signed
// properties. Uses Sample*/Grid*/Width/Height only.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Ras.V1.Sampler;

public sealed record RasDispatchManifest(
    string Schema,
    string ShotRef,
    string MapHashBlake2b,
    long   Seed,
    int    Width,
    int    Height,
    int    TotalBudgetSamples,
    int    AttentionPeakX,
    int    AttentionPeakY,
    string ReasonTraceCsv,
    string DispatchHashBlake2b,
    string BundleHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.ras.dispatch.v1";
}

public static class RasDispatchManifestSigner
{
    public const string Ns = "cinema.ras.dispatch";

    public static RasDispatchManifest Assemble(
        string shotRef,
        string mapHashBlake2b,
        long   seed,
        int    width,
        int    height,
        int    totalBudgetSamples,
        int    attentionPeakX,
        int    attentionPeakY,
        string reasonTraceCsv,
        string dispatchHashBlake2b)
    {
        if (string.IsNullOrWhiteSpace(shotRef))               throw new InvalidOperationException(Reason("shot-ref-empty"));
        if (string.IsNullOrEmpty(mapHashBlake2b))             throw new InvalidOperationException(Reason("map-hash-empty"));
        if (width  <= 0)                                      throw new InvalidOperationException(Reason("width-non-positive"));
        if (height <= 0)                                      throw new InvalidOperationException(Reason("height-non-positive"));
        if (totalBudgetSamples <= 0)                          throw new InvalidOperationException(Reason("total-budget-non-positive"));
        if (string.IsNullOrEmpty(reasonTraceCsv))             throw new InvalidOperationException(Reason("reason-trace-csv-empty"));
        if (string.IsNullOrEmpty(dispatchHashBlake2b))        throw new InvalidOperationException(Reason("dispatch-hash-empty"));

        return new RasDispatchManifest(
            Schema:              RasDispatchManifest.SchemaTag,
            ShotRef:             shotRef,
            MapHashBlake2b:      mapHashBlake2b,
            Seed:                seed,
            Width:               width,
            Height:              height,
            TotalBudgetSamples:  totalBudgetSamples,
            AttentionPeakX:      attentionPeakX,
            AttentionPeakY:      attentionPeakY,
            ReasonTraceCsv:      reasonTraceCsv,
            DispatchHashBlake2b: dispatchHashBlake2b,
            BundleHashBlake2b:   "",
            SignatureHex:        "");
    }

    public static byte[] ComputeBundleHashInput(RasDispatchManifest m)
    {
        using var ms = new MemoryStream();
        for (var i = 0; i < m.MapHashBlake2b.Length; i++)      ms.WriteByte((byte)m.MapHashBlake2b[i]);
        ms.WriteByte(0x00);
        for (var i = 0; i < m.DispatchHashBlake2b.Length; i++) ms.WriteByte((byte)m.DispatchHashBlake2b[i]);
        ms.WriteByte(0x00);
        for (var i = 0; i < m.ShotRef.Length; i++)             ms.WriteByte((byte)m.ShotRef[i]);
        ms.WriteByte(0x00);
        WriteBE8(ms, m.Seed);
        WriteBE4(ms, m.TotalBudgetSamples);
        WriteBE4(ms, m.Width);
        WriteBE4(ms, m.Height);
        return ms.ToArray();
    }

    private static void WriteBE4(MemoryStream ms, int v)
    {
        ms.WriteByte((byte)((v >> 24) & 0xFF));
        ms.WriteByte((byte)((v >> 16) & 0xFF));
        ms.WriteByte((byte)((v >>  8) & 0xFF));
        ms.WriteByte((byte)( v        & 0xFF));
    }

    private static void WriteBE8(MemoryStream ms, long v)
    {
        ms.WriteByte((byte)((v >> 56) & 0xFF));
        ms.WriteByte((byte)((v >> 48) & 0xFF));
        ms.WriteByte((byte)((v >> 40) & 0xFF));
        ms.WriteByte((byte)((v >> 32) & 0xFF));
        ms.WriteByte((byte)((v >> 24) & 0xFF));
        ms.WriteByte((byte)((v >> 16) & 0xFF));
        ms.WriteByte((byte)((v >>  8) & 0xFF));
        ms.WriteByte((byte)( v        & 0xFF));
    }

    private static byte[] CanonicalJson(RasDispatchManifest m)
    {
        var stripped = m with { BundleHashBlake2b = "", SignatureHex = "" };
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

    public static RasDispatchManifest Sign(RasDispatchManifest m, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bundleInput = ComputeBundleHashInput(m);
        var bundleHash  = Blake2bHash.Hash(bundleInput, 32);
        var withBundle  = m with
        {
            BundleHashBlake2b = Convert.ToHexString(bundleHash.Digest),
            SignatureHex      = "",
        };
        var bytes = CanonicalJson(withBundle);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return withBundle with { SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture) };
    }

    public static bool Verify(RasDispatchManifest m, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(m);
        if (string.IsNullOrEmpty(m.BundleHashBlake2b)) return false;
        if (string.IsNullOrEmpty(m.SignatureHex))      return false;
        var bundleInput = ComputeBundleHashInput(m);
        var bundleHash  = Blake2bHash.Hash(bundleInput, 32);
        if (!string.Equals(Convert.ToHexString(bundleHash.Digest), m.BundleHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var bytes = CanonicalJson(m);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + m.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
