// Phase A4 — Deterministic placeholder container.
//
// When ffmpeg is absent we still need byte-deterministic "container"
// bytes so VideoArtifact can be signed. We do NOT emit a fake MP4
// header (would mislead reviewers). Instead we emit a tagged binary
// envelope that any text editor can read:
//
//   "BCP-PLACEHOLDER-MP4\n" +
//   "JOB:<jobId>\n" + "CLIP:<clipId>\n" + "UTC:<iso>\n" +
//   "FPS:<fps>\nWIDTH:<w>\nHEIGHT:<h>\nFRAMES:<n>\n" +
//   "SAMPLE_RATE:<r>\nSAMPLE_COUNT:<c>\n" +
//   "AUDIO_HASH:<hex>\n" +
//   foreach frame: "FRAME_<idx>:<hex>\n"
//
// Reviewers immediately see "this is the deterministic-placeholder
// path, no real ffmpeg ran here".
//
// Ns: cinema.rcos.runtime.mux.placeholder

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace SharedLibrary.Intelligence.Runtime.Mux.V1;

public static class DeterministicPlaceholderContainer
{
    public const string Ns = "cinema.rcos.runtime.mux.placeholder";
    public const string Tag = "BCP-PLACEHOLDER-MP4";

    public static byte[] Build(
        string jobId, string clipId, string utcIso,
        int fps, int width, int height, int frameCount,
        int sampleRateHz, int sampleCount,
        string audioHashHex, IReadOnlyList<string> frameHashesHex)
    {
        if (frameHashesHex is null) throw new ArgumentNullException(nameof(frameHashesHex));
        if (frameHashesHex.Count != frameCount)
            throw new ArgumentException($"{Ns}|frame-hash-count-mismatch:{frameHashesHex.Count}!={frameCount}");
        using var ms = new MemoryStream();
        void Write(string s) => ms.Write(Encoding.UTF8.GetBytes(s));
        Write(Tag + "\n");
        Write($"JOB:{jobId}\n");
        Write($"CLIP:{clipId}\n");
        Write($"UTC:{utcIso}\n");
        Write($"FPS:{fps.ToString(CultureInfo.InvariantCulture)}\n");
        Write($"WIDTH:{width.ToString(CultureInfo.InvariantCulture)}\n");
        Write($"HEIGHT:{height.ToString(CultureInfo.InvariantCulture)}\n");
        Write($"FRAMES:{frameCount.ToString(CultureInfo.InvariantCulture)}\n");
        Write($"SAMPLE_RATE:{sampleRateHz.ToString(CultureInfo.InvariantCulture)}\n");
        Write($"SAMPLE_COUNT:{sampleCount.ToString(CultureInfo.InvariantCulture)}\n");
        Write($"AUDIO_HASH:{audioHashHex}\n");
        for (int i = 0; i < frameHashesHex.Count; i++)
            Write($"FRAME_{i.ToString(CultureInfo.InvariantCulture)}:{frameHashesHex[i]}\n");
        return ms.ToArray();
    }
}
