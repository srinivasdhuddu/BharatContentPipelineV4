// Bharat Cinema OS · TASK_AUDIENCE_TWIN_REGEN_LOOP — closed-loop
// regen plan from a verified TwinAbReceipt divergence signal.
//
// Pre-existing layer (Tier 2.10 + 2.11):
//   AudienceTwin.Project(field) → AudienceTwinProjection            (BE-14)
//   TwinAbCounterfactualSigner.Mint(...) → TwinAbReceipt            (BE-14 A/B)
//
// What was missing per TASK_AUDIENCE_TWIN_REGEN_LOOP: the closed
// loop "AudienceTwin → divergence → regen plan → re-render". This
// primitive owns the third step. It does NOT actually re-render —
// it emits a signed, deterministic regen plan that downstream
// pipeline consumers gate on.
//
// Closed-form policy (no LLM, no random):
//   priority bucket from DivergenceL1:
//     < 0.05 → Low      (regen=false  — within noise)
//     < 0.15 → Medium   (regen=true)
//     < 0.30 → High     (regen=true)
//    >= 0.30 → Critical (regen=true)
//   axis-cap = clamp(DivergenceL1 * 0.5, [0.10, 0.50])
//     — the maximum allowed retune on the inverted axis on the
//       next render pass; bounded so a runaway twin cannot wipe
//       the field.
//
// Ns: cinema.reflect.twin.regen
// Pure-static, deterministic, RSA-signed. Fail-closed on unverified
// upstream receipt or blank job/beat.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.AudienceTwinAb.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.AudienceTwinRegen.V1;

public enum RegenPriority
{
    Low = 1,
    Medium = 2,
    High = 3,
    Critical = 4,
}

public sealed record AudienceTwinRegenPlan(
    string Schema,
    string JobId,
    int BeatIndex,
    string SourceTwinAbReceiptHashBlake2b,
    string InvertedAxisName,
    double DivergenceL1,
    int PriorityOrdinal,           // RegenPriority enum value
    string PriorityTag,            // "low"|"medium"|"high"|"critical"
    bool TriggerRegen,             // false only when Priority=Low
    double AxisRetuneCap,          // clamp[0.10,0.50]
    string PlanHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.reflect.twin.regen.v1";
    public const double LowCeiling = 0.05;
    public const double MediumCeiling = 0.15;
    public const double HighCeiling = 0.30;
    public const double RetuneCapMin = 0.10;
    public const double RetuneCapMax = 0.50;
}

public static class AudienceTwinRegenPlanner
{
    public const string Ns = "cinema.reflect.twin.regen";

    public static AudienceTwinRegenPlan Plan(
        string jobId,
        int beatIndex,
        TwinAbReceipt twinAb,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrWhiteSpace(jobId))
            throw new InvalidOperationException(Reason("job-id-empty"));
        if (beatIndex < 0)
            throw new InvalidOperationException(Reason("beat-negative"));
        ArgumentNullException.ThrowIfNull(twinAb);
        if (!TwinAbCounterfactualSigner.Verify(twinAb, eExp, n))
            throw new InvalidOperationException(Reason("twin-ab-unverified"));

        var div = twinAb.DivergenceL1;
        var priority = ClassifyPriority(div);
        var trigger = priority != RegenPriority.Low;
        var cap = ClampCap(div * 0.5);

        var draft = new AudienceTwinRegenPlan(
            Schema: AudienceTwinRegenPlan.SchemaTag,
            JobId: jobId,
            BeatIndex: beatIndex,
            SourceTwinAbReceiptHashBlake2b: twinAb.ReceiptHashBlake2b,
            InvertedAxisName: twinAb.InvertedAxisName,
            DivergenceL1: div,
            PriorityOrdinal: (int)priority,
            PriorityTag: PriorityTag(priority),
            TriggerRegen: trigger,
            AxisRetuneCap: cap,
            PlanHashBlake2b: "",
            SignatureHex: "");
        return Sign(draft, d, n);
    }

    public static bool Verify(AudienceTwinRegenPlan r, BigInteger eExp, BigInteger n)
    {
        if (r is null) return false;
        if (r.Schema != AudienceTwinRegenPlan.SchemaTag) return false;
        if (string.IsNullOrEmpty(r.JobId)) return false;
        if (r.BeatIndex < 0) return false;
        if (string.IsNullOrEmpty(r.SourceTwinAbReceiptHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.InvertedAxisName)) return false;
        if (string.IsNullOrEmpty(r.PlanHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;

        // Re-derive priority + trigger + cap from divergence; forgery
        // (e.g. flipping TriggerRegen=true when divergence<0.05) breaks.
        var expectedPriority = ClassifyPriority(r.DivergenceL1);
        if ((int)expectedPriority != r.PriorityOrdinal) return false;
        if (PriorityTag(expectedPriority) != r.PriorityTag) return false;
        var expectedTrigger = expectedPriority != RegenPriority.Low;
        if (expectedTrigger != r.TriggerRegen) return false;
        var expectedCap = ClampCap(r.DivergenceL1 * 0.5);
        if (Math.Abs(expectedCap - r.AxisRetuneCap) > 1e-12) return false;

        var bytes = Canonical(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.PlanHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    private static RegenPriority ClassifyPriority(double div)
    {
        if (div < AudienceTwinRegenPlan.LowCeiling) return RegenPriority.Low;
        if (div < AudienceTwinRegenPlan.MediumCeiling) return RegenPriority.Medium;
        if (div < AudienceTwinRegenPlan.HighCeiling) return RegenPriority.High;
        return RegenPriority.Critical;
    }

    private static string PriorityTag(RegenPriority p) => p switch
    {
        RegenPriority.Low => "low",
        RegenPriority.Medium => "medium",
        RegenPriority.High => "high",
        RegenPriority.Critical => "critical",
        _ => "low",
    };

    private static double ClampCap(double v)
    {
        if (v < AudienceTwinRegenPlan.RetuneCapMin) return AudienceTwinRegenPlan.RetuneCapMin;
        if (v > AudienceTwinRegenPlan.RetuneCapMax) return AudienceTwinRegenPlan.RetuneCapMax;
        return v;
    }

    private static AudienceTwinRegenPlan Sign(AudienceTwinRegenPlan r, BigInteger d, BigInteger n)
    {
        var bytes = Canonical(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            PlanHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex    = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    private static byte[] Canonical(AudienceTwinRegenPlan r)
    {
        var stripped = r with { PlanHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema", stripped.Schema);
            w.WriteString("jobId", stripped.JobId);
            w.WriteNumber("beat", stripped.BeatIndex);
            w.WriteString("srcHash", stripped.SourceTwinAbReceiptHashBlake2b);
            w.WriteString("axis", stripped.InvertedAxisName);
            w.WriteString("div", stripped.DivergenceL1.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteNumber("priOrd", stripped.PriorityOrdinal);
            w.WriteString("priTag", stripped.PriorityTag);
            w.WriteBoolean("regen", stripped.TriggerRegen);
            w.WriteString("cap", stripped.AxisRetuneCap.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
