// Bharat Cinema OS · N3 sub-step N3.2 · BoundPerformancePlanSigner.
//
// NES pattern. Ns "cinema.upc.plan.counterfactual". Charter triple
// D=2753, E=17, N=3233 for fixtures. Canonical JSON → Blake2b-256
// → textbook RSA. BindingHash + SignatureHex emptied before
// canonical hash.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Upc.V1.Dispatch;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Upc.V1.Contract;

public static class BoundPerformancePlanSigner
{
    public const string Ns = "cinema.upc.plan.counterfactual";

    /// <summary>
    /// Assemble the unsigned bound record from a signed plan and a
    /// signed counterfactual. Does NOT validate the contract — that
    /// is <see cref="BoundPerformancePlanGate.Validate"/>'s job.
    /// Validates only the locally-checkable preconditions.
    /// </summary>
    public static BoundPerformancePlan Bind(
        UpcPerformancePlanReceipt    signedPlan,
        CounterfactualRenderReceipt  signedCounterfactual)
    {
        ArgumentNullException.ThrowIfNull(signedPlan);
        ArgumentNullException.ThrowIfNull(signedCounterfactual);
        if (string.IsNullOrEmpty(signedPlan.PlanHashBlake2b))
            throw new InvalidOperationException(Reason("plan-unsigned"));
        if (string.IsNullOrEmpty(signedCounterfactual.CounterfactualHashBlake2b))
            throw new InvalidOperationException(Reason("counterfactual-unsigned"));

        return new BoundPerformancePlan(
            Schema:                    BoundPerformancePlan.SchemaTag,
            PlanHashBlake2b:           signedPlan.PlanHashBlake2b,
            CounterfactualHashBlake2b: signedCounterfactual.CounterfactualHashBlake2b,
            BindingHashBlake2b:        "",
            SignatureHex:              "");
    }

    private static byte[] CanonicalJson(BoundPerformancePlan r)
    {
        var stripped = r with { BindingHashBlake2b = "", SignatureHex = "" };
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

    public static BoundPerformancePlan Sign(BoundPerformancePlan r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            BindingHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex       = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(BoundPerformancePlan r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.BindingHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex))       return false;
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.BindingHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
