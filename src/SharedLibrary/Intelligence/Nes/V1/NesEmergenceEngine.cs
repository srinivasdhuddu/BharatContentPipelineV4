// Bharat Cinema OS · Tier 6.5 · E43 NES emergence engine.
//
// Algorithm (deterministic, closed form):
//   1. Setup = first sample.
//   2. Disturbance = first frame where pressure crosses +0.15.
//   3. Rising = each frame where pressure increases monotonically above the
//      previous local minimum AND |Δ| ≥ 0.10 (max 1 Rising per 30-frame window).
//   4. Climax = global argmax of |Pressure|.
//   5. Falling = mirror of Rising on the descending half (after Climax).
//   6. Resolution = first post-Climax frame where |Pressure| ≤ 0.10.
//   7. Tag = last sample.
//
// Cumulative intensity = Σ|Δ| up to that frame.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Nes.V1;

public static class NesEmergenceEngine
{
    public const string Ns = "cinema.nes.story.arc";

    public const double DisturbanceThreshold = 0.15;
    public const double RisingMinDelta       = 0.10;
    public const long   RisingWindowFrames   = 30;
    public const double ResolutionThreshold  = 0.10;

    public static EmergentStoryArc Emerge(
        string movieId,
        IReadOnlyList<PressureSample> samples,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrWhiteSpace(movieId)) throw new InvalidOperationException(Reason("movie-id-blank"));
        if (samples is null || samples.Count < 3) throw new InvalidOperationException(Reason($"samples-too-few|{samples?.Count ?? 0}"));
        if (samples.Count > 100_000) throw new InvalidOperationException(Reason($"samples-too-many|{samples.Count}"));

        // Validate + enforce strictly increasing FrameIndex.
        long prev = -1;
        foreach (var s in samples)
        {
            if (s is null) throw new InvalidOperationException(Reason("sample-null"));
            if (s.FrameIndex < 0) throw new InvalidOperationException(Reason($"frame-negative|{s.FrameIndex}"));
            if (s.FrameIndex <= prev) throw new InvalidOperationException(Reason($"frame-not-ascending|{s.FrameIndex}"));
            if (double.IsNaN(s.Pressure) || double.IsInfinity(s.Pressure))
                throw new InvalidOperationException(Reason($"pressure-not-finite|{s.Pressure}"));
            if (s.Pressure < PressureSample.PressureMin || s.Pressure > PressureSample.PressureMax)
                throw new InvalidOperationException(Reason($"pressure-oor|{s.Pressure}"));
            prev = s.FrameIndex;
        }

        // Cumulative |Δ|.
        var cum = new double[samples.Count];
        for (int i = 1; i < samples.Count; i++)
            cum[i] = cum[i - 1] + Math.Abs(samples[i].Pressure - samples[i - 1].Pressure);

        var beats = new List<EmergentBeat>();
        long beatIdx = 0;
        void Emit(int sampleIdx, NarrativeBeatKind kind) =>
            beats.Add(new EmergentBeat(beatIdx++, samples[sampleIdx].FrameIndex, kind, (int)kind,
                samples[sampleIdx].Pressure, cum[sampleIdx]));

        // 1. Setup.
        Emit(0, NarrativeBeatKind.Setup);

        // Find global Climax = argmax |Pressure|, deterministic earliest tie.
        int climaxIdx = 0;
        double climaxAbs = Math.Abs(samples[0].Pressure);
        for (int i = 1; i < samples.Count; i++)
        {
            var a = Math.Abs(samples[i].Pressure);
            if (a > climaxAbs) { climaxAbs = a; climaxIdx = i; }
        }

        // 2. Disturbance: first crossing of |P| ≥ DisturbanceThreshold after Setup.
        int? disturbanceIdx = null;
        for (int i = 1; i < climaxIdx; i++)
        {
            if (Math.Abs(samples[i].Pressure) >= DisturbanceThreshold) { disturbanceIdx = i; break; }
        }
        if (disturbanceIdx is int di && di != 0) Emit(di, NarrativeBeatKind.Disturbance);

        // 3. Rising: between disturbance (or 1) and climax, mark monotonic ascents.
        int risingStart = disturbanceIdx ?? 1;
        long lastRisingFrame = long.MinValue;
        for (int i = risingStart + 1; i < climaxIdx; i++)
        {
            var dp = Math.Abs(samples[i].Pressure) - Math.Abs(samples[i - 1].Pressure);
            if (dp >= RisingMinDelta && samples[i].FrameIndex - lastRisingFrame >= RisingWindowFrames)
            {
                Emit(i, NarrativeBeatKind.Rising);
                lastRisingFrame = samples[i].FrameIndex;
            }
        }

        // 4. Climax (must be distinct from setup/tag).
        if (climaxIdx != 0 && climaxIdx != samples.Count - 1)
            Emit(climaxIdx, NarrativeBeatKind.Climax);

        // 5. Falling: descents after climax.
        long lastFallingFrame = long.MinValue;
        for (int i = climaxIdx + 1; i < samples.Count - 1; i++)
        {
            var dp = Math.Abs(samples[i - 1].Pressure) - Math.Abs(samples[i].Pressure);
            if (dp >= RisingMinDelta && samples[i].FrameIndex - lastFallingFrame >= RisingWindowFrames)
            {
                Emit(i, NarrativeBeatKind.Falling);
                lastFallingFrame = samples[i].FrameIndex;
            }
        }

        // 6. Resolution: first post-climax frame where |P| ≤ ResolutionThreshold.
        for (int i = climaxIdx + 1; i < samples.Count - 1; i++)
        {
            if (Math.Abs(samples[i].Pressure) <= ResolutionThreshold)
            {
                Emit(i, NarrativeBeatKind.Resolution);
                break;
            }
        }

        // 7. Tag = last sample.
        Emit(samples.Count - 1, NarrativeBeatKind.Tag);

        if (beats.Count < EmergentStoryArc.MinBeatCount)
            throw new InvalidOperationException(Reason($"beats-emerged-too-few|{beats.Count}"));
        if (beats.Count > EmergentStoryArc.MaxBeatCount)
            throw new InvalidOperationException(Reason($"beats-emerged-too-many|{beats.Count}"));

        var hist = beats.GroupBy(b => b.KindOrdinal).OrderBy(g => g.Key)
            .Select(g => $"k{g.Key}={g.Count()}").ToList();
        var reasons = new List<string>
        {
            $"{Ns}/movie={movieId}|samples={samples.Count}|beats={beats.Count}",
            $"{Ns}/climax=frame{samples[climaxIdx].FrameIndex}|p={samples[climaxIdx].Pressure:F3}",
            $"{Ns}/kinds=[{string.Join(",", hist)}]",
        };

        var draft = new EmergentStoryArc(
            Schema:             EmergentStoryArc.SchemaTag,
            MovieId:            movieId,
            SampleCount:        samples.Count,
            Beats:              beats,
            ReasonTrace:        reasons,
            ArcHashBlake2bHex:  "",
            SignatureHex:       "");
        var hash = Blake2bHash.Hash(Canonical(draft), 32);
        var msg  = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig  = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            ArcHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex      = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(EmergentStoryArc a, BigInteger eExp, BigInteger n)
    {
        if (a is null) return false;
        if (a.Schema != EmergentStoryArc.SchemaTag) return false;
        if (string.IsNullOrWhiteSpace(a.MovieId)) return false;
        if (a.Beats is null || a.Beats.Count < EmergentStoryArc.MinBeatCount) return false;
        if (a.Beats.Count > EmergentStoryArc.MaxBeatCount) return false;
        if (a.ReasonTrace is null || a.ReasonTrace.Count < EmergentStoryArc.MinReasonTraceCount) return false;
        long prevBeat = -1; long prevFrame = -1;
        foreach (var b in a.Beats)
        {
            if (!Enum.IsDefined(typeof(NarrativeBeatKind), b.Kind)) return false;
            if (b.KindOrdinal != (int)b.Kind) return false;
            if (b.BeatIndex != prevBeat + 1) return false;
            if (b.FrameIndex < prevFrame) return false;  // monotonic non-decreasing frames
            prevBeat = b.BeatIndex; prevFrame = b.FrameIndex;
        }
        // First beat must be Setup; last must be Tag.
        if (a.Beats[0].Kind != NarrativeBeatKind.Setup) return false;
        if (a.Beats[^1].Kind != NarrativeBeatKind.Tag) return false;
        var draft = a with { ArcHashBlake2bHex = "", SignatureHex = "" };
        var hash  = Blake2bHash.Hash(Canonical(draft), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), a.ArcHashBlake2bHex, StringComparison.Ordinal)) return false;
        if (!BigInteger.TryParse(a.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        return msg == BigInteger.ModPow(sig, eExp, n);
    }

    private static byte[] Canonical(EmergentStoryArc a)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema",  a.Schema);
            w.WriteString("movie",   a.MovieId);
            w.WriteNumber("samples", a.SampleCount);
            w.WriteStartArray("b");
            foreach (var b in a.Beats)
            {
                w.WriteStartArray();
                w.WriteNumberValue(b.BeatIndex);
                w.WriteNumberValue(b.FrameIndex);
                w.WriteNumberValue(b.KindOrdinal);
                w.WriteNumberValue(b.PressureAtBeat);
                w.WriteNumberValue(b.CumulativeIntensity);
                w.WriteEndArray();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
