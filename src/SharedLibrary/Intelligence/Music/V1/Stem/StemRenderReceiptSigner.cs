// Bharat Cinema OS · E7.M3 — Stem render receipt signer.
//
// Mirrors MotifArrangementSigner / MotifIdentitySigner /
// AssetLedgerSigner / SelfCertReceiptSigner exactly.

using System;
using System.Buffers;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Music.V1.Stem;

public static class StemRenderReceiptSigner
{
    public const string Ns = "cinema.music.real.stem.sign";

    public static byte[] CanonicalJson(StemRenderReceipt r)
    {
        ArgumentNullException.ThrowIfNull(r);
        var stripped = r with { ReceiptHashBlake2b = "", SignatureHex = "" };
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

    public static StemRenderReceipt Sign(StemRenderReceipt r, BigInteger d, BigInteger e, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        byte[] bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);

        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        string sigHex = sig.ToString("X", CultureInfo.InvariantCulture);

        return r with { ReceiptHashBlake2b = hashHex, SignatureHex = sigHex };
    }

    public static bool Verify(StemRenderReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.ReceiptHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;

        byte[] bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);
        if (!string.Equals(hashHex, r.ReceiptHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;

        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        var recovered = BigInteger.ModPow(sig, eExp, n);
        return recovered == expectedMsg;
    }

    /// <summary>
    /// Helper: assemble a fresh (unsigned) receipt from a set of rendered
    /// stem buffers + the source arrangement. Caller signs via
    /// <see cref="Sign"/>.
    /// </summary>
    public static StemRenderReceipt Assemble(
        Orchestrator.MotifArrangement arrangement,
        ImmutableArray<StemBuffer> buffers)
    {
        ArgumentNullException.ThrowIfNull(arrangement);
        if (buffers.IsDefault) throw new ArgumentNullException(nameof(buffers));

        int rate = 0;
        var entries = ImmutableArray.CreateBuilder<StemEntry>(buffers.Length);
        foreach (var b in buffers)
        {
            ArgumentNullException.ThrowIfNull(b);
            if (rate == 0) rate = b.SampleRateHz;
            byte[] raw = new byte[b.Samples16.Length * 2];
            for (int i = 0; i < b.Samples16.Length; i++)
            {
                short s = b.Samples16[i];
                raw[i * 2] = (byte)(s & 0xFF);
                raw[i * 2 + 1] = (byte)((s >> 8) & 0xFF);
            }
            var h = Blake2bHash.Hash(raw, 32);
            entries.Add(new StemEntry(
                StemTag: b.StemTag,
                SampleCount: b.Samples16.Length,
                SampleRateHz: b.SampleRateHz,
                StemHashBlake2b: Convert.ToHexString(h.Digest)));
        }

        return new StemRenderReceipt(
            Schema: StemRenderReceipt.SchemaTag,
            MotifId: arrangement.MotifId,
            ArrangementHashBlake2b: arrangement.ArrangementHashBlake2b,
            SampleRateHz: rate,
            Stems: entries.ToImmutable(),
            ReceiptHashBlake2b: "",
            SignatureHex: "");
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
