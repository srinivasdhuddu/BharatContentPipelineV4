// Bharat Cinema OS - Phase F. Emotional physics deriver.
// Pure-static. Reality bends to emotion per roadmap DoD #2:
//   - sadness (grief) bends gravity (slow particle inertia, compressed
//     acoustic space);
//   - hope expands atmospheric diffusion;
//   - fear sharpens spatial depth falloff.
// Six scalar mutations driven by ENS axes plus a small floor so the
// pre-render env never collapses to zero. Reason-trace
// cinema.myth.physics. Charter fixture signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Cinema.V1.Mythogenesis;

public static class EmotionalPhysics
{
    public const string Ns = "cinema.myth.physics";

    public static EmotionalPhysicsReceipt Derive(
        CinemaOsRequest request,
        EnsEmotionalTensor tensor)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(tensor);
        if (string.IsNullOrEmpty(request.RequestHashBlake2b)) throw new InvalidOperationException(Reason("request-unsigned"));
        if (string.IsNullOrEmpty(tensor.TensorHashBlake2b))   throw new InvalidOperationException(Reason("tensor-unsigned"));

        // Sadness bends gravity downward and slows particle inertia.
        double gravity   = Clamp01(1.0 - 0.5 * tensor.Grief);            // grief=1 -> 0.5g
        double inertia   = Clamp01(0.5 + 0.5 * tensor.Grief);            // grief=1 -> 1.0 (max slow)
        double acoustic  = Clamp01(0.2 + tensor.Grief * 0.6 + tensor.WarPressure * 0.2);

        // Hope expands atmospheric diffusion + light diffusion.
        double atmos     = Clamp01(0.3 + tensor.Hope * 0.5 + tensor.Awe * 0.2);
        double light     = Clamp01(0.3 + tensor.Hope * 0.4 + tensor.Divinity * 0.3);

        // Fear sharpens spatial depth falloff.
        double depth     = Clamp01(0.2 + tensor.Fear * 0.6 + tensor.Tension * 0.2);

        var draft = new EmotionalPhysicsReceipt(
            Schema: EmotionalPhysicsReceipt.SchemaTag,
            JobId: request.JobId,
            GravityScalar: gravity,
            ParticleInertia: inertia,
            AcousticCompression: acoustic,
            AtmosphericDensity: atmos,
            LightDiffusion: light,
            DepthFalloffSharpness: depth,
            SourceTensorHashBlake2b: tensor.TensorHashBlake2b,
            SourceRequestHashBlake2b: request.RequestHashBlake2b,
            PhysicsHashBlake2b: "",
            SignatureHex: "");
        return draft;
    }

    private static byte[] CanonicalJson(EmotionalPhysicsReceipt r)
    {
        var stripped = r with { PhysicsHashBlake2b = "", SignatureHex = "" };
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

    public static EmotionalPhysicsReceipt Sign(EmotionalPhysicsReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            PhysicsHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(EmotionalPhysicsReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.PhysicsHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.PhysicsHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    private static double Clamp01(double v) => v < 0 ? 0 : (v > 1 ? 1 : v);

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
