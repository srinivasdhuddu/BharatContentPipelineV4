using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.Cognitive;

namespace OrchestratorService.Controllers;

/// <summary>
/// COGNITIVE-LOCK Phase 11 — Viewer Experience Simulator surface.
///
/// POST /api/cil/experience/simulate — predicts a per-second retention
/// curve plus drop-off points for a candidate cinematic manifest.
/// </summary>
[Authorize(Roles = BharatRoles.OperatorOrAbove)]
[ApiController]
[Route("api/cil/experience")]
public class ExperienceController : ControllerBase
{
    private static readonly InMemoryCognitiveInferenceCache Cache = new();
    private static readonly RetentionCurveModel Model = new();

    public sealed record ShotBody(double DurationSeconds, double Novelty, double AudioEnergy);
    public sealed record SimulateBody(System.Collections.Generic.IReadOnlyList<ShotBody> Shots, long Seed);

    [HttpGet("model")]
    public ActionResult<object> ModelInfo() => Ok(new
    {
        Model.Version.Name,
        Model.Version.SemVer,
        Model.Version.WeightsHash,
        token = Model.Version.Token,
    });

    [HttpPost("simulate")]
    public ActionResult<object> Simulate([FromBody] SimulateBody body)
    {
        if (body is null || body.Shots is null || body.Shots.Count == 0)
            return BadRequest(new { error = "shots required" });

        CinematicManifest manifest;
        try
        {
            manifest = new CinematicManifest(body.Shots
                .Select(s => new CinematicShot(s.DurationSeconds, s.Novelty, s.AudioEnergy).Validated())
                .ToList());
        }
        catch (System.ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }

        var p = CILBus.Predict(Model, manifest, body.Seed, Cache);
        var curve = p.Top.Value;

        return Ok(new
        {
            samples = curve.Samples,
            areaUnder = curve.AreaUnder,
            dropOffPoints = curve.DropOffPoints.Select(d => new
            {
                d.SecondIndex,
                d.ShotIndex,
                d.Drop,
                d.Reason,
            }),
            totalSeconds = curve.Samples.Count - 1,
            cognitiveDigest = p.CognitiveDigest,
            model = new { Model.Version.Name, Model.Version.SemVer, Model.Version.WeightsHash, token = Model.Version.Token },
            reason = curve.Reason,
        });
    }
}
