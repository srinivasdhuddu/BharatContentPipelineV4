// Bharat Cinema OS · Tier 6.5 · E37 DCA engine.
//
// Deterministic camera-attention scheduler:
//   intensity → primary state via threshold bands
//   |delta| ≥ 0.40  → CrashPush override
//   |delta| ≥ 0.20 (+ ascending sign) → TrackingFollow override
//
// HoldDurationMs from intensity (low intensity = long hold; high = short cut).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.Brf.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Dca.V1;

public static class DcaAttentionScheduler
{
    public const string Ns = "cinema.dca.camera.attention.schedule";

    // Closed-form intensity bands.
    public const double BandWide     = 0.20;
    public const double BandMedium   = 0.45;
    public const double BandClose    = 0.70;
    public const double BandXClose   = 0.85;
    public const double DeltaCrash   = 0.40;
    public const double DeltaTrack   = 0.20;
    public const long   HoldShortest = 250;
    public const long   HoldLongest  = 8_000;

    public static CameraAttentionSchedule Schedule(
        string movieId,
        IReadOnlyList<AttentionBeat> beats,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrWhiteSpace(movieId)) throw new InvalidOperationException(Reason("movie-id-blank"));
        if (beats is null || beats.Count == 0) throw new InvalidOperationException(Reason("beats-empty"));
        if (beats.Count > CameraAttentionSchedule.MaxCueCount)
            throw new InvalidOperationException(Reason($"beat-count-too-many|{beats.Count}"));

        // Validate + canonical sort by BeatId.
        var seen = new HashSet<long>();
        foreach (var b in beats)
        {
            if (b is null) throw new InvalidOperationException(Reason("beat-null"));
            if (b.BeatId < 0) throw new InvalidOperationException(Reason($"beat-id-negative|{b.BeatId}"));
            if (!seen.Add(b.BeatId)) throw new InvalidOperationException(Reason($"beat-id-duplicate|{b.BeatId}"));
            if (!Enum.IsDefined(typeof(LokaAnchorId), b.AnchorRef)) throw new InvalidOperationException(Reason($"anchor-undef|{b.AnchorRef}"));
            if (b.AnchorOrdinal != (int)b.AnchorRef) throw new InvalidOperationException(Reason($"anchor-ordinal|{b.AnchorRef}|{b.AnchorOrdinal}"));
            if (double.IsNaN(b.EmotionalIntensity) || double.IsInfinity(b.EmotionalIntensity))
                throw new InvalidOperationException(Reason($"intensity-not-finite|{b.EmotionalIntensity}"));
            if (b.EmotionalIntensity < AttentionBeat.IntensityMin || b.EmotionalIntensity > AttentionBeat.IntensityMax)
                throw new InvalidOperationException(Reason($"intensity-oor|{b.EmotionalIntensity}"));
            if (double.IsNaN(b.PressureDelta) || double.IsInfinity(b.PressureDelta))
                throw new InvalidOperationException(Reason($"delta-not-finite|{b.PressureDelta}"));
            if (b.PressureDelta < AttentionBeat.DeltaMin || b.PressureDelta > AttentionBeat.DeltaMax)
                throw new InvalidOperationException(Reason($"delta-oor|{b.PressureDelta}"));
        }
        var sorted = beats.OrderBy(b => b.BeatId).ToList();

        var cues = sorted.Select(b =>
        {
            var state = PickState(b.EmotionalIntensity, b.PressureDelta);
            var hold  = ComputeHold(b.EmotionalIntensity);
            return new AttentionCue(b.BeatId, state, (int)state, b.EmotionalIntensity, b.PressureDelta, hold);
        }).ToList();

        var stateHistogram = cues
            .GroupBy(c => c.StateOrdinal).OrderBy(g => g.Key)
            .Select(g => $"s{g.Key}={g.Count()}")
            .ToList();
        var reasons = new List<string>
        {
            $"{Ns}/movie={movieId}|cues={cues.Count}",
            $"{Ns}/bands=wide<{BandWide:F2}<med<{BandMedium:F2}<close<{BandClose:F2}<xclose<{BandXClose:F2}",
            $"{Ns}/states=[{string.Join(",", stateHistogram)}]",
        };

        var draft = new CameraAttentionSchedule(
            Schema:                  CameraAttentionSchedule.SchemaTag,
            MovieId:                 movieId,
            Cues:                    cues,
            ReasonTrace:             reasons,
            ScheduleHashBlake2bHex:  "",
            SignatureHex:            "");
        var hash = Blake2bHash.Hash(Canonical(draft), 32);
        var msg  = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig  = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            ScheduleHashBlake2bHex = Convert.ToHexString(hash.Digest),
            SignatureHex           = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static CameraAttentionState PickState(double intensity, double delta)
    {
        var absDelta = Math.Abs(delta);
        if (absDelta >= DeltaCrash) return CameraAttentionState.CrashPush;
        if (absDelta >= DeltaTrack && delta > 0) return CameraAttentionState.TrackingFollow;

        return intensity switch
        {
            <  BandWide    => CameraAttentionState.WideEstablish,
            <  BandMedium  => CameraAttentionState.Medium,
            <  BandClose   => CameraAttentionState.Close,
            <  BandXClose  => CameraAttentionState.ExtremeClose,
            _              => CameraAttentionState.Insert,
        };
    }

    public static long ComputeHold(double intensity)
    {
        // Linear inverse: i=0 → HoldLongest, i=1 → HoldShortest.
        var clamped = Math.Clamp(intensity, 0.0, 1.0);
        var hold = HoldLongest - (long)Math.Round(clamped * (HoldLongest - HoldShortest));
        return Math.Max(AttentionCue.HoldMin, Math.Min(AttentionCue.HoldMax, hold));
    }

    public static bool Verify(CameraAttentionSchedule s, BigInteger eExp, BigInteger n)
    {
        if (s is null) return false;
        if (s.Schema != CameraAttentionSchedule.SchemaTag) return false;
        if (string.IsNullOrWhiteSpace(s.MovieId)) return false;
        if (s.Cues is null || s.Cues.Count < CameraAttentionSchedule.MinCueCount) return false;
        if (s.Cues.Count > CameraAttentionSchedule.MaxCueCount) return false;
        if (s.ReasonTrace is null || s.ReasonTrace.Count < CameraAttentionSchedule.MinReasonTraceCount) return false;
        long prev = -1;
        foreach (var c in s.Cues)
        {
            if (!Enum.IsDefined(typeof(CameraAttentionState), c.State)) return false;
            if (c.StateOrdinal != (int)c.State) return false;
            if (c.BeatId <= prev) return false;
            if (c.HoldDurationMs < AttentionCue.HoldMin || c.HoldDurationMs > AttentionCue.HoldMax) return false;
            // Re-derive state to confirm engine self-consistency.
            if (PickState(c.EmotionalIntensity, c.PressureDelta) != c.State) return false;
            if (ComputeHold(c.EmotionalIntensity) != c.HoldDurationMs) return false;
            prev = c.BeatId;
        }
        var draft = s with { ScheduleHashBlake2bHex = "", SignatureHex = "" };
        var hash  = Blake2bHash.Hash(Canonical(draft), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), s.ScheduleHashBlake2bHex, StringComparison.Ordinal)) return false;
        if (!BigInteger.TryParse(s.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        return msg == BigInteger.ModPow(sig, eExp, n);
    }

    private static byte[] Canonical(CameraAttentionSchedule s)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("schema", s.Schema);
            w.WriteString("movie",  s.MovieId);
            w.WriteStartArray("c");
            foreach (var c in s.Cues)
            {
                w.WriteStartArray();
                w.WriteNumberValue(c.BeatId);
                w.WriteNumberValue(c.StateOrdinal);
                w.WriteNumberValue(c.EmotionalIntensity);
                w.WriteNumberValue(c.PressureDelta);
                w.WriteNumberValue(c.HoldDurationMs);
                w.WriteEndArray();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
