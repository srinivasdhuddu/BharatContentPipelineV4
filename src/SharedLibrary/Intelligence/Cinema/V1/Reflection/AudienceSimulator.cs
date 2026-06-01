// Bharat Cinema OS - Phase E. Audience simulator.
// Pure-static. Six observer layers each derive a resonance score in
// [0,1] from a fixed combination of two ENS axes + one critique
// signal (auditable). Aggregate is the mean. Refuses unsigned
// critique. Reason-trace cinema.reflect.audience.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Cinema.V1.Reflection;

public static class AudienceSimulator
{
    public const string Ns = "cinema.reflect.audience";

    public static AudienceObservationReceipt Observe(
        CinemaOsRequest request,
        EnsEmotionalTensor tensor,
        CritiqueReport critique)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(tensor);
        ArgumentNullException.ThrowIfNull(critique);
        if (string.IsNullOrEmpty(request.RequestHashBlake2b))  throw new InvalidOperationException(Reason("request-unsigned"));
        if (string.IsNullOrEmpty(tensor.TensorHashBlake2b))    throw new InvalidOperationException(Reason("tensor-unsigned"));
        if (string.IsNullOrEmpty(critique.CritiqueHashBlake2b)) throw new InvalidOperationException(Reason("critique-unsigned"));

        // Six observer layers - each driven by two ENS axes plus one
        // critique signal (auditable mapping).
        double conscious     = Clamp01(tensor.Awe      * 0.4 + tensor.Hope     * 0.3 + critique.SymbolicCoherence * 0.3);
        double emotional     = Clamp01(tensor.Intimacy * 0.4 + tensor.Grief    * 0.3 + critique.EmotionalContinuity * 0.3);
        double subconscious  = Clamp01(tensor.Divinity * 0.4 + tensor.Awe      * 0.3 + critique.SymbolicCoherence * 0.3);
        double instinctive   = Clamp01(tensor.Fear     * 0.4 + tensor.Tension  * 0.3 + critique.PacingFatigue     * 0.3);
        double philosophical = Clamp01(tensor.Divinity * 0.4 + tensor.Grief    * 0.3 + critique.SymbolicCoherence * 0.3);
        double memory        = Clamp01(tensor.Hope     * 0.4 + tensor.Intimacy * 0.3 + critique.AttentionDrift    * 0.3);

        double aggregate = (conscious + emotional + subconscious + instinctive + philosophical + memory) / 6.0;

        return new AudienceObservationReceipt(
            Schema: AudienceObservationReceipt.SchemaTag,
            JobId: request.JobId,
            ConsciousResonance: conscious,
            EmotionalResonance: emotional,
            SubconsciousResonance: subconscious,
            InstinctiveResonance: instinctive,
            PhilosophicalResonance: philosophical,
            MemoryResonance: memory,
            AggregateResonance: aggregate,
            SourceCritiqueHashBlake2b: critique.CritiqueHashBlake2b,
            SourceTensorHashBlake2b: tensor.TensorHashBlake2b,
            SourceRequestHashBlake2b: request.RequestHashBlake2b,
            ObservationHashBlake2b: "",
            SignatureHex: "");
    }

    private static byte[] CanonicalJson(AudienceObservationReceipt r)
    {
        var stripped = r with { ObservationHashBlake2b = "", SignatureHex = "" };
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

    public static AudienceObservationReceipt Sign(AudienceObservationReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            ObservationHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(AudienceObservationReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.ObservationHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ObservationHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    private static double Clamp01(double v) => v < 0 ? 0 : (v > 1 ? 1 : v);

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
