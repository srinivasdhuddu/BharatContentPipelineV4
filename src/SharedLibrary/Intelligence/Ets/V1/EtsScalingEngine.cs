// Bharat Cinema OS · Tier 6.5 · E46 ETS scaling engine.
//
// Scale curve: piecewise-linear in intensity.
//   i ∈ [0.00, 0.20] → Scale = 0.5 + 1.5 * (i/0.20)        // contracted → normal
//   i ∈ [0.20, 0.85] → Scale = 1.0 + (i - 0.20) / 0.65 * 1.5   // 1.0 → 2.5
//   i ∈ [0.85, 1.00] → Scale = 2.5 + (i - 0.85) / 0.15 * 1.5   // 2.5 → 4.0

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Ets.V1;

public static class EtsScalingEngine
{
    public const string Ns = "cinema.ets.timeline";

    public static double ScaleForIntensity(double intensity)
    {
        var i = Math.Clamp(intensity, 0.0, 1.0);
        double s = i switch
        {
            <= 0.20 => 0.5 + 2.5 * i,                              // 0.5 → 1.0
            <= 0.85 => 1.0 + (i - 0.20) / 0.65 * 1.5,              // 1.0 → 2.5
            _       => 2.5 + (i - 0.85) / 0.15 * 1.5,              // 2.5 → 4.0
        };
        return Math.Clamp(s, TimeScaleBand.ScaleMin, TimeScaleBand.ScaleMax);
    }

    public static EtsTimeline Compose(
        string movieId,
        IReadOnlyList<(long beatId, double intensity, double wallclockMs)> beats,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrWhiteSpace(movieId)) throw new InvalidOperationException(Reason("movie-id-blank"));
        if (beats is null || beats.Count < EtsTimeline.MinBandCount)
            throw new InvalidOperationException(Reason($"beat-count|{beats?.Count ?? 0}"));
        if (beats.Count > EtsTimeline.MaxBandCount)
            throw new InvalidOperationException(Reason($"beat-count-too-many|{beats.Count}"));

        var seen = new HashSet<long>();
        foreach (var (id, intensity, wc) in beats)
        {
            if (id < 0) throw new InvalidOperationException(Reason($"beat-id-negative|{id}"));
            if (!seen.Add(id)) throw new InvalidOperationException(Reason($"beat-id-duplicate|{id}"));
            if (double.IsNaN(intensity) || double.IsInfinity(intensity))
                throw new InvalidOperationException(Reason($"intensity-not-finite|{intensity}"));
            if (intensity < 0.0 || intensity > 1.0)
                throw new InvalidOperationException(Reason($"intensity-oor|{intensity}"));
            if (double.IsNaN(wc) || double.IsInfinity(wc))
                throw new InvalidOperationException(Reason($"wallclock-not-finite|{wc}"));
            if (wc < TimeScaleBand.WallclockMin || wc > TimeScaleBand.WallclockMax)
                throw new InvalidOperationException(Reason($"wallclock-oor|{wc}"));
        }

        var sorted = beats.OrderBy(t => t.beatId).ToList();
        var bands = new List<TimeScaleBand>(sorted.Count);
        double totalWc = 0, totalDil = 0;
        foreach (var (id, intensity, wc) in sorted)
        {
            var scale = ScaleForIntensity(intensity);
            var dil   = wc * scale;
            bands.Add(new TimeScaleBand(id, intensity, wc, dil, scale));
            totalWc  += wc;
            totalDil += dil;
        }

        var reasons = new List<string>
        {
            $"{Ns}/movie={movieId}|bands={bands.Count}",
            $"{Ns}/totals=wallclock={totalWc:F1}ms|dilated={totalDil:F1}ms",
            $"{Ns}/ratio={(totalWc > 0 ? totalDil / totalWc : 0):F3}",
        };

        var draft = new EtsTimeline(
            Schema:                 EtsTimeline.SchemaTag,
            MovieId:                movieId,
            Bands:                  bands,
            TotalWallclockMs:       totalWc,
            TotalDilatedMs:         totalDil,
            ReasonTrace:            reasons,
            TimelineHashBlake2bHex: "",
            SignatureHex:           "");
        var hash = Blake2bHash.Hash(Canonical(draft), 32);
        var msg  = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig  = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            TimelineHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex           = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(EtsTimeline t, BigInteger eExp, BigInteger n)
    {
        if (t is null) return false;
        if (t.Schema != EtsTimeline.SchemaTag) return false;
        if (string.IsNullOrWhiteSpace(t.MovieId)) return false;
        if (t.Bands is null || t.Bands.Count < EtsTimeline.MinBandCount) return false;
        if (t.Bands.Count > EtsTimeline.MaxBandCount) return false;
        if (t.ReasonTrace is null || t.ReasonTrace.Count < EtsTimeline.MinReasonTraceCount) return false;
        long prev = -1;
        double recomputedWc = 0, recomputedDil = 0;
        foreach (var b in t.Bands)
        {
            if (b.BeatId <= prev) return false;
            if (b.Scale < TimeScaleBand.ScaleMin || b.Scale > TimeScaleBand.ScaleMax) return false;
            if (Math.Abs(ScaleForIntensity(b.EmotionalIntensity) - b.Scale) > 1e-9) return false;
            if (Math.Abs(b.WallclockMs * b.Scale - b.DilatedScreenTimeMs) > 1e-6) return false;
            recomputedWc  += b.WallclockMs;
            recomputedDil += b.DilatedScreenTimeMs;
            prev = b.BeatId;
        }
        if (Math.Abs(recomputedWc - t.TotalWallclockMs) > 1e-6) return false;
        if (Math.Abs(recomputedDil - t.TotalDilatedMs) > 1e-6) return false;
        var draft = t with { TimelineHashBlake2bHex = "", SignatureHex = "" };
        var hash  = Blake2bHash.Hash(Canonical(draft), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), t.TimelineHashBlake2bHex, StringComparison.Ordinal)) return false;
        if (!BigInteger.TryParse(t.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        return msg == BigInteger.ModPow(sig, eExp, n);
    }

    private static byte[] Canonical(EtsTimeline t)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema", t.Schema);
            w.WriteString("movie",  t.MovieId);
            w.WriteStartArray("b");
            foreach (var b in t.Bands)
            {
                w.WriteStartArray();
                w.WriteNumberValue(b.BeatId);
                w.WriteNumberValue(b.EmotionalIntensity);
                w.WriteNumberValue(b.WallclockMs);
                w.WriteNumberValue(b.DilatedScreenTimeMs);
                w.WriteNumberValue(b.Scale);
                w.WriteEndArray();
            }
            w.WriteEndArray();
            w.WriteNumber("twc",  t.TotalWallclockMs);
            w.WriteNumber("tdil", t.TotalDilatedMs);
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
