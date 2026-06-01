// Bharat Cinema OS - Phase D. Orchestration engine.
// Pure-static. Tensor + signed motif + signed harmonic -> stem
// gains + silence ratio. Each output is driven by exactly two
// ENS axes (auditable). Reason-trace cinema.music.orchestration.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Cinema.V1.AdaptiveMusic;

public static class OrchestrationEngineDeriver
{
    public const string Ns = "cinema.music.orchestration";

    public static OrchestrationEngineReceipt Derive(
        CinemaOsRequest request,
        EnsEmotionalTensor tensor,
        MotifEngineReceipt motif,
        HarmonicEngineReceipt harmonic)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(tensor);
        ArgumentNullException.ThrowIfNull(motif);
        ArgumentNullException.ThrowIfNull(harmonic);
        if (string.IsNullOrEmpty(request.RequestHashBlake2b)) throw new InvalidOperationException(Reason("request-unsigned"));
        if (string.IsNullOrEmpty(tensor.TensorHashBlake2b))   throw new InvalidOperationException(Reason("tensor-unsigned"));
        if (string.IsNullOrEmpty(motif.MotifHashBlake2b))     throw new InvalidOperationException(Reason("motif-unsigned"));
        if (string.IsNullOrEmpty(harmonic.HarmonicHashBlake2b)) throw new InvalidOperationException(Reason("harmonic-unsigned"));

        // Each stem driven by exactly two ENS axes (auditable mapping).
        double ambient    = Clamp01(tensor.Intimacy * 0.5 + tensor.Divinity * 0.5);
        double percussion = Clamp01(tensor.Tension  * 0.6 + tensor.WarPressure * 0.4);
        double melody     = Clamp01(tensor.Hope     * 0.5 + tensor.Awe      * 0.5);
        double tensionStm = Clamp01(tensor.Fear     * 0.6 + tensor.WarPressure * 0.4);
        // Silence emerges from the absence of pressure / sorrow / war.
        double silence    = Clamp01(1.0 - (tensor.Tension + tensor.WarPressure + tensor.Grief) / 3.0);

        return new OrchestrationEngineReceipt(
            Schema: OrchestrationEngineReceipt.SchemaTag,
            JobId: request.JobId,
            AmbientGain: ambient,
            PercussionGain: percussion,
            MelodyGain: melody,
            TensionStemGain: tensionStm,
            SilenceRatio: silence,
            SourceMotifHashBlake2b: motif.MotifHashBlake2b,
            SourceHarmonicHashBlake2b: harmonic.HarmonicHashBlake2b,
            SourceTensorHashBlake2b: tensor.TensorHashBlake2b,
            SourceRequestHashBlake2b: request.RequestHashBlake2b,
            OrchestrationHashBlake2b: "",
            SignatureHex: "");
    }

    private static byte[] CanonicalJson(OrchestrationEngineReceipt r)
    {
        var stripped = r with { OrchestrationHashBlake2b = "", SignatureHex = "" };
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

    public static OrchestrationEngineReceipt Sign(OrchestrationEngineReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            OrchestrationHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(OrchestrationEngineReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.OrchestrationHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.OrchestrationHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    private static double Clamp01(double v) => v < 0 ? 0 : (v > 1 ? 1 : v);

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
