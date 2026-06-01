using Microsoft.AspNetCore.Authorization;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.Cognitive;
using SharedLibrary.Fusion;
using SharedLibrary.Idempotency;
using SharedLibrary.Privacy;
using SharedLibrary.Provenance;
using SharedLibrary.Security;

namespace OrchestratorService.Controllers;

/// <summary>
/// COGNITIVE-LOCK Phase 12.3 + 12.4 — external surface for the 8-step
/// CIL flow and the independent verifier.
///
/// POST /api/cil/flow/run    — runs the full kit-check…verify trail.
/// POST /api/cil/flow/verify — recomputes the cognitive bundle hash
///                             and re-verifies the provenance claim.
/// </summary>
[Authorize(Roles = BharatRoles.AdminOnly)]
[ApiController]
[Route("api/cil/flow")]
public class CilFlowController : ControllerBase
{
    // P1.5 — receipt-signing keys arrive through IKeyProvider. The
    // CharterTripleKeyProvider (Development) returns the spec triple
    // (D=2753, E=17, N=3233); EnvKeyProvider (non-Development) reads
    // RECEIPT_KEYS__D/E/N.
    private readonly BigInteger D, E, N;

    public CilFlowController(IKeyProvider keyProvider)
    {
        if (keyProvider is null) throw new System.ArgumentNullException(nameof(keyProvider));
        var keys = keyProvider.GetReceiptSigningKeys();
        D = keys.D; E = keys.E; N = keys.N;
    }

    // LEVEL3 Phase 17 — process-wide idempotency cache. Same body OR
    // same explicit Idempotency-Key header within 24h returns the
    // byte-equal cached response with header "Idempotency-Replayed: true".
    private static readonly IdempotencyCache _idem = new();

    /// <summary>Test-only hook so xUnit fixtures can clear the cache
    /// without reflection.</summary>
    internal static void ResetIdempotencyForTests() => _idem.Clear();

    public sealed record ShotBody(double DurationSeconds, double Novelty, double AudioEnergy);

    public sealed record RunBody(
        string UserId,
        string JobId,
        string Producer,
        string CreatedAtUtc,
        string RecipeHash,
        string VideoContentHash,
        string Title,
        string Description,
        IReadOnlyList<string> Tags,
        string Language,
        string Pace,
        string Tone,
        string Audience,
        string MultilingualHash,
        string ParallaxHash,
        string CinematicHash,
        IReadOnlyList<ShotBody> Shots,
        long CognitiveSeed,
        double EpsilonMax,
        // LEVEL3 Phase 13 — optional cognitive proposals for recipe fusion.
        double? PaceDelta = null,
        double? ToneDelta = null,
        double? EnergyDelta = null,
        string? AdaptiveAction = null);

    [HttpGet("steps")]
    public ActionResult<object> Steps() => Ok(new { steps = CilExternalUserFlow.Steps });

    [HttpPost("run")]
    public ActionResult<object> Run([FromBody] RunBody body)
    {
        if (body is null) return BadRequest(new { error = "body required" });
        if (body.Shots is null || body.Shots.Count == 0) return BadRequest(new { error = "shots required" });

        // LEVEL3 Phase 17 — idempotency replay path. Before doing any work,
        // resolve a key from either the explicit Idempotency-Key header
        // or a Blake2b digest of the canonical body. On hit, serve the
        // cached body byte-equal and stamp header `Idempotency-Replayed: true`.
        string? explicitKey = null;
        if (Request.Headers.TryGetValue("Idempotency-Key", out var hv) && hv.Count > 0)
            explicitKey = hv[0];
        var bodyBytes = IdempotencyCache.CanonicalJson(body);
        var idemKey   = IdempotencyCache.ResolveKey(explicitKey, bodyBytes);
        var cached    = _idem.Get(idemKey);
        if (cached is not null)
        {
            Response.Headers["Idempotency-Replayed"] = "true";
            Response.Headers["Idempotency-Key"]      = idemKey;
            return new ContentResult
            {
                Content = cached,
                ContentType = "application/json",
                StatusCode = 200,
            };
        }

        IntentVector intent;
        try { intent = new IntentVector(body.Pace, body.Tone, body.Audience).Validated(); }
        catch (System.ArgumentException ex) { return BadRequest(new { error = ex.Message }); }

        var ledger = new PrivacyBudgetLedger();
        var scope = "cil:flow";
        ledger.RegisterScope(scope + ":predict",  body.EpsilonMax, 1e-3);
        ledger.RegisterScope(scope + ":simulate", body.EpsilonMax, 1e-3);
        ledger.RegisterScope(scope + ":fuse",     body.EpsilonMax, 1e-3);
        var gate = new LedgerPrivacyGate(ledger, epsilonPerCall: 0.10, deltaPerCall: 1e-7);

        var thumbs = new[] { new ThumbnailCandidate("only", 1280, 720, 200, 0.7) };
        var pubReq = new PublishSagaRequest(
            JobId: body.JobId,
            Producer: body.Producer,
            CreatedAtUtc: System.DateTime.Parse(body.CreatedAtUtc, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal),
            RecipeHash: body.RecipeHash,
            VideoContentHash: body.VideoContentHash,
            PrimitiveCallCounts: new Dictionary<string, int> { ["seed"] = 1, ["sign"] = 1 },
            Title: body.Title,
            Description: body.Description,
            Tags: body.Tags ?? System.Array.Empty<string>(),
            Language: body.Language ?? "en",
            Thumbnails: thumbs);

        CinematicManifest manifest;
        try
        {
            manifest = new CinematicManifest(body.Shots
                .Select(s => new CinematicShot(s.DurationSeconds, s.Novelty, s.AudioEnergy).Validated())
                .ToList());
        }
        catch (System.ArgumentException ex) { return BadRequest(new { error = ex.Message }); }

        var cilReq = new CilExternalUserFlow.CilFlowRequest(
            Intent: intent,
            Outcome: new OutcomeInput(body.RecipeHash, body.MultilingualHash ?? "",
                body.ParallaxHash ?? "", body.CinematicHash, body.Audience),
            CinematicManifest: manifest,
            CognitiveSeed: body.CognitiveSeed,
            PrivacyScope: scope);

        IntentDelta? proposedDelta = null;
        if (body.PaceDelta.HasValue || body.ToneDelta.HasValue || body.EnergyDelta.HasValue)
        {
            proposedDelta = new IntentDelta(
                body.PaceDelta   ?? 0.0,
                body.ToneDelta   ?? 0.0,
                body.EnergyDelta ?? 0.0).Validated();
        }
        AdaptiveAction? proposedAction = null;
        if (!string.IsNullOrEmpty(body.AdaptiveAction)
            && System.Enum.TryParse<AdaptiveAction>(body.AdaptiveAction, ignoreCase: true, out var act))
            proposedAction = act;

        var saga = new PublishSaga(new FakeYouTubePublishSink());
        var report = CilExternalUserFlow.Run(
            userId: body.UserId,
            saga: saga,
            request: pubReq,
            cil: cilReq,
            outcomeModel: new OutcomePredictorModel(),
            experienceModel: new RetentionCurveModel(),
            cache: new InMemoryCognitiveInferenceCache(),
            privacyGate: gate,
            d: D, e: E, n: N,
            proposedDelta: proposedDelta,
            proposedAction: proposedAction);

        var responseObj = new
        {
            userId = report.UserId,
            success = report.Success,
            steps = report.Results.Select(r => new { r.Step, r.Ok, r.Reason }),
            cognitiveBundleHash = report.CognitiveBundleHash,
            bundle = new
            {
                report.Bundle.OutcomeDigest,
                report.Bundle.IntentDigest,
                report.Bundle.AdaptiveDigest,
                report.Bundle.ExperienceDigest,
            },
            provenance = report.Audit is null ? null : new
            {
                report.Audit.Provenance.JobId,
                report.Audit.Provenance.ContentHashBlake2b,
                report.Audit.Provenance.SignatureHex,
                report.Audit.Provenance.CognitiveBundleHash,
                primitiveCallCounts = report.Audit.Provenance.PrimitiveCallCounts,
                // DEPLOY.5 — structural binding for /run mirrors /verify: the
                // claim's CognitiveBundleHash MUST equal the saga-produced
                // bundle hash. Trivially true on a clean run; surfacing it
                // closes the parity gap between /run and /verify so the
                // runtime storyboard can assert the same invariant.
                structuralBindingOk = report.Audit is not null
                    && string.Equals(report.Audit.Provenance.CognitiveBundleHash, report.CognitiveBundleHash, System.StringComparison.OrdinalIgnoreCase),
            },
            verification = report.Audit is null ? null : new
            {
                report.Audit.Verification.HashMatches,
                report.Audit.Verification.SignatureValid,
                report.Audit.Verification.Reason,
                overallValid = report.Audit.Verification.HashMatches
                    && report.Audit.Verification.SignatureValid
                    && string.Equals(report.Audit.Provenance.CognitiveBundleHash, report.CognitiveBundleHash, System.StringComparison.OrdinalIgnoreCase),
            },
            fusion = report.FusedRecipe is null ? null : new
            {
                fusedRecipeHash = report.FusedRecipe.FusedRecipeHash,
                isIdentity      = report.FusedRecipe.IsIdentity,
                trace           = report.FusedRecipe.Trace.Select(t => new { t.Axis, t.OldValue, t.NewValue, t.Reason }),
            },
            publishHold = report.PublishHold is null ? null : new
            {
                outcomeScore  = report.PublishHold.OutcomeScore,
                retentionArea = report.PublishHold.RetentionArea,
                dropOffCount  = report.PublishHold.DropOffCount,
                proposeHold   = report.PublishHold.ProposeHold,
                reason        = report.PublishHold.Reason,
            },
            reason = report.Reason,
        };

        // LEVEL3 Phase 17 — stash the byte-equal serialized body so a
        // replay returns the same JSON payload (camelCase, no indentation).
        var json = JsonSerializer.Serialize(responseObj, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = false,
        });
        _idem.Put(idemKey, json);
        Response.Headers["Idempotency-Replayed"] = "false";
        Response.Headers["Idempotency-Key"]      = idemKey;
        return new ContentResult
        {
            Content = json,
            ContentType = "application/json",
            StatusCode = 200,
        };
    }

    // ---------- LEVEL3 Phase 14 — pure PublishGate endpoint ----------

    public sealed record PublishGateBody(
        double OutcomeScore,
        double RetentionArea,
        int    DropOffCount);

    [HttpPost("publish-gate")]
    public ActionResult<object> EvaluatePublishGate([FromBody] PublishGateBody body)
    {
        if (body is null) return BadRequest(new { error = "body required" });
        var hold = PublishGate.Evaluate(body.OutcomeScore, body.RetentionArea, body.DropOffCount);
        return Ok(new
        {
            outcomeScore  = hold.OutcomeScore,
            retentionArea = hold.RetentionArea,
            dropOffCount  = hold.DropOffCount,
            proposeHold   = hold.ProposeHold,
            reason        = hold.Reason,
            thresholds = new
            {
                lowOutcome   = PublishGate.LowOutcomeThreshold,
                lowRetention = PublishGate.LowRetentionThreshold,
                highDropOff  = PublishGate.HighDropOffThreshold,
            },
        });
    }

    // ---------- LEVEL3 Phase 13 — pure RecipeFusion endpoint ----------

    public sealed record FuseRecipeBody(
        string BaselineRecipeHash,
        double? PaceDelta,
        double? ToneDelta,
        double? EnergyDelta,
        string? AdaptiveAction);

    [HttpPost("fuse-recipe")]
    public ActionResult<object> FuseRecipe([FromBody] FuseRecipeBody body)
    {
        if (body is null || string.IsNullOrEmpty(body.BaselineRecipeHash))
            return BadRequest(new { error = "baselineRecipeHash required" });

        IntentDelta? delta = null;
        if (body.PaceDelta.HasValue || body.ToneDelta.HasValue || body.EnergyDelta.HasValue)
        {
            delta = new IntentDelta(
                body.PaceDelta   ?? 0.0,
                body.ToneDelta   ?? 0.0,
                body.EnergyDelta ?? 0.0).Validated();
        }
        AdaptiveAction? action = null;
        if (!string.IsNullOrEmpty(body.AdaptiveAction)
            && System.Enum.TryParse<AdaptiveAction>(body.AdaptiveAction, ignoreCase: true, out var a))
            action = a;

        var fused = RecipeFusion.Apply(body.BaselineRecipeHash, delta, action);
        return Ok(new
        {
            baselineRecipeHash = body.BaselineRecipeHash,
            fusedRecipeHash    = fused.FusedRecipeHash,
            isIdentity         = fused.IsIdentity,
            trace              = fused.Trace.Select(t => new { t.Axis, t.OldValue, t.NewValue, t.Reason }),
        });
    }

    public sealed record VerifyBody(
        string CognitiveBundleHash,
        CognitiveBundle Bundle,
        string ProvenanceJson);   // unused for now — independent verifier rebuilds via embedded claim.

    public sealed record VerifyByReportBody(
        string CognitiveBundleHash,
        string OutcomeDigest,
        string IntentDigest,
        string AdaptiveDigest,
        string ExperienceDigest,
        string ProvenanceJobId,
        string ProvenanceProducer,
        string ProvenanceCreatedAtUtc,
        string ProvenanceRecipeHash,
        string ProvenanceVideoHash,
        IReadOnlyDictionary<string, int> ProvenancePrimitiveCallCounts,
        string ProvenanceContentHash,
        string ProvenanceSignatureHex,
        // LEVEL3 Phase 15 — first-class cognitive binding on the claim.
        // Default null so existing clients keep verifying; when supplied,
        // the verifier additionally cross-checks claim.CognitiveBundleHash
        // against the recomputed bundle hash.
        string? ProvenanceCognitiveBundleHash = null);

    [HttpPost("verify")]
    public ActionResult<object> Verify([FromBody] VerifyByReportBody body)
    {
        if (body is null) return BadRequest(new { error = "body required" });

        var bundle = new CognitiveBundle(
            OutcomeDigest:    body.OutcomeDigest    ?? "",
            IntentDigest:     body.IntentDigest     ?? "",
            AdaptiveDigest:   body.AdaptiveDigest   ?? "",
            ExperienceDigest: body.ExperienceDigest ?? "");
        var actualBundleHash = CognitiveBundleHasher.Hash(bundle);
        bool bundleOk = string.Equals(actualBundleHash, body.CognitiveBundleHash, System.StringComparison.OrdinalIgnoreCase);

        var claim = new ProvenanceClaim(
            JobId:               body.ProvenanceJobId,
            Producer:            body.ProvenanceProducer,
            ManifestVersion:     "VL.prov.v1",
            CreatedAtUtc:        body.ProvenanceCreatedAtUtc,
            RecipeHashBlake2b:   body.ProvenanceRecipeHash,
            VideoContentHash:    body.ProvenanceVideoHash,
            PrimitiveCallCounts: body.ProvenancePrimitiveCallCounts ?? new Dictionary<string, int>(),
            CognitiveBundleHash: body.ProvenanceCognitiveBundleHash ?? "",
            ContentHashBlake2b:  body.ProvenanceContentHash ?? "",
            SignatureHex:        body.ProvenanceSignatureHex ?? "");
        var provVerify = ProvenanceManifest.Verify(claim, E, N);

        // LEVEL3 Phase 15 — structural cognitive binding cross-check. If the
        // claim carries a CognitiveBundleHash, it MUST equal the recomputed
        // bundle hash. Catches a re-signed swapped bundle even when the RSA
        // signature path is technically valid.
        bool claimBindingOk = string.IsNullOrEmpty(body.ProvenanceCognitiveBundleHash)
            || string.Equals(body.ProvenanceCognitiveBundleHash, actualBundleHash, System.StringComparison.OrdinalIgnoreCase);

        return Ok(new
        {
            cognitive = new { hashMatches = bundleOk, expected = body.CognitiveBundleHash, actual = actualBundleHash },
            provenance = new { provVerify.HashMatches, provVerify.SignatureValid, provVerify.Reason, cognitiveBundleHash = claim.CognitiveBundleHash, structuralBindingOk = claimBindingOk },
            overallValid = bundleOk && provVerify.HashMatches && provVerify.SignatureValid && claimBindingOk,
        });
    }
}
