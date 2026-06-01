// Bharat Cinema OS · N15 sub-step N15.1 · DwMerkleEntry + signer.
//
// Signed append-only Merkle-log entry. Charter Rule 13:
// `KernelName`, `KernelVersion`, `InputCanonicalHashBlake2b`,
// `OutputCanonicalHashBlake2b`, `LogicalTimestamp` — NO
// `pixel`/`frame`/`video` substrings.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Dw.V1.Log;

public sealed record DwMerkleEntry(
    string Schema,
    string KernelName,
    string KernelVersion,
    string InputCanonicalHashBlake2b,
    string OutputCanonicalHashBlake2b,
    long   Seed,
    long   LogicalTimestamp,
    string PrevEntryHashBlake2b,
    string EntryHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.dw.entry.v1";
}

public static class DwMerkleEntrySigner
{
    public const string Ns = "cinema.dw.entry";

    public static DwMerkleEntry Assemble(
        string kernelName,
        string kernelVersion,
        string inputCanonicalHashBlake2b,
        string outputCanonicalHashBlake2b,
        long   seed,
        long   logicalTimestamp,
        string prevEntryHashBlake2b)
    {
        if (string.IsNullOrWhiteSpace(kernelName))             throw new InvalidOperationException(Reason("kernel-name-empty"));
        if (string.IsNullOrWhiteSpace(kernelVersion))          throw new InvalidOperationException(Reason("kernel-version-empty"));
        if (string.IsNullOrEmpty(inputCanonicalHashBlake2b))   throw new InvalidOperationException(Reason("input-canonical-hash-empty"));
        if (string.IsNullOrEmpty(outputCanonicalHashBlake2b))  throw new InvalidOperationException(Reason("output-canonical-hash-empty"));
        if (string.IsNullOrEmpty(prevEntryHashBlake2b))        throw new InvalidOperationException(Reason("prev-entry-hash-empty"));
        if (logicalTimestamp < 0)                              throw new InvalidOperationException(Reason("logical-timestamp-negative"));

        return new DwMerkleEntry(
            Schema:                     DwMerkleEntry.SchemaTag,
            KernelName:                 kernelName,
            KernelVersion:              kernelVersion,
            InputCanonicalHashBlake2b:  inputCanonicalHashBlake2b,
            OutputCanonicalHashBlake2b: outputCanonicalHashBlake2b,
            Seed:                       seed,
            LogicalTimestamp:           logicalTimestamp,
            PrevEntryHashBlake2b:       prevEntryHashBlake2b,
            EntryHashBlake2b:           "",
            SignatureHex:               "");
    }

    public static byte[] ComputeEntryHashInput(DwMerkleEntry e)
    {
        using var ms = new MemoryStream();
        for (var i = 0; i < e.KernelName.Length; i++)                 ms.WriteByte((byte)e.KernelName[i]);
        ms.WriteByte(0x00);
        for (var i = 0; i < e.KernelVersion.Length; i++)              ms.WriteByte((byte)e.KernelVersion[i]);
        ms.WriteByte(0x00);
        for (var i = 0; i < e.InputCanonicalHashBlake2b.Length; i++)  ms.WriteByte((byte)e.InputCanonicalHashBlake2b[i]);
        ms.WriteByte(0x00);
        for (var i = 0; i < e.OutputCanonicalHashBlake2b.Length; i++) ms.WriteByte((byte)e.OutputCanonicalHashBlake2b[i]);
        ms.WriteByte(0x00);
        WriteBE8(ms, e.Seed);
        WriteBE8(ms, e.LogicalTimestamp);
        for (var i = 0; i < e.PrevEntryHashBlake2b.Length; i++)       ms.WriteByte((byte)e.PrevEntryHashBlake2b[i]);
        return ms.ToArray();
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

    private static byte[] CanonicalJson(DwMerkleEntry e)
    {
        var stripped = e with { EntryHashBlake2b = "", SignatureHex = "" };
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

    public static DwMerkleEntry Sign(DwMerkleEntry e, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var entryHash = Convert.ToHexString(Blake2bHash.Hash(ComputeEntryHashInput(e), 32).Digest);
        var withEntry = e with { EntryHashBlake2b = entryHash, SignatureHex = "" };
        var bytes     = CanonicalJson(withEntry);
        var hash      = Blake2bHash.Hash(bytes, 32);
        var msg       = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig       = RsaModularSign.Sign(msg, d, n);
        return withEntry with { SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture) };
    }

    public static bool Verify(DwMerkleEntry e, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (string.IsNullOrEmpty(e.EntryHashBlake2b)) return false;
        if (string.IsNullOrEmpty(e.SignatureHex))     return false;
        var entryHash = Convert.ToHexString(Blake2bHash.Hash(ComputeEntryHashInput(e), 32).Digest);
        if (!string.Equals(entryHash, e.EntryHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var bytes = CanonicalJson(e);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + e.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
