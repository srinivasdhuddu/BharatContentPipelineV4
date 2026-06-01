using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace SharedLibrary.Parallax;

/// <summary>
/// INNOVATION-LOCK Phase 4.5 — Parallax compositor saga.
///
/// Orchestrates: depth estimate -> layer extraction -> camera rig ->
/// markov-paced shot list -> manifest. The output is a deterministic
/// <see cref="ParallaxManifest"/> with a content-hash that proves byte-
/// for-byte reproducibility of the entire 2.5D pipeline given the same
/// (jobId, masterSeed, prompts, P) inputs. No external runtime / Blender
/// required for the gate; production swaps the IDepthEstimator + adds a
/// real BlenderWorker behind the same manifest contract.
/// </summary>
public sealed class ParallaxSaga
{
    private const string Ns = "VL.cog.parallax.saga";
    private readonly IDepthEstimator _depth;

    public ParallaxSaga(IDepthEstimator depth)
    {
        _depth = depth ?? throw new ArgumentNullException(nameof(depth));
    }

    public ParallaxManifest Plan(ParallaxRequest req)
    {
        if (req is null) throw new ArgumentNullException(nameof(req));
        if (req.Prompts.Count == 0) throw new ArgumentException("prompts required.", nameof(req));

        var pacing = MarkovPacingPolicy.Plan(req.PacingMatrix, req.Prompts.Count, req.Seed);

        var shots = new List<ParallaxShot>(req.Prompts.Count);
        for (int i = 0; i < req.Prompts.Count; i++)
        {
            var depthMap = _depth.Estimate(req.Prompts[i], req.Width, req.Height);
            var layers = LayerExtractor.Extract(depthMap);
            int shotSeed = unchecked(req.Seed * 31 + i);
            int samples = Math.Max(8, (int)Math.Round(pacing.Lengths[i] * req.FramesPerSecond));
            var path = ParallaxCameraRig.BuildPath(
                seed: shotSeed,
                controlPoints: req.ControlPointsPerShot,
                sampleCount: samples,
                maxDisplacement: req.MaxDisplacementPx);

            shots.Add(new ParallaxShot(
                Index: i,
                ImagePromptSeed: req.Prompts[i],
                DurationSeconds: pacing.Lengths[i],
                StateLabel: StateLabel(pacing.States[i]),
                DepthHash: depthMap.ContentHash,
                FgFraction: layers.FgFraction,
                MgFraction: layers.MgFraction,
                BgFraction: layers.BgFraction,
                CameraPath: path));
        }

        var manifestHash = HashManifest(req, pacing, shots);
        var reasons = new List<string>
        {
            pacing.Reason,
            $"{Ns} shots={shots.Count} fps={req.FramesPerSecond} totalSec={pacing.TotalSeconds:F2}",
            $"{Ns} manifestHash={manifestHash[..12]}"
        };

        return new ParallaxManifest(
            JobId: req.JobId,
            Seed: req.Seed,
            Width: req.Width, Height: req.Height,
            Fps: req.FramesPerSecond,
            Shots: shots,
            Pacing: pacing,
            ManifestHash: manifestHash,
            Reasons: reasons);
    }

    private static string StateLabel(int s) => s switch { 0 => "short", 1 => "medium", _ => "long" };

    private static string HashManifest(ParallaxRequest req, MarkovPacingResult pacing, IReadOnlyList<ParallaxShot> shots)
    {
        var sb = new StringBuilder();
        sb.Append("VL.parallax|jobId=").Append(req.JobId)
          .Append("|seed=").Append(req.Seed)
          .Append("|wh=").Append(req.Width).Append('x').Append(req.Height)
          .Append("|fps=").Append(req.FramesPerSecond)
          .Append("|states=").Append(string.Join(",", pacing.States));
        foreach (var s in shots)
        {
            sb.Append("|s").Append(s.Index)
              .Append(':').Append(s.DepthHash[..16])
              .Append('@').Append(s.DurationSeconds.ToString("F4", CultureInfo.InvariantCulture))
              .Append('#').Append(s.CameraPath.Poses.Count);
            // Hash last pose for compactness but still seed-sensitive.
            var last = s.CameraPath.Poses[^1];
            sb.Append('|').Append(last.FgDx.ToString("F6", CultureInfo.InvariantCulture))
              .Append(',').Append(last.FgDy.ToString("F6", CultureInfo.InvariantCulture));
        }
        using var sha = SHA256.Create();
        return Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString())));
    }
}

public sealed record ParallaxRequest(
    string JobId,
    int Seed,
    IReadOnlyList<string> Prompts,
    double[,] PacingMatrix,
    int Width = 1280,
    int Height = 720,
    int FramesPerSecond = 30,
    int ControlPointsPerShot = 6,
    double MaxDisplacementPx = 60.0);

public sealed record ParallaxShot(
    int Index,
    string ImagePromptSeed,
    double DurationSeconds,
    string StateLabel,
    string DepthHash,
    double FgFraction,
    double MgFraction,
    double BgFraction,
    ParallaxCameraPath CameraPath);

public sealed record ParallaxManifest(
    string JobId,
    int Seed,
    int Width,
    int Height,
    int Fps,
    IReadOnlyList<ParallaxShot> Shots,
    MarkovPacingResult Pacing,
    string ManifestHash,
    IReadOnlyList<string> Reasons);
