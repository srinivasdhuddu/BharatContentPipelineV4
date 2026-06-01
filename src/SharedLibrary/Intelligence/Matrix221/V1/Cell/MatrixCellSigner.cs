// Bharat Cinema OS · E10.M1 — Matrix cell signer.
// AXIS-FIX 2026-05-12: nativity replaces tier on the 17-lane axis.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Matrix221.V1.Cell;

public static class MatrixCellSigner
{
    public const string Ns = "cinema.matrix.221.cell";

    public static MatrixCell Assemble(string storyAxisTag, string nativityAxisTag, long seedMicro)
    {
        if (string.IsNullOrWhiteSpace(storyAxisTag)) throw new InvalidOperationException(Reason("story-axis-empty"));
        if (string.IsNullOrWhiteSpace(nativityAxisTag)) throw new InvalidOperationException(Reason("nativity-axis-empty"));
        if (seedMicro <= 0) throw new InvalidOperationException(Reason("seed-non-positive"));
        return new MatrixCell(MatrixCell.SchemaTag, storyAxisTag, nativityAxisTag, seedMicro, "", "");
    }

    public static byte[] CanonicalJson(MatrixCell c)
    {
        ArgumentNullException.ThrowIfNull(c);
        var stripped = c with { CellHashBlake2b = "", SignatureHex = "" };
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

    public static MatrixCell Sign(MatrixCell c, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(c);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return c with
        {
            CellHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(MatrixCell c, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(c);
        if (string.IsNullOrEmpty(c.CellHashBlake2b)) return false;
        if (string.IsNullOrEmpty(c.SignatureHex)) return false;
        var bytes = CanonicalJson(c);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), c.CellHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + c.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
