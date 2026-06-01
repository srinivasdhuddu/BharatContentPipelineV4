// Bharat Cinema OS - Phase B substrate. Signer for CinemaOsRequest.
// Mirrors EnsEmotionalTensorSigner exactly: canonical JSON ->
// Blake2b-256 -> textbook RSA. Charter fixture triple
// (D=2753, E=17, N=3233). Reason-trace namespace: cinema.os.request.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.NoIllusion.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Cinema.V1;

public static class CinemaOsRequestSigner
{
    public const string Ns = "cinema.os.request";

    public static CinemaOsRequest Assemble(
        string jobId,
        StoryCategory story,
        NativityLane lane,
        OutputFormat format,
        DimensionalStyle dim,
        long seed,
        string utcIso)
    {
        if (string.IsNullOrWhiteSpace(jobId)) throw new InvalidOperationException(Reason("job-id-empty"));
        if (string.IsNullOrWhiteSpace(utcIso)) throw new InvalidOperationException(Reason("utc-empty"));
        if (!Enum.IsDefined(story)) throw new InvalidOperationException(Reason("story-undefined"));
        if (!Enum.IsDefined(lane)) throw new InvalidOperationException(Reason("lane-undefined"));
        if (!Enum.IsDefined(format)) throw new InvalidOperationException(Reason("format-undefined"));
        if (!Enum.IsDefined(dim)) throw new InvalidOperationException(Reason("dim-undefined"));

        var contract = format.DefaultContractTag();

        return new CinemaOsRequest(
            JobId: jobId,
            StoryCategory: story,
            NativityLane: lane,
            OutputFormat: format,
            DimensionalStyle: dim,
            ContractTag: contract,
            Seed: seed,
            UtcIso: utcIso,
            RequestHashBlake2b: "",
            SignatureHex: "");
    }

    private static byte[] CanonicalJson(CinemaOsRequest r)
    {
        var stripped = r with { RequestHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            NumberHandling = JsonNumberHandling.Strict,
            Converters = { new JsonStringEnumConverter() },
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    public static CinemaOsRequest Sign(CinemaOsRequest r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            RequestHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(CinemaOsRequest r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.RequestHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.RequestHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    /// <summary>
    /// Cross-stage payload carrier per the charter:
    /// JobId + StageId + Seed + KernelTraceId. Returned as a single
    /// pipe-delimited string for trace echoing.
    /// </summary>
    public static string TracePayload(CinemaOsRequest r, string stageId, string kernelTraceId)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrWhiteSpace(stageId)) throw new InvalidOperationException(Reason("stage-id-empty"));
        if (string.IsNullOrWhiteSpace(kernelTraceId)) throw new InvalidOperationException(Reason("kernel-trace-id-empty"));
        return string.Join('|', new[]
        {
            "job=" + r.JobId,
            "stage=" + stageId,
            "seed=" + r.Seed.ToString(CultureInfo.InvariantCulture),
            "kernel=" + kernelTraceId,
        });
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
