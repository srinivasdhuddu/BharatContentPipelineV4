using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Cognitive;

/// <summary>
/// COGNITIVE-LOCK Phase 11 — Viewer Experience Simulator.
///
/// Tiny attention/perception model that consumes a candidate cinematic
/// (shot length sequence + cut-rate + audio energy proxy) and emits a
/// per-second predicted retention curve plus drop-off points. Pure;
/// same (manifest, seed, model) ⇒ byte-equal samples.
/// </summary>
public sealed record CinematicShot(double DurationSeconds, double NoveltyScore, double AudioEnergy)
{
    public CinematicShot Validated()
    {
        if (DurationSeconds <= 0) throw new ArgumentException("VL.cog.cil.experience shot duration must be > 0");
        if (NoveltyScore < 0 || NoveltyScore > 1) throw new ArgumentException("VL.cog.cil.experience novelty must be in [0,1]");
        if (AudioEnergy < 0 || AudioEnergy > 1) throw new ArgumentException("VL.cog.cil.experience audio must be in [0,1]");
        return this;
    }
}

public sealed record CinematicManifest(IReadOnlyList<CinematicShot> Shots)
{
    public double TotalDurationSeconds => Shots.Sum(s => s.DurationSeconds);
}

public sealed record DropOffPoint(int SecondIndex, int ShotIndex, double Drop, string Reason);

public sealed record RetentionCurve(
    IReadOnlyList<double> Samples,
    double AreaUnder,
    IReadOnlyList<DropOffPoint> DropOffPoints,
    string Reason);

/// <summary>
/// Deterministic per-second decay with shot-novelty injection.
/// Retention[t] is in [0,1]. Each new shot at second tau injects
/// (+novelty_i · 0.20) bounded by 1.0; otherwise per-second decay
/// of 0.01 modulated by audio energy.
/// </summary>
public sealed class RetentionCurveModel : ICognitiveModel<CinematicManifest, RetentionCurve>
{
    private const string Ns = "VL.cog.cil.experience";
    private const double BaseDecayPerSecond = 0.010;
    private const double NoveltyBoost = 0.20;
    private const double DropOffThreshold = 0.05; // ≥ 5% second-over-second drop counts.

    public CognitiveModelVersion Version { get; }

    public RetentionCurveModel()
    {
        var weightsHash = Blake2bHash.Hash(
            Encoding.UTF8.GetBytes(
                $"{Ns}|baseDecay={BaseDecayPerSecond.ToString("R", CultureInfo.InvariantCulture)}|" +
                $"noveltyBoost={NoveltyBoost.ToString("R", CultureInfo.InvariantCulture)}|" +
                $"dropThresh={DropOffThreshold.ToString("R", CultureInfo.InvariantCulture)}"),
            16).Digest;
        Version = new CognitiveModelVersion(
            Name: "retention-curve",
            SemVer: "1.0.0",
            WeightsHash: ToHex(weightsHash),
            TrainedOnSeed: 0);
    }

    public byte[] CanonicalInput(CinematicManifest input)
    {
        if (input is null) throw new ArgumentNullException(nameof(input));
        if (input.Shots.Count == 0) throw new ArgumentException($"{Ns} manifest must have at least one shot");
        foreach (var s in input.Shots) s.Validated();
        var ordered = new
        {
            shots = input.Shots.Select(s => new
            {
                durationSeconds = s.DurationSeconds,
                novelty         = s.NoveltyScore,
                audioEnergy     = s.AudioEnergy,
            }),
        };
        return JsonSerializer.SerializeToUtf8Bytes(ordered);
    }

    public IReadOnlyList<CognitiveCandidate<RetentionCurve>> Score(CinematicManifest input, long seed)
    {
        var curve = ViewerExperienceSimulator.Simulate(input, seed, this);
        // Single-candidate "ranking" — bus surfaces this as Top with
        // empty counterfactual. AreaUnder ∈ [0,1] is the bus score.
        return new[]
        {
            new CognitiveCandidate<RetentionCurve>(
                Value: curve,
                Score: curve.AreaUnder,
                Reasons: new[] { curve.Reason }),
        };
    }

    internal static double DecayFor(double audioEnergy)
        => BaseDecayPerSecond * (1.5 - audioEnergy); // high audio energy slows decay.

    internal static double NoveltyBoostFor(double novelty) => novelty * NoveltyBoost;
    internal static double DropThreshold => DropOffThreshold;

    private static string ToHex(byte[] b)
    {
        var sb = new StringBuilder(b.Length * 2);
        foreach (var x in b) sb.Append(x.ToString("x2", CultureInfo.InvariantCulture));
        return sb.ToString();
    }
}

public static class ViewerExperienceSimulator
{
    private const string Ns = "VL.cog.cil.experience.sim";

    /// <summary>
    /// Pure simulator. Total seconds is ceil(sum(shot durations)).
    /// retention[0] = 1.0; per-second decay; on the second a new shot
    /// starts the novelty boost is added. Drop-off points are seconds
    /// where retention[t] - retention[t+1] ≥ DropOffThreshold.
    /// </summary>
    public static RetentionCurve Simulate(CinematicManifest manifest, long seed, RetentionCurveModel model)
    {
        if (manifest is null) throw new ArgumentNullException(nameof(manifest));
        if (manifest.Shots.Count == 0) throw new ArgumentException($"{Ns} manifest must have at least one shot");
        foreach (var s in manifest.Shots) s.Validated();

        // Seed gives a deterministic ±0.01 jitter to per-second decay
        // so identical (manifest, seed) ⇒ byte-equal curve while
        // different seeds yield slightly different curves.
        var jitterBytes = BitConverter.GetBytes(seed);
        var jitterHash = Blake2bHash.Hash(jitterBytes, 4).Digest;
        double jitter = ((BitConverter.ToInt32(jitterHash, 0) / (double)int.MaxValue)) * 0.005; // [-0.005, +0.005]

        int totalSec = (int)Math.Ceiling(manifest.TotalDurationSeconds);
        if (totalSec < 1) totalSec = 1;
        var samples = new double[totalSec + 1];
        samples[0] = 1.0;

        // Map: which shot starts at each second boundary?
        var shotStartAt = new int[totalSec + 1];
        for (int i = 0; i < shotStartAt.Length; i++) shotStartAt[i] = -1;
        double cursor = 0;
        for (int i = 0; i < manifest.Shots.Count; i++)
        {
            int sec = (int)Math.Floor(cursor);
            if (sec >= 0 && sec < shotStartAt.Length && shotStartAt[sec] < 0) shotStartAt[sec] = i;
            cursor += manifest.Shots[i].DurationSeconds;
        }

        // Find the active shot at each second for audio-modulated decay.
        var activeShot = new int[totalSec + 1];
        cursor = 0;
        int idx = 0;
        for (int t = 0; t <= totalSec; t++)
        {
            while (idx < manifest.Shots.Count - 1 && cursor + manifest.Shots[idx].DurationSeconds <= t)
            {
                cursor += manifest.Shots[idx].DurationSeconds;
                idx++;
            }
            activeShot[t] = idx;
        }

        for (int t = 1; t <= totalSec; t++)
        {
            var shot = manifest.Shots[activeShot[t - 1]];
            double decay = RetentionCurveModel.DecayFor(shot.AudioEnergy) + jitter;
            if (decay < 0) decay = 0;
            double next = samples[t - 1] - decay;
            // Novelty injection if a new shot starts at second t.
            if (shotStartAt[t] >= 0)
            {
                next += RetentionCurveModel.NoveltyBoostFor(manifest.Shots[shotStartAt[t]].NoveltyScore);
            }
            if (next < 0) next = 0;
            if (next > 1) next = 1;
            samples[t] = next;
        }

        // Drop-off points: where the per-second drop exceeds threshold.
        var drops = new List<DropOffPoint>();
        for (int t = 1; t <= totalSec; t++)
        {
            double drop = samples[t - 1] - samples[t];
            if (drop >= RetentionCurveModel.DropThreshold)
            {
                int shotIdx = activeShot[t - 1];
                drops.Add(new DropOffPoint(
                    SecondIndex: t,
                    ShotIndex:   shotIdx,
                    Drop:        drop,
                    Reason:      $"{Ns}.dropoff t={t} shot={shotIdx} drop={drop:F4}"));
            }
        }

        // AreaUnder normalised to [0,1] by the timeline length.
        double area = 0;
        for (int t = 0; t < samples.Length - 1; t++) area += 0.5 * (samples[t] + samples[t + 1]);
        area /= Math.Max(1, samples.Length - 1);
        if (area < 0) area = 0;
        if (area > 1) area = 1;

        return new RetentionCurve(
            Samples: samples,
            AreaUnder: area,
            DropOffPoints: drops,
            Reason: $"{Ns} totalSec={totalSec} shots={manifest.Shots.Count} area={area:F4} drops={drops.Count} seed={seed} jitter={jitter:F6}");
    }
}
