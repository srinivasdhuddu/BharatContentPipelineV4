// Bharat Cinema OS · E40 — PLE signer + deterministic per-lane sampler.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Ple.V1;

public static class PleGrammarSigner
{
    public const string Ns = "cinema.ple.grammar";

    /// <summary>
    /// Deterministic per-lane sampler. Each scalar is derived by
    /// Blake2b-folding "cinema.ple.grammar:&lt;lane&gt;:&lt;axis&gt;" and
    /// mapping the first 8 bytes into a [0,1] double. Lane tag is
    /// the only entropy source; deterministic for the suite.
    /// </summary>
    public static PleGrammarPacket Sample(string nativityAxisTag)
    {
        if (string.IsNullOrWhiteSpace(nativityAxisTag)) throw new InvalidOperationException(Reason("nativity-axis-empty"));

        return new PleGrammarPacket(
            Schema: PleGrammarPacket.SchemaTag,
            NativityAxisTag: nativityAxisTag,
            GestureRhythm: Axis(nativityAxisTag, "gesture-rhythm"),
            EyeContactNorm: Axis(nativityAxisTag, "eye-contact-norm"),
            SilenceBehaviour: Axis(nativityAxisTag, "silence-behaviour"),
            DevotionalIntensity: Axis(nativityAxisTag, "devotional-intensity"),
            CinematicTiming: Axis(nativityAxisTag, "cinematic-timing"),
            PacketHashBlake2b: "",
            SignatureHex: "");
    }

    private static double Axis(string lane, string axis)
    {
        var payload = Encoding.UTF8.GetBytes($"cinema.ple.grammar:{lane}:{axis}");
        var h = Blake2bHash.Hash(payload, 32);
        ulong v = 0UL;
        for (int i = 0; i < 8; i++) v = (v << 8) | h.Digest[i];
        return (double)v / ulong.MaxValue;
    }

    public static PleGrammarPacket Assemble(
        string nativityAxisTag,
        double gestureRhythm,
        double eyeContactNorm,
        double silenceBehaviour,
        double devotionalIntensity,
        double cinematicTiming)
    {
        if (string.IsNullOrWhiteSpace(nativityAxisTag)) throw new InvalidOperationException(Reason("nativity-axis-empty"));
        Require01(gestureRhythm, "gesture-rhythm");
        Require01(eyeContactNorm, "eye-contact-norm");
        Require01(silenceBehaviour, "silence-behaviour");
        Require01(devotionalIntensity, "devotional-intensity");
        Require01(cinematicTiming, "cinematic-timing");
        return new PleGrammarPacket(
            Schema: PleGrammarPacket.SchemaTag,
            NativityAxisTag: nativityAxisTag,
            GestureRhythm: gestureRhythm,
            EyeContactNorm: eyeContactNorm,
            SilenceBehaviour: silenceBehaviour,
            DevotionalIntensity: devotionalIntensity,
            CinematicTiming: cinematicTiming,
            PacketHashBlake2b: "",
            SignatureHex: "");
    }

    private static void Require01(double v, string axis)
    {
        if (double.IsNaN(v) || double.IsInfinity(v)) throw new InvalidOperationException(Reason($"{axis}-non-finite"));
        if (v < 0.0 || v > 1.0) throw new InvalidOperationException(Reason($"{axis}-out-of-range"));
    }

    private static byte[] CanonicalJson(PleGrammarPacket r)
    {
        var stripped = r with { PacketHashBlake2b = "", SignatureHex = "" };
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

    public static PleGrammarPacket Sign(PleGrammarPacket r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            PacketHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(PleGrammarPacket r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.PacketHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.PacketHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
