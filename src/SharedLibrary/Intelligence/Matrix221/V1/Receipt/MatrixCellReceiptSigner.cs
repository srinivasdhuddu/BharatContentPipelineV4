// Bharat Cinema OS · E10.M3 — Matrix cell receipt signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Matrix221.V1.Cell;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Matrix221.V1.Receipt;

public static class MatrixCellReceiptSigner
{
    public const string Ns = "cinema.matrix.221.receipt";

    public static MatrixCellReceipt Assemble(MatrixCell cell, ReadOnlySpan<byte> outputBytes, bool selfCertPass, BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(cell);
        if (!MatrixCellSigner.Verify(cell, eExp, n)) throw new InvalidOperationException(Reason("cell-unsigned"));
        if (outputBytes.IsEmpty) throw new InvalidOperationException(Reason("output-bytes-empty"));
        if (!selfCertPass) throw new InvalidOperationException(Reason("self-cert-fail"));

        var outputHash = Blake2bHash.Hash(outputBytes.ToArray(), 32);
        var draft = new MatrixCellReceipt(
            Schema: MatrixCellReceipt.SchemaTag,
            CellHashBlake2b: cell.CellHashBlake2b,
            OutputBytesHashBlake2b: Convert.ToHexString(outputHash.Digest),
            SelfCertPass: true,
            ReceiptHashBlake2b: "",
            SignatureHex: "");
        return Sign(draft, d, n);
    }

    private static byte[] CanonicalJson(MatrixCellReceipt r)
    {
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

    private static MatrixCellReceipt Sign(MatrixCellReceipt r, BigInteger d, BigInteger n)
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

    public static bool Verify(MatrixCellReceipt r, BigInteger eExp, BigInteger n)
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
