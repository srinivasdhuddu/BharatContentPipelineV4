// Cinema OS A.1 (KAN-15) — RIFF/WAV inspector + concat-with-crossfade utility.
// All inputs are assumed PCM16 mono or stereo; sample rate is read from each chunk.
// The concat output uses the FIRST chunk's sample rate / channels / bit-depth as
// the canonical format and resamples nothing — synthesis providers are configured
// to emit a consistent format upstream.

namespace VoiceService.Services;

public static class WavInspector
{
    /// <summary>Parse the RIFF header and return audio duration in seconds. Bug #8 contract.</summary>
    public static double GetDurationSeconds(ReadOnlySpan<byte> wav)
    {
        if (wav.Length < 44) return 0;
        if (wav[0] != 'R' || wav[1] != 'I' || wav[2] != 'F' || wav[3] != 'F') return 0;
        if (wav[8] != 'W' || wav[9] != 'A' || wav[10] != 'V' || wav[11] != 'E') return 0;

        // Walk chunks: skip until "fmt " then "data".
        int pos = 12;
        int sampleRate = 0, channels = 0, bitsPerSample = 0, dataSize = 0;
        while (pos + 8 <= wav.Length)
        {
            string id = System.Text.Encoding.ASCII.GetString(wav.Slice(pos, 4));
            int size = BitConverter.ToInt32(wav.Slice(pos + 4, 4));
            if (id == "fmt " && pos + 8 + size <= wav.Length)
            {
                channels = BitConverter.ToInt16(wav.Slice(pos + 8 + 2, 2));
                sampleRate = BitConverter.ToInt32(wav.Slice(pos + 8 + 4, 4));
                bitsPerSample = BitConverter.ToInt16(wav.Slice(pos + 8 + 14, 2));
            }
            else if (id == "data")
            {
                dataSize = size;
                break;
            }
            pos += 8 + size + (size % 2);
        }
        if (sampleRate <= 0 || channels <= 0 || bitsPerSample <= 0 || dataSize <= 0) return 0;
        var bytesPerSecond = sampleRate * channels * (bitsPerSample / 8);
        return (double)dataSize / bytesPerSecond;
    }
}

/// <summary>
/// Concatenate PCM16 WAV byte-arrays with an N-millisecond linear crossfade between
/// adjacent clips. Output is a single RIFF/WAV with one fmt + one data chunk.
/// Caller guarantees: all inputs share sampleRate, channels, and bitDepth=16.
/// </summary>
public static class WavCrossfadeMixer
{
    public static byte[] ConcatWithCrossfade(IReadOnlyList<byte[]> clips, int crossfadeMs = 80)
    {
        if (clips.Count == 0) return Array.Empty<byte>();
        if (clips.Count == 1) return clips[0];

        var first = WavReader.Read(clips[0]);
        int sampleRate = first.SampleRate;
        int channels = first.Channels;
        int bytesPerSample = 2 * channels;
        int crossfadeSamples = Math.Max(0, crossfadeMs * sampleRate / 1000);

        var output = new List<short>(first.Samples);
        for (int i = 1; i < clips.Count; i++)
        {
            var next = WavReader.Read(clips[i]);
            if (next.SampleRate != sampleRate || next.Channels != channels)
            {
                throw new InvalidOperationException(
                    $"Clip {i} format mismatch: rate={next.SampleRate} ch={next.Channels} " +
                    $"vs rate={sampleRate} ch={channels}. Configure all providers to emit identical WAV.");
            }

            int xfade = Math.Min(crossfadeSamples * channels,
                Math.Min(output.Count, next.Samples.Length));

            // Crossfade region: linear blend over xfade samples (channel-interleaved).
            for (int s = 0; s < xfade; s++)
            {
                int outIdx = output.Count - xfade + s;
                double t = (double)s / xfade;
                double a = output[outIdx] * (1.0 - t);
                double b = next.Samples[s] * t;
                output[outIdx] = (short)Math.Clamp(a + b, short.MinValue, short.MaxValue);
            }

            // Append the rest of next.
            for (int s = xfade; s < next.Samples.Length; s++)
                output.Add(next.Samples[s]);
        }

        return WavWriter.Write(output, sampleRate, channels, bitsPerSample: 16);
    }
}

internal readonly record struct WavData(short[] Samples, int SampleRate, int Channels, int BitsPerSample);

internal static class WavReader
{
    public static WavData Read(byte[] wav)
    {
        if (wav.Length < 44 || wav[0] != 'R' || wav[1] != 'I' || wav[2] != 'F' || wav[3] != 'F'
            || wav[8] != 'W' || wav[9] != 'A' || wav[10] != 'V' || wav[11] != 'E')
            throw new InvalidOperationException("Not a RIFF/WAV file.");

        int pos = 12;
        int sampleRate = 0, channels = 0, bits = 0;
        int dataOffset = -1, dataSize = 0;
        while (pos + 8 <= wav.Length)
        {
            string id = System.Text.Encoding.ASCII.GetString(wav, pos, 4);
            int size = BitConverter.ToInt32(wav, pos + 4);
            if (id == "fmt ")
            {
                channels = BitConverter.ToInt16(wav, pos + 8 + 2);
                sampleRate = BitConverter.ToInt32(wav, pos + 8 + 4);
                bits = BitConverter.ToInt16(wav, pos + 8 + 14);
            }
            else if (id == "data")
            {
                dataOffset = pos + 8;
                dataSize = size;
                break;
            }
            pos += 8 + size + (size % 2);
        }
        if (bits != 16) throw new InvalidOperationException($"Only PCM16 supported (got {bits}-bit).");
        if (dataOffset < 0) throw new InvalidOperationException("No data chunk.");

        int sampleCount = dataSize / 2;
        var samples = new short[sampleCount];
        Buffer.BlockCopy(wav, dataOffset, samples, 0, dataSize);
        return new WavData(samples, sampleRate, channels, bits);
    }
}

internal static class WavWriter
{
    public static byte[] Write(IReadOnlyList<short> samples, int sampleRate, int channels, int bitsPerSample)
    {
        int byteRate = sampleRate * channels * (bitsPerSample / 8);
        int blockAlign = channels * (bitsPerSample / 8);
        int dataSize = samples.Count * 2;
        int fileSize = 36 + dataSize;

        using var ms = new MemoryStream(44 + dataSize);
        using var bw = new BinaryWriter(ms);
        bw.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
        bw.Write(fileSize);
        bw.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
        bw.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
        bw.Write(16);                  // PCM fmt chunk size
        bw.Write((short)1);            // PCM
        bw.Write((short)channels);
        bw.Write(sampleRate);
        bw.Write(byteRate);
        bw.Write((short)blockAlign);
        bw.Write((short)bitsPerSample);
        bw.Write(System.Text.Encoding.ASCII.GetBytes("data"));
        bw.Write(dataSize);
        for (int i = 0; i < samples.Count; i++) bw.Write(samples[i]);
        bw.Flush();
        return ms.ToArray();
    }
}
