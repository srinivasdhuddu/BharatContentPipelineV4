using Microsoft.AspNetCore.Authorization;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.Provenance;
using SharedLibrary.Security;

namespace OrchestratorService.Controllers;

/// <summary>
/// INNOVATION-LOCK Phase 6 — Publish + Provenance + External-User flow.
///
/// Endpoints:
///   POST /api/innovation-lock/publish/sign     -> sign provenance only
///   POST /api/innovation-lock/publish/run      -> full saga (sign + publish)
///   POST /api/innovation-lock/publish/external -> external-user 6-step flow
///   POST /api/innovation-lock/publish/verify   -> independent verifier
/// </summary>
[Authorize(Roles = BharatRoles.OperatorOrAbove)]
[ApiController]
[Route("api/innovation-lock/publish")]
public class PublishProvenanceController : ControllerBase
{
    // P1.5 — RSA triple flows in through IKeyProvider; Development binds
    // the spec triple (D=2753, E=17, N=3233), non-Development binds env.
    private readonly BigInteger RsaD, RsaE, RsaN;

    public PublishProvenanceController(IKeyProvider keyProvider)
    {
        if (keyProvider is null) throw new ArgumentNullException(nameof(keyProvider));
        var k = keyProvider.GetReceiptSigningKeys();
        RsaD = k.D; RsaE = k.E; RsaN = k.N;
    }

    private static readonly PublishSaga Saga = new(new FakeYouTubePublishSink());

    public sealed record PublishBody(
        string JobId,
        string Producer,
        string RecipeHash,
        string VideoContentHash,
        string Title,
        string Description,
        List<string> Tags,
        string Language,
        Dictionary<string, int>? PrimitiveCallCounts,
        List<ThumbnailBody>? Thumbnails);

    public sealed record ThumbnailBody(string Id, int Width, int Height, double LaplacianVariance, double SaliencyMean);

    public sealed record VerifyBody(
        string JobId,
        string Producer,
        string CreatedAtUtc,
        string RecipeHashBlake2b,
        string VideoContentHash,
        Dictionary<string, int> PrimitiveCallCounts,
        string ContentHashBlake2b,
        string SignatureHex);

    [HttpPost("run")]
    public ActionResult<object> Run([FromBody] PublishBody body)
    {
        if (body is null) return BadRequest(new { error = "body required" });
        var (req, err) = BuildRequest(body);
        if (err != null) return BadRequest(new { error = err });
        try
        {
            var trail = Saga.PublishSigned(req!, RsaD, RsaE, RsaN);
            return Ok(Project(trail));
        }
        catch (ArgumentException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [HttpPost("external")]
    public ActionResult<object> External([FromBody] PublishBody body)
    {
        if (body is null) return BadRequest(new { error = "body required" });
        var (req, err) = BuildRequest(body);
        if (err != null) return BadRequest(new { error = err });
        var rep = ExternalUserFlow.Run("ext-user", Saga, req!, RsaD, RsaE, RsaN);
        return Ok(new
        {
            userId = rep.UserId,
            success = rep.Success,
            steps = rep.Results.Select(r => new { r.Step, r.Ok, r.Reason }),
            reason = rep.Reason,
            audit = rep.Audit is null ? null : Project(rep.Audit),
        });
    }

    [HttpPost("verify")]
    public ActionResult<ProvenanceVerification> Verify([FromBody] VerifyBody body)
    {
        if (body is null) return BadRequest(new { error = "body required" });
        var claim = new ProvenanceClaim(
            JobId: body.JobId, Producer: body.Producer,
            ManifestVersion: "VL.prov.v1", CreatedAtUtc: body.CreatedAtUtc,
            RecipeHashBlake2b: body.RecipeHashBlake2b,
            VideoContentHash: body.VideoContentHash,
            PrimitiveCallCounts: body.PrimitiveCallCounts ?? new Dictionary<string, int>(),
            ContentHashBlake2b: body.ContentHashBlake2b,
            SignatureHex: body.SignatureHex);
        return Ok(ProvenanceManifest.Verify(claim, RsaE, RsaN));
    }

    private static (PublishSagaRequest? req, string? err) BuildRequest(PublishBody body)
    {
        if (string.IsNullOrWhiteSpace(body.JobId)) return (null, "jobId required");
        if (string.IsNullOrWhiteSpace(body.RecipeHash)) return (null, "recipeHash required");
        if (string.IsNullOrWhiteSpace(body.VideoContentHash)) return (null, "videoContentHash required");
        var thumbs = (body.Thumbnails ?? new List<ThumbnailBody>())
            .Select(t => new ThumbnailCandidate(t.Id, t.Width, t.Height, t.LaplacianVariance, t.SaliencyMean))
            .ToList();
        if (thumbs.Count == 0)
            thumbs.Add(new ThumbnailCandidate("default", 1280, 720, 200, 0.7));

        var req = new PublishSagaRequest(
            JobId: body.JobId,
            Producer: body.Producer ?? "bharat-content-pipeline",
            CreatedAtUtc: new DateTime(2026, 5, 4, 12, 0, 0, DateTimeKind.Utc),
            RecipeHash: body.RecipeHash,
            VideoContentHash: body.VideoContentHash,
            PrimitiveCallCounts: body.PrimitiveCallCounts ?? new Dictionary<string, int> { ["seed"] = 1, ["sign"] = 1 },
            Title: body.Title ?? "Untitled",
            Description: body.Description ?? "",
            Tags: body.Tags ?? new List<string>(),
            Language: body.Language ?? "en",
            Thumbnails: thumbs);
        return (req, null);
    }

    private static object Project(AuditTrail trail) => new
    {
        jobId = trail.JobId,
        provenance = new
        {
            trail.Provenance.JobId, trail.Provenance.Producer,
            trail.Provenance.ManifestVersion, trail.Provenance.CreatedAtUtc,
            trail.Provenance.RecipeHashBlake2b, trail.Provenance.VideoContentHash,
            primitiveCallCounts = trail.Provenance.PrimitiveCallCounts,
            contentHashBlake2b = trail.Provenance.ContentHashBlake2b,
            signatureHex = trail.Provenance.SignatureHex,
        },
        verification = trail.Verification,
        receipt = new
        {
            trail.Receipt.JobId, trail.Receipt.ChannelId,
            trail.Receipt.ExternalVideoId, trail.Receipt.PublishHash,
            trail.Receipt.ChosenThumbnailId, trail.Receipt.PublishedAtUtc,
            thumbnailScores = trail.Receipt.ThumbnailScores,
            trail.Receipt.Reason,
        },
        reasons = trail.Reasons,
    };
}
