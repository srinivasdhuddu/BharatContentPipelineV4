// Bharat Cinema OS - Phase M7a - CinematicMovieAssembler.
//
// Pure-static deterministic assembler. Cross-binds:
//   - ThirtySecondDemoReceipt (I4)      = visual leg, already
//                                         cross-bound to I2 frame
//                                         bundles + CTVE-6 demo
//                                         authorisations.
//   - MixedBgmReceipt (M5 / Esp)        = BGM leg (single mono
//                                         22050 Hz master).
//   - N x VoiceVerseReceipt (M6 / Voice) = per-beat voice leg, one
//                                         entry per demo beat, in
//                                         playback order.
//
// All upstream receipts are RE-VERIFIED inside Compose; tampered
// receipts are rejected. The locked T7/N1/F1 cell is enforced on
// both BGM and voice receipts. Beat-id alignment is enforced
// across the voice list (caller supplies BeatId per beat) and
// captured into a BeatIdMerkleHashBlake2b so consumers can verify
// the demo's beat list matches without unbundling the demo.
//
// LIVE leg (Stitch -> final.mp4) is DEFERRED to M7b - real Blender
// frame PNGs are required and this box does not currently have
// `blender` on PATH. Per vow 8 no silent placeholder mp4 is
// substituted; the missing Blender path is left to the M7b
// production-environment leg.
//
// Reason-trace Ns = "cinema.movie.t7".

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Esp.V1;
using SharedLibrary.Intelligence.Rpr.V1;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Intelligence.Voice.V1;

namespace SharedLibrary.Intelligence.Movie.V1;

public static class CinematicMovieAssembler
{
    public const string Ns = "cinema.movie.t7";

    /// <summary>
    /// Pure kernel. Validates demo + BGM + voice receipts, cross-
    /// binds them into a single signed
    /// <see cref="CinematicMovieReceipt"/>. Locked T7/N1/F1 cell is
    /// enforced on every audio leg. BeatCount must equal demo's.
    /// </summary>
    public static CinematicMovieReceipt Compose(
        CinematicMovieInput input,
        BigInteger d,
        BigInteger eExp,
        BigInteger n,
        int framesPerSecond = CinematicMovieReceipt.DefaultFramesPerSecond,
        double requiredSeconds = CinematicMovieReceipt.DefaultRequiredSeconds)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(input.Demo);
        ArgumentNullException.ThrowIfNull(input.MixedBgm);
        ArgumentNullException.ThrowIfNull(input.Beats);

        if (input.Beats.Count == 0)
            throw new InvalidOperationException(Reason("beats-empty"));
        if (input.Demo.BeatCount != input.Beats.Count)
            throw new InvalidOperationException(Reason(
                $"demo-beat-count-mismatch|demo={input.Demo.BeatCount}|voice={input.Beats.Count}"));
        if (framesPerSecond < 1 || framesPerSecond > 240)
            throw new InvalidOperationException(Reason(
                $"fps-out-of-range|fps={framesPerSecond.ToString(CultureInfo.InvariantCulture)}"));
        if (!(requiredSeconds > 0.0))
            throw new InvalidOperationException(Reason(
                $"required-seconds-non-positive|required={requiredSeconds.ToString("F6", CultureInfo.InvariantCulture)}"));

        // Re-verify visual leg signature.
        if (!ThirtySecondDemoComposer.Verify(input.Demo, eExp, n))
            throw new InvalidOperationException(Reason("demo-signature-invalid"));
        if (input.Demo.DurationSeconds + 1e-9 < requiredSeconds)
            throw new InvalidOperationException(Reason(
                $"demo-duration-below-required|demo={input.Demo.DurationSeconds.ToString("F6", CultureInfo.InvariantCulture)}|required={requiredSeconds.ToString("F6", CultureInfo.InvariantCulture)}"));

        // Re-verify BGM leg + lock cell.
        if (!EspMixedBgmRenderer.Verify(input.MixedBgm, eExp, n))
            throw new InvalidOperationException(Reason("bgm-signature-invalid"));
        if (!string.Equals(input.MixedBgm.StoryAxisTag, CinematicMovieReceipt.LockedStoryAxisTag, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason(
                $"bgm-story-axis-not-locked|got={input.MixedBgm.StoryAxisTag}|required={CinematicMovieReceipt.LockedStoryAxisTag}"));
        if (!string.Equals(input.MixedBgm.NativityAxisTag, CinematicMovieReceipt.LockedNativityAxisTag, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason(
                $"bgm-nativity-axis-not-locked|got={input.MixedBgm.NativityAxisTag}|required={CinematicMovieReceipt.LockedNativityAxisTag}"));
        if (input.MixedBgm.SampleRate != CinematicMovieReceipt.RequiredAudioSampleRate)
            throw new InvalidOperationException(Reason(
                $"bgm-sample-rate-not-cinema|got={input.MixedBgm.SampleRate.ToString(CultureInfo.InvariantCulture)}"));
        if (input.MixedBgm.ChannelCount != CinematicMovieReceipt.RequiredAudioChannelCount)
            throw new InvalidOperationException(Reason(
                $"bgm-channel-count-not-mono|got={input.MixedBgm.ChannelCount.ToString(CultureInfo.InvariantCulture)}"));
        if (input.MixedBgm.BitDepth != CinematicMovieReceipt.RequiredAudioBitDepth)
            throw new InvalidOperationException(Reason(
                $"bgm-bit-depth-not-16|got={input.MixedBgm.BitDepth.ToString(CultureInfo.InvariantCulture)}"));
        if (input.MixedBgm.DurationSeconds + 1e-9 < requiredSeconds)
            throw new InvalidOperationException(Reason(
                $"bgm-duration-below-required|bgm={input.MixedBgm.DurationSeconds.ToString("F6", CultureInfo.InvariantCulture)}|required={requiredSeconds.ToString("F6", CultureInfo.InvariantCulture)}"));

        // Re-verify each voice leg, lock cell, build merkles.
        var seenBeatIds = new HashSet<string>(StringComparer.Ordinal);
        var voiceLeafBuilder = new StringBuilder();
        var beatIdLeafBuilder = new StringBuilder();
        double voiceTotalSeconds = 0.0;

        for (int i = 0; i < input.Beats.Count; i++)
        {
            var beat = input.Beats[i];
            if (beat is null)
                throw new InvalidOperationException(Reason($"beat-null|index={i.ToString(CultureInfo.InvariantCulture)}"));
            if (string.IsNullOrWhiteSpace(beat.BeatId))
                throw new InvalidOperationException(Reason($"beat-id-empty|index={i.ToString(CultureInfo.InvariantCulture)}"));
            if (beat.Voice is null)
                throw new InvalidOperationException(Reason($"voice-null|index={i.ToString(CultureInfo.InvariantCulture)}|beat={beat.BeatId}"));

            if (!EspVoiceVerseRenderer.Verify(beat.Voice, eExp, n))
                throw new InvalidOperationException(Reason(
                    $"voice-signature-invalid|index={i.ToString(CultureInfo.InvariantCulture)}|beat={beat.BeatId}"));
            if (!string.Equals(beat.Voice.BeatId, beat.BeatId, StringComparison.Ordinal))
                throw new InvalidOperationException(Reason(
                    $"voice-beat-id-mismatch|index={i.ToString(CultureInfo.InvariantCulture)}|outer={beat.BeatId}|inner={beat.Voice.BeatId}"));
            if (!string.Equals(beat.Voice.StoryAxisTag, CinematicMovieReceipt.LockedStoryAxisTag, StringComparison.Ordinal))
                throw new InvalidOperationException(Reason(
                    $"voice-story-axis-not-locked|index={i.ToString(CultureInfo.InvariantCulture)}|got={beat.Voice.StoryAxisTag}"));
            if (!string.Equals(beat.Voice.NativityAxisTag, CinematicMovieReceipt.LockedNativityAxisTag, StringComparison.Ordinal))
                throw new InvalidOperationException(Reason(
                    $"voice-nativity-axis-not-locked|index={i.ToString(CultureInfo.InvariantCulture)}|got={beat.Voice.NativityAxisTag}"));
            if (beat.Voice.SampleRate != CinematicMovieReceipt.RequiredAudioSampleRate)
                throw new InvalidOperationException(Reason(
                    $"voice-sample-rate-not-cinema|index={i.ToString(CultureInfo.InvariantCulture)}|got={beat.Voice.SampleRate.ToString(CultureInfo.InvariantCulture)}"));
            if (beat.Voice.ChannelCount != CinematicMovieReceipt.RequiredAudioChannelCount)
                throw new InvalidOperationException(Reason(
                    $"voice-channel-count-not-mono|index={i.ToString(CultureInfo.InvariantCulture)}|got={beat.Voice.ChannelCount.ToString(CultureInfo.InvariantCulture)}"));
            if (beat.Voice.BitDepth != CinematicMovieReceipt.RequiredAudioBitDepth)
                throw new InvalidOperationException(Reason(
                    $"voice-bit-depth-not-16|index={i.ToString(CultureInfo.InvariantCulture)}|got={beat.Voice.BitDepth.ToString(CultureInfo.InvariantCulture)}"));

            if (!seenBeatIds.Add(beat.BeatId))
                throw new InvalidOperationException(Reason(
                    $"duplicate-beat-id|index={i.ToString(CultureInfo.InvariantCulture)}|beat={beat.BeatId}"));

            voiceTotalSeconds += beat.Voice.DurationSeconds;

            if (i > 0)
            {
                voiceLeafBuilder.Append('|');
                beatIdLeafBuilder.Append('|');
            }
            voiceLeafBuilder.Append(beat.Voice.VoiceVerseHashBlake2b);
            beatIdLeafBuilder.Append(beat.BeatId);
        }

        var voiceMerkle = Convert.ToHexString(
            Blake2bHash.Hash(Encoding.UTF8.GetBytes(voiceLeafBuilder.ToString()), 32).Digest);
        var beatIdMerkle = Convert.ToHexString(
            Blake2bHash.Hash(Encoding.UTF8.GetBytes(beatIdLeafBuilder.ToString()), 32).Digest);

        // Recompute the visual duration via the supplied fps, to
        // bind both the demo's intrinsic seconds AND the
        // playback-fps the assembler is asked to honour.
        double totalSeconds = (double)input.Demo.TotalFrames / framesPerSecond;
        if (totalSeconds + 1e-9 < requiredSeconds)
            throw new InvalidOperationException(Reason(
                $"recomputed-duration-below-required|frames={input.Demo.TotalFrames.ToString(CultureInfo.InvariantCulture)}|fps={framesPerSecond.ToString(CultureInfo.InvariantCulture)}|seconds={totalSeconds.ToString("F6", CultureInfo.InvariantCulture)}|required={requiredSeconds.ToString("F6", CultureInfo.InvariantCulture)}"));

        var reason = Reason(
            $"composed|beats={input.Beats.Count.ToString(CultureInfo.InvariantCulture)}|frames={input.Demo.TotalFrames.ToString(CultureInfo.InvariantCulture)}|fps={framesPerSecond.ToString(CultureInfo.InvariantCulture)}|seconds={totalSeconds.ToString("F6", CultureInfo.InvariantCulture)}|bgmSec={input.MixedBgm.DurationSeconds.ToString("F6", CultureInfo.InvariantCulture)}|voiceSec={voiceTotalSeconds.ToString("F6", CultureInfo.InvariantCulture)}");

        var draft = new CinematicMovieReceipt(
            Schema: CinematicMovieReceipt.SchemaTag,
            StoryAxisTag: CinematicMovieReceipt.LockedStoryAxisTag,
            NativityAxisTag: CinematicMovieReceipt.LockedNativityAxisTag,
            FormatAxisTag: CinematicMovieReceipt.LockedFormatAxisTag,
            BeatCount: input.Beats.Count,
            FramesPerSecond: framesPerSecond,
            TotalFrames: input.Demo.TotalFrames,
            TotalSeconds: totalSeconds,
            RequiredSeconds: requiredSeconds,
            VisualWidthPx: CinematicMovieReceipt.RequiredVisualWidthPx,
            VisualHeightPx: CinematicMovieReceipt.RequiredVisualHeightPx,
            AudioSampleRate: CinematicMovieReceipt.RequiredAudioSampleRate,
            AudioChannelCount: CinematicMovieReceipt.RequiredAudioChannelCount,
            AudioBitDepth: CinematicMovieReceipt.RequiredAudioBitDepth,
            BgmDurationSeconds: input.MixedBgm.DurationSeconds,
            VoiceTotalDurationSeconds: voiceTotalSeconds,
            DemoHashBlake2b: input.Demo.DemoHashBlake2b,
            MixedBgmHashBlake2b: input.MixedBgm.MixedBgmHashBlake2b,
            VoiceVerseMerkleHashBlake2b: voiceMerkle,
            BeatIdMerkleHashBlake2b: beatIdMerkle,
            MovieHashBlake2b: "",
            Reason: reason,
            SignatureHex: "");

        return Sign(draft, d, eExp, n);
    }

    public static CinematicMovieReceipt Sign(
        CinematicMovieReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            MovieHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(CinematicMovieReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.MovieHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.MovieHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    private static byte[] CanonicalJson(CinematicMovieReceipt r)
    {
        var stripped = r with { MovieHashBlake2b = "", SignatureHex = "" };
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

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
