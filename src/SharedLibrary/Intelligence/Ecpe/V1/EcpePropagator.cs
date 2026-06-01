// Bharat Cinema OS · Tier 3.2 (BE-12) · EcpePropagator + signer.
//
// Pure-static. Step = decay-first-then-impulse-apply:
//   post[i] = clamp(prev[i] * (1 - lambda) + sum(impulses where field==i), 0, 1)
//
// Impulses are applied in ordinal order (Bhaya=1..Shringara=9) ⇒
// deterministic across machines (no ordering ambiguity). NO LLM.
// NO randomness. Courant-stable: lambda ∈ [0, 0.5].
//
// Conservation pin (G_ECPE_5): total impulse mass (sum of intensities)
// is recorded on the receipt and must equal the sum of intensities
// supplied — no mass creation or loss inside the propagator.
//
// Ns "cinema.metaphysics.ecpe.propagator" + "cinema.metaphysics.ecpe.step".

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Ecpe.V1;

public static class EcpePropagator
{
    public const string Ns = "cinema.metaphysics.ecpe.propagator";

    public static EmotionField Step(EmotionField prev, IReadOnlyList<EmotionImpulse> impulses, double lambda)
    {
        ArgumentNullException.ThrowIfNull(prev);
        ArgumentNullException.ThrowIfNull(impulses);
        ValidateField(prev);
        ValidateLambda(lambda);
        foreach (var imp in impulses) ValidateImpulse(imp);

        // Decay phase
        var ch = prev.AsArray();
        var keepFactor = 1.0 - lambda;
        for (var i = 0; i < EmotionField.ChannelCount; i++) ch[i] *= keepFactor;

        // Apply phase — ordinal-sorted for determinism (Bhaya=1..Shringara=9)
        var sorted = impulses.OrderBy(p => p.FieldOrdinal).ThenBy(p => p.TimestampLogical).ToArray();
        foreach (var imp in sorted)
        {
            var idx = imp.FieldOrdinal - 1;
            ch[idx] = Clamp(ch[idx] + imp.Intensity);
        }
        return FromArray(ch);
    }

    public static double TotalImpulseMass(IReadOnlyList<EmotionImpulse> impulses)
    {
        ArgumentNullException.ThrowIfNull(impulses);
        var s = 0.0;
        foreach (var i in impulses) s += i.Intensity;
        return s;
    }

    public static void ValidateField(EmotionField f)
    {
        foreach (var v in f.AsArray())
        {
            if (double.IsNaN(v) || double.IsInfinity(v))
                throw new InvalidOperationException(Reason($"field-non-finite|{v}"));
            if (v < EmotionField.ChannelMin || v > EmotionField.ChannelMax)
                throw new InvalidOperationException(Reason($"field-out-of-range|{v}"));
        }
    }

    public static void ValidateImpulse(EmotionImpulse i)
    {
        if (i is null) throw new InvalidOperationException(Reason("impulse-null"));
        if (i.FieldOrdinal < 1 || i.FieldOrdinal > EmotionField.ChannelCount)
            throw new InvalidOperationException(Reason($"impulse-ordinal-out-of-range|{i.FieldOrdinal}"));
        if ((int)i.Field != i.FieldOrdinal)
            throw new InvalidOperationException(Reason($"impulse-ordinal-mismatch|{i.Field}|{i.FieldOrdinal}"));
        if (double.IsNaN(i.Intensity) || double.IsInfinity(i.Intensity))
            throw new InvalidOperationException(Reason($"impulse-intensity-non-finite|{i.Intensity}"));
        if (i.Intensity < EmotionImpulse.IntensityMin || i.Intensity > EmotionImpulse.IntensityMax)
            throw new InvalidOperationException(Reason($"impulse-intensity-out-of-range|{i.Intensity}"));
        if (i.TimestampLogical < 0)
            throw new InvalidOperationException(Reason($"impulse-timestamp-negative|{i.TimestampLogical}"));
    }

    public static void ValidateLambda(double lambda)
    {
        if (double.IsNaN(lambda) || double.IsInfinity(lambda))
            throw new InvalidOperationException(Reason($"lambda-non-finite|{lambda}"));
        if (lambda < EcpeStepReceipt.DecayLambdaMin || lambda > EcpeStepReceipt.DecayLambdaMax)
            throw new InvalidOperationException(Reason($"lambda-out-of-courant|{lambda}"));
    }

    private static double Clamp(double v) =>
        v < EmotionField.ChannelMin ? EmotionField.ChannelMin :
        v > EmotionField.ChannelMax ? EmotionField.ChannelMax : v;

    private static EmotionField FromArray(double[] ch) =>
        new(ch[0], ch[1], ch[2], ch[3], ch[4], ch[5], ch[6], ch[7], ch[8]);

    public static string Reason(string detail) => $"{Ns}/{detail}";
}

public static class EcpeStepSigner
{
    public const string Ns = "cinema.metaphysics.ecpe.step";

    public static string ComputeContentId(
        string frameRef,
        EmotionField prev,
        IReadOnlyList<EmotionImpulse> impulses,
        double lambda)
    {
        if (string.IsNullOrEmpty(frameRef))
            throw new InvalidOperationException(Reason("frame-ref-empty"));
        var preKey = string.Join(",", Array.ConvertAll(prev.AsArray(), v => v.ToString("G17", CultureInfo.InvariantCulture)));
        var impKey = string.Join("|", impulses.OrderBy(i => i.FieldOrdinal).ThenBy(i => i.TimestampLogical)
            .Select(i => $"{i.FieldOrdinal}:{i.Intensity.ToString("G17", CultureInfo.InvariantCulture)}:{i.TimestampLogical.ToString(CultureInfo.InvariantCulture)}"));
        var key    = $"{frameRef}|{preKey}|{impKey}|{lambda.ToString("G17", CultureInfo.InvariantCulture)}";
        return Convert.ToHexString(Blake2bHash.Hash(Encoding.UTF8.GetBytes(key), 32).Digest);
    }

    public static EcpeStepReceipt Mint(
        string frameRef,
        EmotionField prev,
        IReadOnlyList<EmotionImpulse> impulses,
        double lambda,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        var post = EcpePropagator.Step(prev, impulses, lambda);
        var mass = EcpePropagator.TotalImpulseMass(impulses);
        var cid  = ComputeContentId(frameRef, prev, impulses, lambda);

        var draft = new EcpeStepReceipt(
            Schema:              EcpeStepReceipt.SchemaTag,
            FrameRef:            frameRef,
            PreField:            prev,
            Impulses:            impulses,
            PostField:           post,
            DecayLambda:         lambda,
            TotalImpulseMass:    mass,
            ContentIdBlake2b:    cid,
            ReceiptHashBlake2b:  "",
            SignatureHex:        "");

        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            ReceiptHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex       = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(EcpeStepReceipt r, BigInteger eExp, BigInteger n)
    {
        if (r is null) return false;
        if (r.Schema != EcpeStepReceipt.SchemaTag) return false;
        if (string.IsNullOrEmpty(r.ReceiptHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        if (r.DecayLambda < EcpeStepReceipt.DecayLambdaMin || r.DecayLambda > EcpeStepReceipt.DecayLambdaMax) return false;
        if (r.Impulses is null) return false;
        if (Math.Abs(EcpePropagator.TotalImpulseMass(r.Impulses) - r.TotalImpulseMass) > 1e-12) return false;

        var expectedPost = EcpePropagator.Step(r.PreField, r.Impulses, r.DecayLambda);
        var av = expectedPost.AsArray();
        var bv = r.PostField.AsArray();
        for (var i = 0; i < EmotionField.ChannelCount; i++) if (Math.Abs(av[i] - bv[i]) > 1e-12) return false;

        var expectedCid = ComputeContentId(r.FrameRef, r.PreField, r.Impulses, r.DecayLambda);
        if (!string.Equals(expectedCid, r.ContentIdBlake2b, StringComparison.Ordinal)) return false;

        var draft = r with { ReceiptHashBlake2b = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ReceiptHashBlake2b, StringComparison.Ordinal)) return false;

        if (!BigInteger.TryParse(r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg      = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var verified = BigInteger.ModPow(sig, eExp, n);
        return msg == verified;
    }

    private static byte[] CanonicalJson(EcpeStepReceipt r)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema",     r.Schema);
            w.WriteString("frame_ref",  r.FrameRef);
            WriteField(w, "pre",  r.PreField);
            WriteField(w, "post", r.PostField);
            w.WriteNumber("lambda",    r.DecayLambda);
            w.WriteNumber("mass",      r.TotalImpulseMass);
            w.WriteString("content_id", r.ContentIdBlake2b);
            w.WriteStartArray("impulses");
            foreach (var i in r.Impulses.OrderBy(x => x.FieldOrdinal).ThenBy(x => x.TimestampLogical))
            {
                w.WriteStartObject();
                w.WriteNumber("field_ordinal", i.FieldOrdinal);
                w.WriteNumber("intensity",     i.Intensity);
                w.WriteNumber("ts",            i.TimestampLogical);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    private static void WriteField(Utf8JsonWriter w, string name, EmotionField f)
    {
        w.WriteStartObject(name);
        w.WriteNumber("bhaya",     f.Bhaya);
        w.WriteNumber("karuna",    f.Karuna);
        w.WriteNumber("shanta",    f.Shanta);
        w.WriteNumber("rudra",     f.Rudra);
        w.WriteNumber("vira",      f.Vira);
        w.WriteNumber("hasya",     f.Hasya);
        w.WriteNumber("adbhuta",   f.Adbhuta);
        w.WriteNumber("bibhatsa",  f.Bibhatsa);
        w.WriteNumber("shringara", f.Shringara);
        w.WriteEndObject();
    }

    private static string Reason(string detail) => $"{Ns}/{detail}";
}
