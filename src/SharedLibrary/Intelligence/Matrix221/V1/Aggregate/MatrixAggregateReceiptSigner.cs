// Bharat Cinema OS · E10.M5 — Matrix aggregate receipt signer.

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Matrix221.V1.Bundle;
using SharedLibrary.Intelligence.Matrix221.V1.Receipt;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Matrix221.V1.Aggregate;

public static class MatrixAggregateReceiptSigner
{
    public const string Ns = "cinema.matrix.221.aggregate";

    public static MatrixAggregateReceipt Assemble(
        MatrixSeedBundle bundle,
        ImmutableArray<MatrixCellReceipt> receipts,
        BigInteger d,
        BigInteger eExp,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        if (receipts.IsDefault) throw new InvalidOperationException(Reason("receipts-default"));
        if (receipts.Length == 0) throw new InvalidOperationException(Reason("receipts-empty"));
        if (receipts.Length != MatrixSeedBundle.RequiredCellCount) throw new InvalidOperationException(Reason("count-not-221"));
        foreach (var r in receipts)
        {
            if (!MatrixCellReceiptSigner.Verify(r, eExp, n)) throw new InvalidOperationException(Reason("receipt-unsigned"));
            if (!r.SelfCertPass) throw new InvalidOperationException(Reason("any-not-pass"));
        }
        if (!MatrixSeedBundleSigner.Verify(bundle, eExp, n)) throw new InvalidOperationException(Reason("bundle-unsigned"));

        var merkleHex = ComputeReceiptsMerkle(receipts);
        var draft = new MatrixAggregateReceipt(
            Schema: MatrixAggregateReceipt.SchemaTag,
            BundleHashBlake2b: bundle.BundleHashBlake2b,
            ReceiptsMerkleHashBlake2b: merkleHex,
            CellCount: receipts.Length,
            AllSelfCertPass: true,
            AggregateHashBlake2b: "",
            SignatureHex: "");
        return Sign(draft, d, n);
    }

    public static string ComputeReceiptsMerkle(ImmutableArray<MatrixCellReceipt> receipts)
    {
        var sb = new StringBuilder();
        for (var i = 0; i < receipts.Length; i++)
        {
            if (i > 0) sb.Append('|');
            sb.Append(receipts[i].ReceiptHashBlake2b);
        }
        var hash = Blake2bHash.Hash(Encoding.UTF8.GetBytes(sb.ToString()), 32);
        return Convert.ToHexString(hash.Digest);
    }

    private static byte[] CanonicalJson(MatrixAggregateReceipt a)
    {
        var stripped = a with { AggregateHashBlake2b = "", SignatureHex = "" };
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

    private static MatrixAggregateReceipt Sign(MatrixAggregateReceipt a, BigInteger d, BigInteger n)
    {
        var bytes = CanonicalJson(a);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return a with
        {
            AggregateHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(MatrixAggregateReceipt a, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(a);
        if (string.IsNullOrEmpty(a.AggregateHashBlake2b)) return false;
        if (string.IsNullOrEmpty(a.SignatureHex)) return false;
        var bytes = CanonicalJson(a);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), a.AggregateHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + a.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
