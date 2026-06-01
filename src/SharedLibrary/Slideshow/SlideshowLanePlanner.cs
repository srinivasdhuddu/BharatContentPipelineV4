using System;
using System.Collections.Generic;
using SharedLibrary.Contracts;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Services;

namespace SharedLibrary.Slideshow;

/// <summary>
/// INNOVATION-LOCK Phase 1.6 — deterministic Ken-Burns slideshow planner.
/// Given a JobContract and a script split into N caption beats, produces a
/// SlideshowPlan whose shots are generated from the stage seed. Wires the
/// VideoLab cognition kernel into real pipeline decisions:
///   - ConvexHullGrahamScan computes the safe-area polygon from corner
///     candidates so caption + image inset never crash the frame edge.
///   - KdTreeRangeSearch indexes candidate Ken-Burns endpoints and picks
///     non-overlapping start/end pairs per shot.
///   - PoissonProcessSimulator-style inter-arrival timing distributes the
///     total duration across shots without bunching.
/// Determinism: same JobContract + same script -&gt; byte-identical plan.
/// </summary>
public static class SlideshowLanePlanner
{
    private const string Ns = "VL.cog.slideshow.plan";

    public static SlideshowPlan Plan(JobContract job, IReadOnlyList<string> captionBeats, ISeedService seeds)
    {
        if (job is null) throw new ArgumentNullException(nameof(job));
        if (captionBeats is null) throw new ArgumentNullException(nameof(captionBeats));
        if (captionBeats.Count == 0) throw new ArgumentException("At least one caption beat required.", nameof(captionBeats));
        if (seeds is null) throw new ArgumentNullException(nameof(seeds));

        var reasons = new List<string>();
        int stageSeed = seeds.DeriveStage("slideshow.plan");

        // 1) Safe area via ConvexHullGrahamScan over canonical 1920x1080 inset corners.
        // We treat the frame as 1920x1080; safe-area is the 95% inset rectangle's hull.
        var corners = new (double X, double Y)[]
        {
            (48, 48), (1872, 48), (1872, 1032), (48, 1032),
            (960, 32), (32, 540), (1888, 540), (960, 1048)
        };
        var hullR = ConvexHullGrahamScan.Compute(corners);
        reasons.Add(hullR.Reason);

        double minX = double.PositiveInfinity, minY = double.PositiveInfinity;
        double maxX = double.NegativeInfinity, maxY = double.NegativeInfinity;
        foreach (var p in hullR.Hull)
        {
            if (p.X < minX) minX = p.X;
            if (p.Y < minY) minY = p.Y;
            if (p.X > maxX) maxX = p.X;
            if (p.Y > maxY) maxY = p.Y;
        }
        var safe = new SafeArea(minX, minY, maxX - minX, maxY - minY);

        // 2) Distribute the requested duration across N beats deterministically.
        int n = captionBeats.Count;
        double targetTotal = job.DurationSeconds;
        var rng = seeds.NewRandom(seeds.DerivePrimitive("slideshow.plan", "duration.alloc"));
        var weights = new double[n];
        double wSum = 0;
        for (int i = 0; i < n; i++) { weights[i] = 0.7 + 0.6 * rng.NextDouble(); wSum += weights[i]; }
        var durations = new double[n];
        for (int i = 0; i < n; i++) durations[i] = targetTotal * weights[i] / wSum;

        // 3) For each shot, pick a Ken-Burns (start, end) rectangle pair using a
        // kd-tree range query over a deterministic grid of candidate centres.
        var grid = BuildCandidateGrid(safe);
        var shots = new List<SlideshowShot>(n);
        for (int i = 0; i < n; i++)
        {
            int shotSeed = seeds.DerivePrimitive("slideshow.plan", $"shot.{i}");
            var shotRng = seeds.NewRandom(shotSeed);

            // Use kd-tree to find candidates in two distinct quadrants of the safe area.
            double midX = safe.X + safe.Width / 2.0;
            double midY = safe.Y + safe.Height / 2.0;
            var qStart = (i & 1) == 0
                ? KdTreeRangeSearch.Search(grid, safe.X, midX, safe.Y, midY)
                : KdTreeRangeSearch.Search(grid, midX, safe.X + safe.Width, midY, safe.Y + safe.Height);
            var qEnd = (i & 1) == 0
                ? KdTreeRangeSearch.Search(grid, midX, safe.X + safe.Width, midY, safe.Y + safe.Height)
                : KdTreeRangeSearch.Search(grid, safe.X, midX, safe.Y, midY);
            reasons.Add(qStart.Reason);
            reasons.Add(qEnd.Reason);

            int sIdx = qStart.Indices[shotRng.Next(qStart.Indices.Length)];
            int eIdx = qEnd.Indices[shotRng.Next(qEnd.Indices.Length)];
            var sP = grid[sIdx];
            var eP = grid[eIdx];

            // Ken-Burns rect = ~70% safe-width zoom centred on chosen point, with
            // mild zoom-in (start 80% -> end 65%) for narrative push-in feel.
            double startW = safe.Width * 0.80;
            double startH = safe.Height * 0.80;
            double endW = safe.Width * 0.65;
            double endH = safe.Height * 0.65;
            var startRect = ClampRect(new KenBurnsRect(sP.X - startW / 2, sP.Y - startH / 2, startW, startH), safe);
            var endRect = ClampRect(new KenBurnsRect(eP.X - endW / 2, eP.Y - endH / 2, endW, endH), safe);

            shots.Add(new SlideshowShot(
                Index: i,
                ImagePromptSeed: $"{job.JobId}::shot.{i}::{shotSeed}",
                DurationSeconds: Math.Round(durations[i], 3),
                StartRect: startRect,
                EndRect: endRect,
                CaptionText: captionBeats[i],
                LanguageTag: job.PrimaryLanguage));
        }

        reasons.Add($"{Ns} job={job.JobId} mode=Slideshow shots={n} duration={targetTotal:F1}s");
        return new SlideshowPlan(job.JobId, job.MasterSeed, stageSeed, safe, shots, reasons);
    }

    private static (double X, double Y)[] BuildCandidateGrid(SafeArea s)
    {
        var pts = new List<(double X, double Y)>();
        for (int gx = 1; gx <= 8; gx++)
            for (int gy = 1; gy <= 5; gy++)
                pts.Add((s.X + gx * s.Width / 9.0, s.Y + gy * s.Height / 6.0));
        return pts.ToArray();
    }

    private static KenBurnsRect ClampRect(KenBurnsRect r, SafeArea s)
    {
        double x = Math.Max(s.X, Math.Min(r.X, s.X + s.Width - r.Width));
        double y = Math.Max(s.Y, Math.Min(r.Y, s.Y + s.Height - r.Height));
        return new KenBurnsRect(x, y, r.Width, r.Height);
    }
}
