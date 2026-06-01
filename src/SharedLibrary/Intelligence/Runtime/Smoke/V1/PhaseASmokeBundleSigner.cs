// Phase A end-to-end smoke — bundle signer.
// Canonical JSON -> Blake2b -> textbook RSA (charter triple).

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Slideshow;

namespace SharedLibrary.Intelligence.Runtime.Smoke.V1;

public static class PhaseASmokeBundleSigner
{
    public const string Ns = "cinema.rcos.runtime.smoke";

    private static JsonSerializerOptions Opts() => new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = null,
        DictionaryKeyPolicy = null,
        NumberHandling = JsonNumberHandling.Strict,
        Converters = { new JsonStringEnumConverter() },
    };

    private static byte[] CanonicalJson(PhaseASmokeBundle b)
    {
        var stripped = b with { BundleHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
            JsonSerializer.Serialize(w, stripped, Opts());
        return ms.ToArray();
    }

    public static PhaseASmokeBundle Sign(PhaseASmokeBundle b, BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (b is null) throw new ArgumentNullException(nameof(b));
        if (!string.Equals(b.Schema, PhaseASmokeBundle.SchemaTag, StringComparison.Ordinal))
            throw new InvalidOperationException(R("schema-mismatch"));
        if (string.IsNullOrWhiteSpace(b.JobId))                        throw new InvalidOperationException(R("job-id-empty"));
        if (string.IsNullOrWhiteSpace(b.ProducedAtUtcIso))             throw new InvalidOperationException(R("utc-empty"));
        if (string.IsNullOrWhiteSpace(b.AssetLibraryManifestHash))     throw new InvalidOperationException(R("asset-manifest-hash-empty"));
        if (string.IsNullOrWhiteSpace(b.AssetLibraryMerkleRoot))       throw new InvalidOperationException(R("asset-merkle-empty"));
        if (b.AssetLibraryAssetCount <= 0)                             throw new InvalidOperationException(R("asset-count-non-positive"));
        if (string.IsNullOrWhiteSpace(b.SpeechClipHash))               throw new InvalidOperationException(R("speech-clip-hash-empty"));
        if (string.IsNullOrWhiteSpace(b.SpeechAudioBytesHash))         throw new InvalidOperationException(R("speech-audio-hash-empty"));
        if (b.SpeechSampleCount < 0)                                   throw new InvalidOperationException(R("speech-sample-count-negative"));
        if (b.SpeechSampleRateHz <= 0)                                 throw new InvalidOperationException(R("speech-rate-non-positive"));
        if (string.IsNullOrWhiteSpace(b.LipSyncClipHash))              throw new InvalidOperationException(R("lipsync-hash-empty"));
        if (b.LipSyncFrameCount <= 0)                                  throw new InvalidOperationException(R("lipsync-frame-count-non-positive"));
        if (string.IsNullOrWhiteSpace(b.FramesMerkleRootBlake2b))      throw new InvalidOperationException(R("frames-merkle-empty"));
        if (b.FrameCount <= 0 || b.FramesPerSecond <= 0)               throw new InvalidOperationException(R("frame-count-or-fps-non-positive"));
        if (b.FrameWidth <= 0 || b.FrameHeight <= 0)                   throw new InvalidOperationException(R("frame-dims-non-positive"));
        if (b.DurationSeconds <= 0)                                    throw new InvalidOperationException(R("duration-non-positive"));
        if (string.IsNullOrWhiteSpace(b.VideoArtifactHash))            throw new InvalidOperationException(R("video-artifact-hash-empty"));
        if (string.IsNullOrWhiteSpace(b.VideoContainerHash))           throw new InvalidOperationException(R("video-container-hash-empty"));
        if (b.VideoContainerByteLength <= 0)                           throw new InvalidOperationException(R("video-container-length-non-positive"));
        if (string.IsNullOrWhiteSpace(b.VideoStatus))                  throw new InvalidOperationException(R("video-status-empty"));
        if (string.IsNullOrWhiteSpace(b.SeedHashBlake2b))              throw new InvalidOperationException(R("seed-hash-empty"));

        var hash = Blake2bHash.Hash(CanonicalJson(b), 32);
        var msg = new BigInteger(hash.Digest, true, true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return b with
        {
            BundleHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(PhaseASmokeBundle b, BigInteger eExp, BigInteger n)
    {
        if (b is null) return false;
        if (!string.Equals(b.Schema, PhaseASmokeBundle.SchemaTag, StringComparison.Ordinal)) return false;
        if (string.IsNullOrEmpty(b.BundleHashBlake2b) || string.IsNullOrEmpty(b.SignatureHex)) return false;

        var hash = Blake2bHash.Hash(CanonicalJson(b), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), b.BundleHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, true, true) % n;
        if (!BigInteger.TryParse("0" + b.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string R(string detail) => $"{Ns}|{detail}";
}
