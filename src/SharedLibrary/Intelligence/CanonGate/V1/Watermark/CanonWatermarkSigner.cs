// Bharat Cinema OS · E20.G3 — Canon watermark signer.

using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.CanonGate.V1.Watermark;

public static class CanonWatermarkSigner
{
    public const string Ns = "cinema.gate.canon.watermark";

    public static byte[] Compute(byte[] outputBytes, string jobId, long seed)
    {
        if (outputBytes is null || outputBytes.Length == 0) throw new InvalidOperationException(Reason("output-bytes-empty"));
        if (string.IsNullOrWhiteSpace(jobId)) throw new InvalidOperationException(Reason("job-id-empty"));
        if (seed < 0) throw new InvalidOperationException(Reason("seed-negative"));
        var jobBytes = Encoding.UTF8.GetBytes(jobId);
        var seedBytes = Encoding.UTF8.GetBytes(seed.ToString(CultureInfo.InvariantCulture));
        var combined = outputBytes.Concat(jobBytes).Concat(seedBytes).ToArray();
        return Blake2bHash.Hash(combined, 32).Digest;
    }

    public static WatermarkReceipt Assemble(byte[] outputBytes, string jobId, long seed)
    {
        if (outputBytes is null || outputBytes.Length == 0) throw new InvalidOperationException(Reason("output-bytes-empty"));
        if (string.IsNullOrWhiteSpace(jobId)) throw new InvalidOperationException(Reason("job-id-empty"));
        if (seed < 0) throw new InvalidOperationException(Reason("seed-negative"));
        var outputHash = Convert.ToHexString(Blake2bHash.Hash(outputBytes, 32).Digest);
        var watermark = Convert.ToHexString(Compute(outputBytes, jobId, seed));
        return new WatermarkReceipt(
            Schema: WatermarkReceipt.SchemaTag,
            OutputHashBlake2b: outputHash,
            JobId: jobId,
            Seed: seed,
            WatermarkHashBlake2b: watermark,
            ReceiptHashBlake2b: "",
            SignatureHex: "");
    }

    public static byte[] CanonicalJson(WatermarkReceipt r)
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
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    public static WatermarkReceipt Sign(WatermarkReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            ReceiptHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(WatermarkReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.ReceiptHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ReceiptHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
