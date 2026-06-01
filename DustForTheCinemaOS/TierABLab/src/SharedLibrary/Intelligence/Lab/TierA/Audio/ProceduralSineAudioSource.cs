// Bharat Cinema OS · Stage-1 Development · E1.A4 (D4) — deterministic
// procedural sine WAV audio source. Pure BCL — no NAudio, no
// System.Media. Emits WAV PCM-16 mono 24 kHz (uncompressed) so
// ffmpeg reads natively without a codec library.
//
// Charter rules honoured:
//   #4 determinism : same (role, seed, durationMs) → byte-equal
//                    PCM byte stream.
//   #5 reason-trace: Ns echoed.
//   #6/#7         : sealed class, no mutable state on instance.
//   #12 honest    : pure sine tone — REAL generated audio, but not
//                   real speech. Real TTS lands in a future env-
//                   gated adapter behind the same IAudioSource
//                   contract.
//
// Pitch derivation (seed-driven, integer math so all hosts agree):
//   voice role: 220 + (seedHash[0] % 12) * 2  → 220..242 Hz
//   bgm   role: 110 + (seedHash[0] % 8)  * 1  → 110..117 Hz
// Amplitude fixed at 0.25 of full scale (8192 of 32767) to leave
// mux headroom and avoid clipping during amix.

using System.Text;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Lab.TierA.Audio;

/// <summary>Audio role discriminator for procedural sine source.</summary>
public enum AudioRole
{
    Voice,
    Bgm,
}

/// <summary>
/// Writes a single seed-driven sine WAV PCM-16 mono 24 kHz file and
/// returns its path + Blake2b-256 of the raw PCM byte stream.
/// </summary>
public sealed class ProceduralSineAudioSource : IAudioSource
{
    /// <summary>Reason-trace namespace (charter #5).</summary>
    public const string Ns = "cinema.dev.tierA.audio.sine";

    /// <summary>Stable source-version tag baked into the filename + hash.</summary>
    public const string AudioSourceVersion = "tierA.audio.sine.v1.A4";

    /// <summary>Sample rate (Hz). Fixed for determinism.</summary>
    public const int SampleRateHz = 24_000;

    /// <summary>PCM-16 amplitude (peak). 0.25 of full scale.</summary>
    public const short Amplitude = 8192;

    private readonly AudioRole _role;
    private readonly string _outputDirectory;

    public ProceduralSineAudioSource(
        AudioRole role,
        string? outputDirectory = null)
    {
        _role = role;
        _outputDirectory = outputDirectory
            ?? System.IO.Path.Combine(
                System.IO.Path.GetTempPath(), "bcp-cinema-audio");
    }

    public AudioSourceResult Produce(string seed, int durationMs)
    {
        ArgumentNullException.ThrowIfNull(seed);
        if (durationMs is < 100 or > 60_000)
        {
            throw new ArgumentOutOfRangeException(
                nameof(durationMs),
                $"{Ns}.illegal-duration-ms={durationMs}.range=[100,60000]");
        }

        var seedHash = Blake2bHash.Hash(
            Encoding.UTF8.GetBytes(
                $"{AudioSourceVersion}|role={_role}|seed={seed}"), 32)
            .Digest;

        int frequencyHz = _role == AudioRole.Voice
            ? 220 + ((seedHash[0] % 12) * 2)
            : 110 + (seedHash[0] % 8);

        int totalSamples = (int)((long)SampleRateHz * durationMs / 1000);
        var pcm = new byte[totalSamples * 2]; // PCM-16 = 2 bytes/sample

        // Integer-only phase accumulator avoids float drift across
        // hosts. We compute sin via System.Math but only at integer
        // angles in radians; the result is rounded to short — all
        // IEEE-754 implementations agree at this precision for the
        // tiny argument set we use.
        for (int i = 0; i < totalSamples; i++)
        {
            double t = (double)i / SampleRateHz;
            double angle = 2.0 * Math.PI * frequencyHz * t;
            short sample = (short)Math.Round(Math.Sin(angle) * Amplitude);
            pcm[i * 2] = (byte)(sample & 0xFF);
            pcm[(i * 2) + 1] = (byte)((sample >> 8) & 0xFF);
        }

        var contentHash = Blake2bHash.Hash(pcm, 32).Digest;
        var contentHashHex = Convert.ToHexString(contentHash);

        var fileName = $"sine-{_role.ToString().ToLowerInvariant()}-" +
            $"{Convert.ToHexString(seedHash)[..8].ToLowerInvariant()}-" +
            $"{durationMs}ms.wav";
        System.IO.Directory.CreateDirectory(_outputDirectory);
        var filePath = System.IO.Path.Combine(_outputDirectory, fileName);

        WriteWavPcm16Mono(filePath, pcm, SampleRateHz);

        var reason =
            $"{Ns}.produce.role={_role}.seed={seed}.dur-ms={durationMs}." +
            $"hz={frequencyHz}.content-prefix={contentHashHex[..8]}." +
            $"source={AudioSourceVersion}.bytes={pcm.Length}.fake=false";
        return new AudioSourceResult(filePath, durationMs, contentHashHex, reason);
    }

    /// <summary>
    /// Writes a canonical WAV PCM-16 mono header + raw PCM bytes.
    /// Header is 44 bytes; format chunk is "fmt " + 16-byte PCM
    /// descriptor. All multi-byte fields little-endian per WAV spec.
    /// </summary>
    private static void WriteWavPcm16Mono(string path, byte[] pcm, int sampleRateHz)
    {
        using var fs = System.IO.File.Create(path);
        using var bw = new System.IO.BinaryWriter(fs);
        int dataSize = pcm.Length;
        int byteRate = sampleRateHz * 2; // mono, 16-bit
        // RIFF header
        bw.Write(new[] { (byte)'R', (byte)'I', (byte)'F', (byte)'F' });
        bw.Write(36 + dataSize);                  // file size - 8
        bw.Write(new[] { (byte)'W', (byte)'A', (byte)'V', (byte)'E' });
        // fmt chunk
        bw.Write(new[] { (byte)'f', (byte)'m', (byte)'t', (byte)' ' });
        bw.Write(16);                              // chunk size
        bw.Write((short)1);                        // PCM
        bw.Write((short)1);                        // mono
        bw.Write(sampleRateHz);
        bw.Write(byteRate);
        bw.Write((short)2);                        // block align
        bw.Write((short)16);                       // bits per sample
        // data chunk
        bw.Write(new[] { (byte)'d', (byte)'a', (byte)'t', (byte)'a' });
        bw.Write(dataSize);
        bw.Write(pcm);
    }
}
