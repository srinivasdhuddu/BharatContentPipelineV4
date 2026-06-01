using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.Parallax;

namespace OrchestratorService.Controllers;

/// <summary>
/// INNOVATION-LOCK Phase 4 — 2.5D parallax surface.
///
/// Exposes a deterministic plan endpoint that returns a ParallaxManifest
/// (depth hashes per shot, layer fractions, camera path summary, markov-
/// paced shot lengths, and a manifest content hash). The Playwright gate
/// asserts byte-equal manifestHash across two POSTs with identical seed
/// and a different hash when seed changes.
/// </summary>
[Authorize(Roles = BharatRoles.AdminOnly)]
[ApiController]
[Route("api/innovation-lock/parallax")]
public class ParallaxController : ControllerBase
{
    private static readonly ParallaxSaga Saga = new(new FakeDepthEstimator());

    private static readonly double[,] DefaultPacing =
    {
        { 0.5, 0.4, 0.1 },
        { 0.3, 0.4, 0.3 },
        { 0.1, 0.4, 0.5 },
    };

    public sealed record PlanRequestBody(
        string JobId,
        int Seed,
        List<string> Prompts,
        int Width = 1280,
        int Height = 720,
        int Fps = 30);

    [HttpPost("plan")]
    public ActionResult<object> Plan([FromBody] PlanRequestBody body)
    {
        if (body is null) return BadRequest(new { error = "body required" });
        if (string.IsNullOrWhiteSpace(body.JobId)) return BadRequest(new { error = "jobId required" });
        if (body.Prompts is null || body.Prompts.Count < 4)
            return BadRequest(new { error = "at least 4 prompts required (Catmull-Rom needs >=4 control points)." });

        try
        {
            var req = new ParallaxRequest(
                JobId: body.JobId, Seed: body.Seed,
                Prompts: body.Prompts,
                PacingMatrix: DefaultPacing,
                Width: body.Width, Height: body.Height,
                FramesPerSecond: body.Fps);

            var m = Saga.Plan(req);

            // Compact projection (no raw depth arrays / mask blobs over the wire).
            var shots = m.Shots.Select(s => new
            {
                index = s.Index,
                state = s.StateLabel,
                duration = s.DurationSeconds,
                depthHash = s.DepthHash[..16],
                fg = s.FgFraction, mg = s.MgFraction, bg = s.BgFraction,
                samples = s.CameraPath.Poses.Count,
                lastPose = new
                {
                    fgDx = s.CameraPath.Poses[^1].FgDx,
                    fgDy = s.CameraPath.Poses[^1].FgDy,
                    bgDx = s.CameraPath.Poses[^1].BgDx,
                    bgDy = s.CameraPath.Poses[^1].BgDy
                }
            });

            return Ok(new
            {
                jobId = m.JobId,
                seed = m.Seed,
                width = m.Width, height = m.Height, fps = m.Fps,
                manifestHash = m.ManifestHash,
                pacing = new
                {
                    states = m.Pacing.States,
                    lengths = m.Pacing.Lengths,
                    stationaryDist = m.Pacing.StationaryDist,
                    totalSeconds = m.Pacing.TotalSeconds
                },
                shots,
                reasons = m.Reasons
            });
        }
        catch (ArgumentException ex) { return BadRequest(new { error = ex.Message }); }
    }
}
