// Bharat Cinema OS · E48 — OperatorIntent signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Intent.V1;

public static class OperatorIntentSigner
{
    public const string Ns = "cinema.intent.operator";

    public static OperatorIntentReceipt Assemble(
        string intentId,
        string operatorId,
        string storyAxisTag,
        string nativityAxisTag,
        PerformanceModeTag performanceMode,
        string targetEmbodimentId,
        int targetDurationSeconds,
        int targetFramesPerSecond,
        string createdAtUtc)
    {
        if (string.IsNullOrWhiteSpace(intentId)) throw new InvalidOperationException(Reason("intent-id-empty"));
        if (string.IsNullOrWhiteSpace(operatorId)) throw new InvalidOperationException(Reason("operator-id-empty"));
        if (string.IsNullOrWhiteSpace(storyAxisTag)) throw new InvalidOperationException(Reason("story-axis-empty"));
        if (string.IsNullOrWhiteSpace(nativityAxisTag)) throw new InvalidOperationException(Reason("nativity-axis-empty"));
        if (performanceMode != PerformanceModeTag.Slideshow && performanceMode != PerformanceModeTag.RealPerformance)
            throw new InvalidOperationException(Reason("performance-mode-unknown"));
        if (string.IsNullOrWhiteSpace(targetEmbodimentId)) throw new InvalidOperationException(Reason("target-embodiment-empty"));
        if (targetDurationSeconds <= 0) throw new InvalidOperationException(Reason("target-duration-non-positive"));
        if (targetFramesPerSecond <= 0) throw new InvalidOperationException(Reason("target-fps-non-positive"));
        if (string.IsNullOrWhiteSpace(createdAtUtc)) throw new InvalidOperationException(Reason("created-at-empty"));
        if (!createdAtUtc.EndsWith("Z", StringComparison.Ordinal)) throw new InvalidOperationException(Reason("created-at-not-utc"));
        if (!DateTimeOffset.TryParse(createdAtUtc, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out _))
            throw new InvalidOperationException(Reason("created-at-unparseable"));

        return new OperatorIntentReceipt(
            Schema: OperatorIntentReceipt.SchemaTag,
            IntentId: intentId,
            OperatorId: operatorId,
            StoryAxisTag: storyAxisTag,
            NativityAxisTag: nativityAxisTag,
            PerformanceMode: performanceMode,
            TargetEmbodimentId: targetEmbodimentId,
            TargetDurationSeconds: targetDurationSeconds,
            TargetFramesPerSecond: targetFramesPerSecond,
            CreatedAtUtc: createdAtUtc,
            IntentHashBlake2b: "",
            SignatureHex: "");
    }

    private static byte[] CanonicalJson(OperatorIntentReceipt r)
    {
        var stripped = r with { IntentHashBlake2b = "", SignatureHex = "" };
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

    public static OperatorIntentReceipt Sign(OperatorIntentReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            IntentHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(OperatorIntentReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.IntentHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.IntentHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

/// <summary>
/// Engine-side admission gate. Engine refuses to begin work unless an
/// OperatorIntentReceipt verifies under the operator key. This is the
/// hard wire described in Master Plan v2 §11.3.
/// </summary>
public static class OperatorIntentAdmission
{
    public const string Ns = "cinema.intent.admission";

    /// <summary>
    /// Returns true iff the receipt is non-null, schema-tagged, and verifies.
    /// Caller must use the verdict to gate engine entry.
    /// </summary>
    public static bool Admit(OperatorIntentReceipt? receipt, BigInteger eExp, BigInteger n)
    {
        if (receipt is null) return false;
        if (!string.Equals(receipt.Schema, OperatorIntentReceipt.SchemaTag, StringComparison.Ordinal)) return false;
        return OperatorIntentSigner.Verify(receipt, eExp, n);
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
