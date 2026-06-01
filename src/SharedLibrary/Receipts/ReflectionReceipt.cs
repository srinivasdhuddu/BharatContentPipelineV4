// RCOS-L5.5 (KAN-366) — Reflective Cinema Intelligence receipt.
//
// Emitted once per pre-render reflection run. Carries the full 4-axis
// scored report plus the gate verdict. Signed with the charter triple
// (D=2753, E=17, N=3233 for fixtures) mirroring StageOutcomeReceiptSigner
// and CompilerPerformanceReceiptSigner exactly.
//
// Schema: cinema.rcos.reflection.v1

using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Narrative.Reflection;
using SharedLibrary.Slideshow;

namespace SharedLibrary.Receipts;

public sealed record ReflectionAxisFinding(
    string Axis,
    int    Score,
    int    MaxScore,
    string Severity,
    string Reason);

public sealed record ReflectionReceipt(
    string Schema,
    string JobId,
    string PlanId,
    string SceneId,
    long   Seed,
    int    TotalScore,
    int    Threshold,
    string Verdict,
    bool   RenderAllowed,
    string ReflectedAtUtcIso,
    long   DurationMs,
    IReadOnlyList<ReflectionAxisFinding> Findings,
    string ContentHashBlake2b,
    string SignatureHex);

public static class ReflectionReceiptSigner
{
    private const string Ns = "cinema.rcos.reflection.sign";
    public const string Schema = "cinema.rcos.reflection.v1";

    public static ReflectionReceipt From(
        ReflectionReport report,
        string reflectedAtUtcIso,
        long durationMs)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentException.ThrowIfNullOrWhiteSpace(reflectedAtUtcIso);
        var findings = new List<ReflectionAxisFinding>(report.Findings.Count);
        foreach (var f in report.Findings)
        {
            findings.Add(new ReflectionAxisFinding(
                Axis: f.Axis,
                Score: f.Score,
                MaxScore: f.MaxScore,
                Severity: f.Severity,
                Reason: f.Reason));
        }
        return new ReflectionReceipt(
            Schema: Schema,
            JobId: report.JobId,
            PlanId: report.PlanId,
            SceneId: report.SceneId,
            Seed: report.Seed,
            TotalScore: report.TotalScore,
            Threshold: report.Threshold,
            Verdict: report.Verdict,
            RenderAllowed: report.RenderAllowed,
            ReflectedAtUtcIso: reflectedAtUtcIso,
            DurationMs: durationMs,
            Findings: findings,
            ContentHashBlake2b: "",
            SignatureHex: "");
    }

    public static byte[] CanonicalJson(ReflectionReceipt receipt)
    {
        var stripped = receipt with { ContentHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DictionaryKeyPolicy = JsonNamingPolicy.CamelCase,
            NumberHandling = JsonNumberHandling.Strict,
        };
        using var ms = new System.IO.MemoryStream();
        using (var writer = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false, SkipValidation = false }))
        {
            JsonSerializer.Serialize(writer, stripped, opts);
        }
        return ms.ToArray();
    }

    public static ReflectionReceipt Sign(ReflectionReceipt receipt, BigInteger d, BigInteger e, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        byte[] bytes = CanonicalJson(receipt);
        var hash = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);

        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        string sigHex = sig.ToString("X", CultureInfo.InvariantCulture);

        return receipt with { ContentHashBlake2b = hashHex, SignatureHex = sigHex };
    }

    public static bool Verify(ReflectionReceipt receipt, BigInteger eExp, BigInteger n)
    {
        if (receipt is null) return false;
        if (string.IsNullOrEmpty(receipt.ContentHashBlake2b)) return false;
        if (string.IsNullOrEmpty(receipt.SignatureHex)) return false;

        byte[] bytes = CanonicalJson(receipt);
        var hash = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);
        if (!string.Equals(hashHex, receipt.ContentHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;

        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = BigInteger.Parse("0" + receipt.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var recovered = BigInteger.ModPow(sig, eExp, n);
        return recovered == expectedMsg;
    }
}
