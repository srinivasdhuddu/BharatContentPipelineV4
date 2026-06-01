// Bharat Cinema OS · E21 — Iteration Economy signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Econ.V1;

public static class EconReceiptSigner
{
    public const string Ns = "cinema.econ.receipt";

    /// <summary>
    /// Pre-flight budget gate: gate passes iff every forecast is ≤ budget.
    /// </summary>
    public static EconReceipt Assemble(
        string jobId,
        string kindTag,
        long forecastComputeMinutesMicro,
        long forecastWattsMicro,
        long forecastDollarMicro,
        long budgetComputeMinutesMicro,
        long budgetWattsMicro,
        long budgetDollarMicro,
        long actualComputeMinutesMicro,
        long actualWattsMicro,
        long actualDollarMicro)
    {
        if (string.IsNullOrWhiteSpace(jobId)) throw new InvalidOperationException(Reason("job-id-empty"));
        if (string.IsNullOrWhiteSpace(kindTag)) throw new InvalidOperationException(Reason("kind-tag-empty"));
        NonNegative(forecastComputeMinutesMicro, "forecast-compute-negative");
        NonNegative(forecastWattsMicro, "forecast-watts-negative");
        NonNegative(forecastDollarMicro, "forecast-dollar-negative");
        Positive(budgetComputeMinutesMicro, "budget-compute-non-positive");
        Positive(budgetWattsMicro, "budget-watts-non-positive");
        Positive(budgetDollarMicro, "budget-dollar-non-positive");
        NonNegative(actualComputeMinutesMicro, "actual-compute-negative");
        NonNegative(actualWattsMicro, "actual-watts-negative");
        NonNegative(actualDollarMicro, "actual-dollar-negative");

        bool computeBlocked = forecastComputeMinutesMicro > budgetComputeMinutesMicro;
        bool wattsBlocked = forecastWattsMicro > budgetWattsMicro;
        bool dollarBlocked = forecastDollarMicro > budgetDollarMicro;

        string reason = computeBlocked ? EconReceipt.ReasonBlockedCompute
                       : wattsBlocked ? EconReceipt.ReasonBlockedWatts
                       : dollarBlocked ? EconReceipt.ReasonBlockedDollar
                       : EconReceipt.ReasonAllowed;
        bool passed = !computeBlocked && !wattsBlocked && !dollarBlocked;

        return new EconReceipt(
            Schema: EconReceipt.SchemaTag,
            JobId: jobId,
            KindTag: kindTag,
            ForecastComputeMinutesMicro: forecastComputeMinutesMicro,
            ForecastWattsMicro: forecastWattsMicro,
            ForecastDollarMicro: forecastDollarMicro,
            BudgetComputeMinutesMicro: budgetComputeMinutesMicro,
            BudgetWattsMicro: budgetWattsMicro,
            BudgetDollarMicro: budgetDollarMicro,
            ActualComputeMinutesMicro: actualComputeMinutesMicro,
            ActualWattsMicro: actualWattsMicro,
            ActualDollarMicro: actualDollarMicro,
            DeltaComputeMinutesMicro: actualComputeMinutesMicro - forecastComputeMinutesMicro,
            DeltaWattsMicro: actualWattsMicro - forecastWattsMicro,
            DeltaDollarMicro: actualDollarMicro - forecastDollarMicro,
            BudgetPassed: passed,
            ReasonCode: reason,
            ReceiptHashBlake2b: "",
            SignatureHex: "");
    }

    private static void NonNegative(long v, string code)
    { if (v < 0) throw new InvalidOperationException(Reason(code)); }

    private static void Positive(long v, string code)
    { if (v <= 0) throw new InvalidOperationException(Reason(code)); }

    private static byte[] CanonicalJson(EconReceipt r)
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

    public static EconReceipt Sign(EconReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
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

    public static bool Verify(EconReceipt r, BigInteger eExp, BigInteger n)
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
