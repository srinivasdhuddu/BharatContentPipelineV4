// Bharat Five-Tier Local Cinematic Epic — Wav Gender Classifier (V3 R04).
//
// World-first cinema-OS primitive: the rendered reel's *actual audio content*
// is machine-classified against the speaker plan. Pure CPU, deterministic,
// zero model calls, zero ML deps — F0 (fundamental frequency) estimation by
// autocorrelation, classified against well-established adult speaking-voice
// pitch bands.
//
//   Adult ♂ speaking F0:  ~85 – 180 Hz, modal ~120 Hz
//   Adult ♀ speaking F0:  ~165 – 255 Hz, modal ~210 Hz
//
// We use a conservative band with a hysteresis gap so anything in 155–185 Hz
// is reported as Unknown (warning) rather than risk a false fail. The full
// audit on a 5-second beat wav runs in <30 ms on a laptop.
//
// Tracked as KAN-EditorV3 (R04 SourceVoiceGender).

using System.Buffers.Binary;

namespace IntegrationTests.FiveTier;

/// <summary>What the classifier thinks the audio sounds like.</summary>
internal enum AudioGender { Male, Female, Unknown }

/// <summary>Result of one classification call.</summary>
internal sealed record AudioGenderResult(
    AudioGender Gender,
    double MedianF0Hz,
    int VoicedFrameCount,
    int TotalFrameCount,
    string Detail);

/// <summary>
/// Estimate the speaking-voice gender of a mono 16-bit PCM wav by
/// autocorrelation-based F0 estimation over voiced frames.
/// </summary>
internal static class WavGenderClassifier
{
    // Pitch search band — the interval of F0 frequencies we consider.
    // Below 60 Hz is sub-voice (rumble); above 400 Hz is whistle/cry.
    private const double MinF0Hz = 60.0;
    private const double MaxF0Hz = 400.0;

    // Classification thresholds with a 30 Hz hysteresis gap so the
    // classifier never has to choose between Male and Female on a
    // borderline value — borderlines warn instead.
    private const double MaleUpperHz   = 155.0;
    private const double FemaleLowerHz = 185.0;

    // Frame parameters. 50 ms windows with 25 ms hop = 40 fps frames.
    private const double FrameMs = 50.0;
    private const double HopMs   = 25.0;

    // Voicing threshold: a frame is "voiced" if its autocorrelation peak
    // exceeds 0.30 × the zero-lag autocorrelation (≈ frame energy). Below
    // that the frame is mostly noise/silence and must not contribute to
    // the F0 median.
    private const double VoicingPeakRatio = 0.30;

    /// <summary>
    /// Classify the wav file at <paramref name="wavPath"/>. Throws on file
    /// missing / unsupported format. Designed for the canonical Sarvam
    /// output shape: 22 050 Hz, 16-bit signed little-endian, mono.
    /// </summary>
    public static AudioGenderResult Classify(string wavPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(wavPath);
        if (!File.Exists(wavPath))
            throw new FileNotFoundException("wav not found", wavPath);

        var (samples, sampleRate) = ReadMonoPcm16(wavPath);
        if (samples.Length == 0)
        {
            return new AudioGenderResult(
                AudioGender.Unknown, MedianF0Hz: 0,
                VoicedFrameCount: 0, TotalFrameCount: 0,
                Detail: "wav contained no audio samples");
        }

        var frameLen = (int)Math.Round(sampleRate * FrameMs / 1000.0);
        var hopLen   = (int)Math.Round(sampleRate * HopMs   / 1000.0);
        var minLag   = (int)Math.Floor(sampleRate / MaxF0Hz);
        var maxLag   = (int)Math.Ceiling(sampleRate / MinF0Hz);
        if (frameLen <= maxLag + 1)
            throw new InvalidOperationException(
                $"frame size {frameLen} too small for max lag {maxLag} at {sampleRate} Hz");

        var f0List = new List<double>();
        int totalFrames = 0;
        for (int start = 0; start + frameLen <= samples.Length; start += hopLen)
        {
            totalFrames++;
            var f0 = EstimateFrameF0(samples, start, frameLen, sampleRate, minLag, maxLag);
            if (f0 > 0) f0List.Add(f0);
        }

        if (f0List.Count == 0)
        {
            return new AudioGenderResult(
                AudioGender.Unknown, MedianF0Hz: 0,
                VoicedFrameCount: 0, TotalFrameCount: totalFrames,
                Detail: $"no voiced frames detected over {totalFrames} frames " +
                        "(audio may be silent, noise-only, or below voicing threshold)");
        }

        f0List.Sort();
        var median = f0List[f0List.Count / 2];

        var gender = median switch
        {
            < MaleUpperHz   => AudioGender.Male,
            > FemaleLowerHz => AudioGender.Female,
            _               => AudioGender.Unknown,
        };

        var label = gender switch
        {
            AudioGender.Male    => "♂",
            AudioGender.Female  => "♀",
            _                   => "?",
        };

        return new AudioGenderResult(
            Gender: gender,
            MedianF0Hz: median,
            VoicedFrameCount: f0List.Count,
            TotalFrameCount: totalFrames,
            Detail: $"median F0 = {median:F1} Hz across {f0List.Count}/{totalFrames} voiced frames → {label}");
    }

    // ---------- F0 estimation -------------------------------------------

    /// <summary>
    /// Autocorrelation peak in the [minLag, maxLag] range, gated by a voicing
    /// ratio so silence/noise frames return 0 and don't poison the median.
    /// </summary>
    private static double EstimateFrameF0(
        short[] samples, int start, int frameLen,
        int sampleRate, int minLag, int maxLag)
    {
        // Convert to double and remove DC bias before autocorrelation.
        // Without DC removal the lag-0 term dominates and the voicing ratio
        // gate becomes meaningless on near-silent frames.
        var frame = new double[frameLen];
        double sum = 0;
        for (int i = 0; i < frameLen; i++) sum += samples[start + i];
        var mean = sum / frameLen;
        for (int i = 0; i < frameLen; i++) frame[i] = samples[start + i] - mean;

        // Zero-lag autocorrelation = frame energy (after DC removal).
        double r0 = 0;
        for (int i = 0; i < frameLen; i++) r0 += frame[i] * frame[i];
        if (r0 < 1e-3) return 0; // pure silence

        // Find the lag in [minLag, maxLag] with the largest autocorrelation.
        // Skip the monotonic-decay region near lag 0 by starting at minLag.
        double bestR = double.NegativeInfinity;
        int    bestLag = 0;
        for (int lag = minLag; lag <= maxLag && lag < frameLen; lag++)
        {
            double r = 0;
            int n = frameLen - lag;
            for (int i = 0; i < n; i++) r += frame[i] * frame[i + lag];
            if (r > bestR) { bestR = r; bestLag = lag; }
        }
        if (bestLag == 0) return 0;

        // Voicing gate: the peak must dominate vs the zero-lag energy.
        // r0 is computed over the full frame, bestR over (frameLen - lag),
        // so we normalise the latter back up to a comparable scale.
        var normalisedPeak = bestR * frameLen / (double)(frameLen - bestLag);
        if (normalisedPeak < VoicingPeakRatio * r0) return 0;

        // Parabolic interpolation around the peak for sub-sample lag accuracy.
        // (Helps separate modal-male from modal-female near the gap.)
        double refinedLag = bestLag;
        if (bestLag > minLag && bestLag < maxLag && bestLag + 1 < frameLen)
        {
            double rMinus = AutoCorr(frame, bestLag - 1);
            double rPlus  = AutoCorr(frame, bestLag + 1);
            double denom = rMinus - 2 * bestR + rPlus;
            if (Math.Abs(denom) > 1e-9)
            {
                double delta = 0.5 * (rMinus - rPlus) / denom;
                if (delta is > -1.0 and < 1.0) refinedLag = bestLag + delta;
            }
        }

        return sampleRate / refinedLag;
    }

    private static double AutoCorr(double[] frame, int lag)
    {
        double r = 0;
        int n = frame.Length - lag;
        for (int i = 0; i < n; i++) r += frame[i] * frame[i + lag];
        return r;
    }

    // ---------- WAV / RIFF parsing --------------------------------------

    /// <summary>
    /// Read a canonical RIFF/WAVE file (PCM 16-bit, mono) and return the
    /// raw samples plus sample rate. Throws on non-PCM / non-mono / non-16
    /// because the gender classifier is intentionally narrow — this is for
    /// Sarvam outputs only, not a general audio toolkit.
    /// </summary>
    private static (short[] Samples, int SampleRate) ReadMonoPcm16(string wavPath)
    {
        using var fs = File.OpenRead(wavPath);
        Span<byte> hdr = stackalloc byte[12];
        if (fs.Read(hdr) != 12 ||
            hdr[0] != 'R' || hdr[1] != 'I' || hdr[2] != 'F' || hdr[3] != 'F' ||
            hdr[8] != 'W' || hdr[9] != 'A' || hdr[10] != 'V' || hdr[11] != 'E')
            throw new InvalidDataException($"{wavPath}: not a RIFF/WAVE file");

        int sampleRate = 0;
        short bitsPerSample = 0;
        short channels = 0;
        short audioFormat = 0;
        byte[]? dataBytes = null;

        Span<byte> chunkHdr = stackalloc byte[8];
        while (fs.Read(chunkHdr) == 8)
        {
            var id = System.Text.Encoding.ASCII.GetString(chunkHdr[..4]);
            var size = BinaryPrimitives.ReadUInt32LittleEndian(chunkHdr[4..]);
            var payload = new byte[size];
            int read = 0;
            while (read < size)
            {
                int n = fs.Read(payload, read, (int)(size - read));
                if (n <= 0) break;
                read += n;
            }

            if (id == "fmt ")
            {
                audioFormat   = BinaryPrimitives.ReadInt16LittleEndian(payload.AsSpan(0));
                channels      = BinaryPrimitives.ReadInt16LittleEndian(payload.AsSpan(2));
                sampleRate    = (int)BinaryPrimitives.ReadUInt32LittleEndian(payload.AsSpan(4));
                bitsPerSample = BinaryPrimitives.ReadInt16LittleEndian(payload.AsSpan(14));
            }
            else if (id == "data")
            {
                dataBytes = payload;
                break; // we don't care about anything after the data chunk
            }
            // unknown chunks (LIST, INFO, …) — skipped via payload read
        }

        if (audioFormat != 1)
            throw new InvalidDataException($"{wavPath}: only PCM (format 1) supported, got {audioFormat}");
        if (channels != 1)
            throw new InvalidDataException($"{wavPath}: only mono supported, got {channels} channels");
        if (bitsPerSample != 16)
            throw new InvalidDataException($"{wavPath}: only 16-bit supported, got {bitsPerSample} bits");
        if (dataBytes is null)
            throw new InvalidDataException($"{wavPath}: missing data chunk");

        var samples = new short[dataBytes.Length / 2];
        for (int i = 0; i < samples.Length; i++)
            samples[i] = BinaryPrimitives.ReadInt16LittleEndian(dataBytes.AsSpan(i * 2, 2));
        return (samples, sampleRate);
    }
}
