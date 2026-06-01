// Bharat Cinema OS · N15 sub-step N15.2 · DwDriftRefusal + signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Dw.V1.Log;

public sealed record DwDriftRefusal(
    string Schema,
    string KernelName,
    string ExpectedOutputCanonicalHashBlake2b,
    string ObservedOutputCanonicalHashBlake2b,
    long   LogicalTimestamp,
    string RecordHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.dw.drift.v1";
}

public static class DwDriftRefusalSigner
{
    public const string Ns = "cinema.dw.drift";

    public static DwDriftRefusal Assemble(
        string kernelName,
        string expectedOutputCanonicalHashBlake2b,
        string observedOutputCanonicalHashBlake2b,
        long   logicalTimestamp)
    {
        if (string.IsNullOrWhiteSpace(kernelName))                         throw new InvalidOperationException(Reason("kernel-name-empty"));
        if (string.IsNullOrEmpty(expectedOutputCanonicalHashBlake2b))      throw new InvalidOperationException(Reason("expected-output-hash-empty"));
        if (string.IsNullOrEmpty(observedOutputCanonicalHashBlake2b))      throw new InvalidOperationException(Reason("observed-output-hash-empty"));
        if (logicalTimestamp < 0)                                          throw new InvalidOperationException(Reason("logical-timestamp-negative"));
        return new DwDriftRefusal(
            Schema:                             DwDriftRefusal.SchemaTag,
            KernelName:                         kernelName,
            ExpectedOutputCanonicalHashBlake2b: expectedOutputCanonicalHashBlake2b,
            ObservedOutputCanonicalHashBlake2b: observedOutputCanonicalHashBlake2b,
            LogicalTimestamp:                   logicalTimestamp,
            RecordHashBlake2b:                  "",
            SignatureHex:                       "");
    }

    private static byte[] CanonicalJson(DwDriftRefusal r)
    {
        var stripped = r with { RecordHashBlake2b = "", SignatureHex = "" };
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

    public static DwDriftRefusal Sign(DwDriftRefusal r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            RecordHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex      = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(DwDriftRefusal r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.RecordHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex))      return false;
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.RecordHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
