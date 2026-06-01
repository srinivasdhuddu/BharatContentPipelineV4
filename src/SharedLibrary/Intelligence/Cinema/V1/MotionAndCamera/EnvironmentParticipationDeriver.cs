// Bharat Cinema OS - Phase C. Environment participation deriver.
// Pure-static. Each output axis is driven by exactly two ENS
// emotional axes per roadmap DoD (MEI basic). Reason-trace
// cinema.env.participation.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Upc.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Cinema.V1.MotionAndCamera;

public static class EnvironmentParticipationDeriver
{
    public const string Ns = "cinema.env.participation";

    public static EnvironmentParticipationReceipt Derive(
        CinemaOsRequest request,
        EnsEmotionalTensor tensor,
        UpcPerformancePlanReceipt plan,
        string shotId)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(tensor);
        ArgumentNullException.ThrowIfNull(plan);
        if (string.IsNullOrWhiteSpace(shotId)) throw new InvalidOperationException(Reason("shot-id-empty"));
        if (string.IsNullOrEmpty(request.RequestHashBlake2b)) throw new InvalidOperationException(Reason("request-unsigned"));
        if (string.IsNullOrEmpty(tensor.TensorHashBlake2b)) throw new InvalidOperationException(Reason("tensor-unsigned"));
        if (string.IsNullOrEmpty(plan.PlanHashBlake2b)) throw new InvalidOperationException(Reason("plan-unsigned"));

        double wind  = Clamp01(tensor.Tension  * 0.7 + tensor.WarPressure * 0.3);
        double fog   = Clamp01(tensor.Grief    * 0.7 + tensor.Fear        * 0.3);
        double light = Clamp01(tensor.Divinity * 0.7 + tensor.Hope        * 0.3);

        return new EnvironmentParticipationReceipt(
            Schema: EnvironmentParticipationReceipt.SchemaTag,
            JobId: request.JobId,
            ShotId: shotId,
            WindBias: wind,
            FogBias: fog,
            LightBias: light,
            SourceTensorHashBlake2b: tensor.TensorHashBlake2b,
            SourcePlanHashBlake2b: plan.PlanHashBlake2b,
            SourceRequestHashBlake2b: request.RequestHashBlake2b,
            EnvHashBlake2b: "",
            SignatureHex: "");
    }

    private static byte[] CanonicalJson(EnvironmentParticipationReceipt r)
    {
        var stripped = r with { EnvHashBlake2b = "", SignatureHex = "" };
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

    public static EnvironmentParticipationReceipt Sign(EnvironmentParticipationReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            EnvHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(EnvironmentParticipationReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.EnvHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.EnvHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    private static double Clamp01(double v) => v < 0 ? 0 : (v > 1 ? 1 : v);

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
