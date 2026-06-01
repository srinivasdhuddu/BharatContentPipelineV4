using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.Cinematic3D;
using SharedLibrary.Parallax;

namespace OrchestratorService.Controllers;

/// <summary>
/// INNOVATION-LOCK Phase 5 — 3D Cinematic + 3D/2.5D Hybrid surface.
///
/// Exposes:
///   GET  /api/innovation-lock/cinematic/characters
///   GET  /api/innovation-lock/cinematic/lighting
///   POST /api/innovation-lock/cinematic/plan
/// </summary>
[Authorize(Roles = BharatRoles.OperatorOrAbove)]
[ApiController]
[Route("api/innovation-lock/cinematic")]
public class CinematicController : ControllerBase
{
    private static readonly CinematicSaga Saga = new(
        new FakeBlenderRunner(),
        new ParallaxSaga(new FakeDepthEstimator()));

    [HttpGet("characters")]
    public ActionResult<object> Characters()
    {
        var all = CharacterIdentityRegistry.All().Select(c => new
        {
            id = c.Id, archetype = c.Archetype, outfit = c.Outfit,
            identityHash = c.IdentityHash[..16],
        });
        return Ok(new { archetypes = CharacterIdentityRegistry.Archetypes,
                        outfits = CharacterIdentityRegistry.Outfits,
                        identities = all });
    }

    [HttpGet("lighting")]
    public ActionResult<object> Lighting()
    {
        var all = LightingPresets.Names.Select(n =>
        {
            var p = LightingPresets.Get(n);
            return new { p.Name, p.Kelvin, p.KeyIntensity, p.FillIntensity, p.BackIntensity, p.Gamma, hash = p.Hash[..12] };
        });
        return Ok(new { presets = all });
    }

    public sealed record PlanRequestBody(
        string JobId,
        int Seed,
        List<string> Prompts,
        string Archetype = "scholar",
        string Outfit = "modern",
        string LightingName = "three-point",
        bool Hybrid = false,
        int Width = 1280,
        int Height = 720,
        int Fps = 30);

    [HttpPost("plan")]
    public ActionResult<object> Plan([FromBody] PlanRequestBody body)
    {
        if (body is null) return BadRequest(new { error = "body required" });
        if (string.IsNullOrWhiteSpace(body.JobId)) return BadRequest(new { error = "jobId required" });
        if (body.Prompts is null || body.Prompts.Count < 4)
            return BadRequest(new { error = "at least 4 prompts required." });

        try
        {
            var req = new CinematicRequest(
                JobId: body.JobId, Seed: body.Seed,
                Prompts: body.Prompts,
                Archetype: body.Archetype, Outfit: body.Outfit,
                LightingName: body.LightingName, Hybrid: body.Hybrid,
                Width: body.Width, Height: body.Height, Fps: body.Fps);
            var m = Saga.Plan(req);
            return Ok(new
            {
                jobId = m.JobId, seed = m.Seed,
                width = m.Width, height = m.Height, fps = m.Fps,
                mode = m.Mode,
                manifestHash = m.ManifestHash,
                backgroundParallaxHash = m.BackgroundParallaxHash,
                identityDriftMax = m.IdentityDriftMax,
                motionVectorMax = m.MotionVectorMax,
                intrinsics = new
                {
                    focal = m.Intrinsics.Focal, aspect = m.Intrinsics.Aspect,
                    fx = m.Intrinsics.K[0, 0], fy = m.Intrinsics.K[1, 1],
                    cx = m.Intrinsics.K[0, 2], cy = m.Intrinsics.K[1, 2],
                    hash = m.Intrinsics.Hash[..16],
                },
                shots = m.Shots.Select(s => new
                {
                    s.Index, s.ShotType, s.StateLabel, s.DurationSeconds, s.Frames,
                    s.CharacterId, s.LightingPreset,
                    blenderHash = s.BlenderHash[..16],
                }),
                reasons = m.Reasons,
            });
        }
        catch (ArgumentException ex) { return BadRequest(new { error = ex.Message }); }
    }
}
