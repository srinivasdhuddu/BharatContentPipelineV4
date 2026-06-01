// Bharat Cinema OS · Phase A sub-step A.3 · RenderHandoffReceipt signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Upc.V1.Dispatch;

public static class RenderHandoffReceiptSigner
{
    public const string Ns = "cinema.upc.handoff";

    public static RenderHandoffReceipt Assemble(
        string jobId,
        string producedAtUtcIso,
        string sourcePlanHashBlake2b,
        string dispatchPlanHashBlake2b,
        string bundleHashBlake2b,
        string videoArtifactHashBlake2b,
        string counterfactualHashBlake2b)
    {
        if (string.IsNullOrWhiteSpace(jobId))                throw new InvalidOperationException(Reason("job-id-empty"));
        if (string.IsNullOrWhiteSpace(producedAtUtcIso))     throw new InvalidOperationException(Reason("produced-utc-empty"));
        if (string.IsNullOrEmpty(sourcePlanHashBlake2b))     throw new InvalidOperationException(Reason("source-plan-hash-empty"));
        if (string.IsNullOrEmpty(dispatchPlanHashBlake2b))   throw new InvalidOperationException(Reason("dispatch-plan-hash-empty"));
        if (string.IsNullOrEmpty(bundleHashBlake2b))         throw new InvalidOperationException(Reason("bundle-hash-empty"));
        if (string.IsNullOrEmpty(videoArtifactHashBlake2b))  throw new InvalidOperationException(Reason("video-hash-empty"));
        if (string.IsNullOrEmpty(counterfactualHashBlake2b)) throw new InvalidOperationException(Reason("counterfactual-hash-empty"));

        return new RenderHandoffReceipt(
            Schema: RenderHandoffReceipt.SchemaTag,
            JobId: jobId,
            ProducedAtUtcIso: producedAtUtcIso,
            SourcePlanHashBlake2b: sourcePlanHashBlake2b,
            DispatchPlanHashBlake2b: dispatchPlanHashBlake2b,
            BundleHashBlake2b: bundleHashBlake2b,
            VideoArtifactHashBlake2b: videoArtifactHashBlake2b,
            CounterfactualHashBlake2b: counterfactualHashBlake2b,
            HandoffHashBlake2b: "",
            SignatureHex: "");
    }

    private static byte[] CanonicalJson(RenderHandoffReceipt r)
    {
        var stripped = r with { HandoffHashBlake2b = "", SignatureHex = "" };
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

    public static RenderHandoffReceipt Sign(RenderHandoffReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            HandoffHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(RenderHandoffReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.HandoffHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.HandoffHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
