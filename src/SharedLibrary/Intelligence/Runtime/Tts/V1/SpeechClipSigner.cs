// Phase A3 — SpeechClip signer.
//
// PascalCase canonical JSON + Blake2b-256 + textbook RSA charter triple.
// The signed bytes include the envelope (which is what LipSync consumes
// and what reviewers visually verify), and the PCM hash + byte length —
// but NOT the raw PCM (kept beside the JSON as audio.pcm).
//
// Ns: cinema.rcos.runtime.tts

using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Slideshow;

namespace SharedLibrary.Intelligence.Runtime.Tts.V1;

public static class SpeechClipSigner
{
    public const string Ns = "cinema.rcos.runtime.tts";

    private static JsonSerializerOptions Opts() => new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = null,
        DictionaryKeyPolicy = null,
        NumberHandling = JsonNumberHandling.Strict,
        Converters = { new JsonStringEnumConverter() },
    };

    private static byte[] CanonicalJson(SpeechClip c)
    {
        var stripped = c with { ClipHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
            JsonSerializer.Serialize(w, stripped, Opts());
        return ms.ToArray();
    }

    public static SpeechClip Sign(SpeechClip c, BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (c is null) throw new ArgumentNullException(nameof(c));
        if (!string.Equals(c.Schema, SpeechClip.SchemaTag, StringComparison.Ordinal))
            throw new InvalidOperationException(R("schema-mismatch"));
        if (string.IsNullOrWhiteSpace(c.JobId))     throw new InvalidOperationException(R("job-id-empty"));
        if (string.IsNullOrWhiteSpace(c.ClipId))    throw new InvalidOperationException(R("clip-id-empty"));
        if (string.IsNullOrWhiteSpace(c.Text))      throw new InvalidOperationException(R("text-empty"));
        if (string.IsNullOrWhiteSpace(c.VoiceName)) throw new InvalidOperationException(R("voice-empty"));
        if (string.IsNullOrWhiteSpace(c.LanguageTag)) throw new InvalidOperationException(R("language-empty"));
        if (c.SampleRateHz <= 0)    throw new InvalidOperationException(R("sample-rate-non-positive"));
        if (c.Channels <= 0)        throw new InvalidOperationException(R("channels-non-positive"));
        if (c.SampleCount <= 0)     throw new InvalidOperationException(R("sample-count-non-positive"));
        if (c.FramesPerSecond <= 0) throw new InvalidOperationException(R("fps-non-positive"));
        if (c.FrameCount <= 0)      throw new InvalidOperationException(R("frame-count-non-positive"));
        if (c.EnvelopeThousandths.IsDefault || c.EnvelopeThousandths.Length != c.FrameCount)
            throw new InvalidOperationException(R($"envelope-length-mismatch:{c.EnvelopeThousandths.Length}!={c.FrameCount}"));
        if (c.EnvelopeThousandths.Any(v => v < 0 || v > 1000))
            throw new InvalidOperationException(R("envelope-out-of-range"));
        if (string.IsNullOrWhiteSpace(c.AudioBytesHashBlake2b)) throw new InvalidOperationException(R("audio-hash-empty"));
        if (c.AudioByteLength <= 0) throw new InvalidOperationException(R("audio-length-non-positive"));
        if (string.IsNullOrWhiteSpace(c.PiperVersionLine)) throw new InvalidOperationException(R("piper-version-empty"));
        if (string.IsNullOrWhiteSpace(c.ProducedAtUtcIso)) throw new InvalidOperationException(R("utc-empty"));
        if (string.IsNullOrWhiteSpace(c.SeedHashBlake2b))  throw new InvalidOperationException(R("seed-hash-empty"));

        var hash = Blake2bHash.Hash(CanonicalJson(c), 32);
        var msg = new BigInteger(hash.Digest, true, true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return c with
        {
            ClipHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(SpeechClip c, BigInteger eExp, BigInteger n)
    {
        if (c is null) return false;
        if (!string.Equals(c.Schema, SpeechClip.SchemaTag, StringComparison.Ordinal)) return false;
        if (string.IsNullOrWhiteSpace(c.JobId) || string.IsNullOrWhiteSpace(c.ClipId)) return false;
        if (c.SampleRateHz <= 0 || c.SampleCount <= 0 || c.FramesPerSecond <= 0 || c.FrameCount <= 0) return false;
        if (c.EnvelopeThousandths.IsDefault || c.EnvelopeThousandths.Length != c.FrameCount) return false;
        if (string.IsNullOrEmpty(c.ClipHashBlake2b) || string.IsNullOrEmpty(c.SignatureHex)) return false;

        var hash = Blake2bHash.Hash(CanonicalJson(c), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), c.ClipHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, true, true) % n;
        if (!BigInteger.TryParse("0" + c.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string R(string detail) => $"{Ns}|{detail}";
}
