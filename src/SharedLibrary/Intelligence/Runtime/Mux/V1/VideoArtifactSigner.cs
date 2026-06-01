// Phase A4 — VideoArtifact signer.
//
// PascalCase canonical JSON + Blake2b-256 + textbook RSA charter triple.
// Validates: schema, ids, fps>0, dimensions>0, frame-count matches the
// frame-hash array, audio hash + length, container hash + length, seed.
//
// Ns: cinema.rcos.runtime.mux

using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Slideshow;

namespace SharedLibrary.Intelligence.Runtime.Mux.V1;

public static class VideoArtifactSigner
{
    public const string Ns = "cinema.rcos.runtime.mux";

    private static JsonSerializerOptions Opts() => new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = null,
        DictionaryKeyPolicy = null,
        NumberHandling = JsonNumberHandling.Strict,
        Converters = { new JsonStringEnumConverter() },
    };

    private static byte[] CanonicalJson(VideoArtifact a)
    {
        var stripped = a with { ArtifactHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
            JsonSerializer.Serialize(w, stripped, Opts());
        return ms.ToArray();
    }

    public static VideoArtifact Sign(VideoArtifact a, BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (a is null) throw new ArgumentNullException(nameof(a));
        if (!string.Equals(a.Schema, VideoArtifact.SchemaTag, StringComparison.Ordinal))
            throw new InvalidOperationException(R("schema-mismatch"));
        if (string.IsNullOrWhiteSpace(a.JobId))  throw new InvalidOperationException(R("job-id-empty"));
        if (string.IsNullOrWhiteSpace(a.ClipId)) throw new InvalidOperationException(R("clip-id-empty"));
        if (a.FrameCount <= 0)        throw new InvalidOperationException(R("frame-count-non-positive"));
        if (a.FramesPerSecond <= 0)   throw new InvalidOperationException(R("fps-non-positive"));
        if (a.FrameWidth <= 0 || a.FrameHeight <= 0) throw new InvalidOperationException(R("dimensions-non-positive"));
        if (a.SampleRateHz <= 0)      throw new InvalidOperationException(R("sample-rate-non-positive"));
        if (a.Channels <= 0)          throw new InvalidOperationException(R("channels-non-positive"));
        if (a.SampleCount < 0)        throw new InvalidOperationException(R("sample-count-negative"));
        if (a.FrameHashesBlake2b.IsDefault || a.FrameHashesBlake2b.Length != a.FrameCount)
            throw new InvalidOperationException(R($"frame-hash-count-mismatch:{a.FrameHashesBlake2b.Length}!={a.FrameCount}"));
        if (a.FrameHashesBlake2b.Any(string.IsNullOrWhiteSpace))
            throw new InvalidOperationException(R("frame-hash-empty"));
        if (string.IsNullOrWhiteSpace(a.AudioBytesHashBlake2b))   throw new InvalidOperationException(R("audio-hash-empty"));
        if (a.AudioByteLength < 0)                                throw new InvalidOperationException(R("audio-length-negative"));
        if (string.IsNullOrWhiteSpace(a.ContainerBytesHashBlake2b)) throw new InvalidOperationException(R("container-hash-empty"));
        if (a.ContainerByteLength <= 0)                            throw new InvalidOperationException(R("container-length-non-positive"));
        if (string.IsNullOrWhiteSpace(a.FfmpegVersionLine))         throw new InvalidOperationException(R("ffmpeg-version-empty"));
        if (string.IsNullOrWhiteSpace(a.ProducedAtUtcIso))          throw new InvalidOperationException(R("utc-empty"));
        if (string.IsNullOrWhiteSpace(a.SeedHashBlake2b))           throw new InvalidOperationException(R("seed-hash-empty"));

        var hash = Blake2bHash.Hash(CanonicalJson(a), 32);
        var msg = new BigInteger(hash.Digest, true, true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return a with
        {
            ArtifactHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(VideoArtifact a, BigInteger eExp, BigInteger n)
    {
        if (a is null) return false;
        if (!string.Equals(a.Schema, VideoArtifact.SchemaTag, StringComparison.Ordinal)) return false;
        if (a.FrameCount <= 0 || a.FramesPerSecond <= 0) return false;
        if (a.FrameWidth <= 0 || a.FrameHeight <= 0) return false;
        if (a.FrameHashesBlake2b.IsDefault || a.FrameHashesBlake2b.Length != a.FrameCount) return false;
        if (string.IsNullOrEmpty(a.ArtifactHashBlake2b) || string.IsNullOrEmpty(a.SignatureHex)) return false;

        var hash = Blake2bHash.Hash(CanonicalJson(a), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), a.ArtifactHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, true, true) % n;
        if (!BigInteger.TryParse("0" + a.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string R(string detail) => $"{Ns}|{detail}";
}
