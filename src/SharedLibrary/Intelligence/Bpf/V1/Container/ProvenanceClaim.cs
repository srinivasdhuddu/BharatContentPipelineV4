// Bharat Cinema OS · N11 sub-step N11.3 · ProvenanceClaim + signer.
//
// Sealed provenance record carried inside BpfIntermediate. Mirrors
// the NES signer pattern.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Bpf.V1.Container;

public sealed record ProvenanceClaim(
    string Schema,
    string JobId,
    string StageId,
    string KernelTraceCsv,
    long   Seed,
    string ClaimHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.bpf.claim.v1";
}

public static class ProvenanceClaimSigner
{
    public const string Ns = "cinema.bpf.claim";

    public static ProvenanceClaim Assemble(
        string jobId,
        string stageId,
        string kernelTraceCsv,
        long   seed)
    {
        if (string.IsNullOrWhiteSpace(jobId))          throw new InvalidOperationException(Reason("job-id-empty"));
        if (string.IsNullOrWhiteSpace(stageId))        throw new InvalidOperationException(Reason("stage-id-empty"));
        if (string.IsNullOrWhiteSpace(kernelTraceCsv)) throw new InvalidOperationException(Reason("kernel-trace-csv-empty"));

        return new ProvenanceClaim(
            Schema:           ProvenanceClaim.SchemaTag,
            JobId:            jobId,
            StageId:          stageId,
            KernelTraceCsv:   kernelTraceCsv,
            Seed:             seed,
            ClaimHashBlake2b: "",
            SignatureHex:     "");
    }

    private static byte[] CanonicalJson(ProvenanceClaim c)
    {
        var stripped = c with { ClaimHashBlake2b = "", SignatureHex = "" };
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

    public static ProvenanceClaim Sign(ProvenanceClaim c, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(c);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return c with
        {
            ClaimHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex     = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(ProvenanceClaim c, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(c);
        if (string.IsNullOrEmpty(c.ClaimHashBlake2b)) return false;
        if (string.IsNullOrEmpty(c.SignatureHex))     return false;
        var bytes = CanonicalJson(c);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), c.ClaimHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + c.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
