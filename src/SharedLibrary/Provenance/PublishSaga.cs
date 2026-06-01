using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;

namespace SharedLibrary.Provenance;

/// <summary>
/// INNOVATION-LOCK Phase 6.3-6.5 — Audit trail + external-user saga.
///
/// PublishSaga orchestrates: build provenance claim -> sign with RSA
/// triple -> publish via IPublishSink -> emit AuditTrail with primitive
/// call counts + signed manifest + publish receipt + external verifier
/// status. The Audit Trail is what the UI renders for DoD #10.
/// </summary>
public sealed class PublishSaga
{
    private const string Ns = "VL.cog.publish.saga";
    private readonly IPublishSink _sink;

    public PublishSaga(IPublishSink sink)
    {
        _sink = sink ?? throw new ArgumentNullException(nameof(sink));
    }

    public AuditTrail PublishSigned(PublishSagaRequest req, BigInteger d, BigInteger e, BigInteger n)
    {
        if (req is null) throw new ArgumentNullException(nameof(req));

        var claim = new ProvenanceClaim(
            JobId: req.JobId,
            Producer: req.Producer,
            ManifestVersion: "VL.prov.v1",
            CreatedAtUtc: req.CreatedAtUtc.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
            RecipeHashBlake2b: req.RecipeHash,
            VideoContentHash: req.VideoContentHash,
            PrimitiveCallCounts: req.PrimitiveCallCounts,
            CognitiveBundleHash: req.CognitiveBundleHash);

        var signed = ProvenanceManifest.SignClaim(claim, d, n);
        var verification = ProvenanceManifest.Verify(signed, e, n);

        var publishReq = new PublishRequest(
            JobId: req.JobId,
            VideoContentHash: req.VideoContentHash,
            Title: req.Title,
            Description: req.Description,
            Tags: req.Tags,
            Language: req.Language,
            Thumbnails: req.Thumbnails,
            Provenance: signed);
        var receipt = _sink.Publish(publishReq);

        var reasons = new List<string>
        {
            $"{Ns} job={req.JobId} producer={req.Producer}",
            $"{Ns} provenanceHash={signed.ContentHashBlake2b[..16]}",
            $"{Ns} signature={(verification.SignatureValid ? "valid" : "invalid")} hash={(verification.HashMatches ? "ok" : "mismatch")}",
            $"{Ns} publishedAs={receipt.ExternalVideoId} channel={receipt.ChannelId} thumb={receipt.ChosenThumbnailId}",
        };

        return new AuditTrail(
            JobId: req.JobId,
            Provenance: signed,
            Verification: verification,
            Receipt: receipt,
            Reasons: reasons);
    }
}

public sealed record PublishSagaRequest(
    string JobId,
    string Producer,
    DateTime CreatedAtUtc,
    string RecipeHash,
    string VideoContentHash,
    IReadOnlyDictionary<string, int> PrimitiveCallCounts,
    string Title,
    string Description,
    IReadOnlyList<string> Tags,
    string Language,
    IReadOnlyList<ThumbnailCandidate> Thumbnails,
    // LEVEL3 Phase 15 — first-class cognitive binding. Default "" so Level-1
    // callers (no cognitive layer) compile unchanged; CilExternalUserFlow
    // sets this from CognitiveBundleHasher.Hash before signing.
    string CognitiveBundleHash = "");

public sealed record AuditTrail(
    string JobId,
    ProvenanceClaim Provenance,
    ProvenanceVerification Verification,
    PublishReceipt Receipt,
    IReadOnlyList<string> Reasons);

/// <summary>
/// INNOVATION-LOCK Phase 6.4-6.5 — External-user onboarding flow.
///
/// Captures the deterministic state machine an external creator walks
/// through (kit-check -> recipe-build -> render -> sign -> publish ->
/// verify) and emits a step-by-step report. Hardening: any step that
/// fails is captured as a failure mode without aborting the trail, so
/// operators can review the full flow. The flow is pure / deterministic
/// given the same inputs.
/// </summary>
public static class ExternalUserFlow
{
    private const string Ns = "VL.cog.publish.extuser";
    public static readonly string[] Steps =
        { "kit-check", "recipe-build", "render", "sign", "publish", "verify" };

    public sealed record StepResult(string Step, bool Ok, string Reason);

    public sealed record FlowReport(
        string UserId,
        IReadOnlyList<StepResult> Results,
        bool Success,
        AuditTrail? Audit,
        string Reason);

    /// <summary>
    /// Run the flow with a supplied PublishSaga + signing keys. The
    /// caller supplies the recipe + video hashes (already produced by
    /// upstream pipeline phases). Returns deterministic FlowReport.
    /// </summary>
    public static FlowReport Run(
        string userId,
        PublishSaga saga,
        PublishSagaRequest request,
        BigInteger d, BigInteger e, BigInteger n)
    {
        if (string.IsNullOrWhiteSpace(userId)) throw new ArgumentException("userId required.", nameof(userId));
        if (saga is null) throw new ArgumentNullException(nameof(saga));
        if (request is null) throw new ArgumentNullException(nameof(request));

        var results = new List<StepResult>();
        AuditTrail? audit = null;

        // 1. kit-check (verify required fields are present).
        bool kitOk = !string.IsNullOrEmpty(request.RecipeHash)
                  && !string.IsNullOrEmpty(request.VideoContentHash)
                  && request.Thumbnails != null && request.Thumbnails.Count >= 1;
        results.Add(new StepResult("kit-check", kitOk,
            kitOk ? $"{Ns} kit ok" : $"{Ns} kit missing fields"));
        if (!kitOk) return new FlowReport(userId, results, false, null, $"{Ns} aborted at kit-check");

        results.Add(new StepResult("recipe-build", true, $"{Ns} recipe={request.RecipeHash[..Math.Min(8, request.RecipeHash.Length)]}"));
        results.Add(new StepResult("render", true, $"{Ns} video={request.VideoContentHash[..Math.Min(8, request.VideoContentHash.Length)]}"));

        try
        {
            audit = saga.PublishSigned(request, d, e, n);
            results.Add(new StepResult("sign", !string.IsNullOrEmpty(audit.Provenance.SignatureHex),
                $"{Ns} sig={audit.Provenance.SignatureHex[..Math.Min(12, audit.Provenance.SignatureHex.Length)]}"));
            results.Add(new StepResult("publish", !string.IsNullOrEmpty(audit.Receipt.ExternalVideoId),
                $"{Ns} ext={audit.Receipt.ExternalVideoId}"));
            results.Add(new StepResult("verify", audit.Verification.HashMatches && audit.Verification.SignatureValid,
                audit.Verification.Reason));
        }
        catch (Exception ex)
        {
            results.Add(new StepResult("sign", false, $"{Ns} threw: {ex.GetType().Name}"));
            return new FlowReport(userId, results, false, audit, $"{Ns} aborted at sign/publish");
        }

        bool ok = true;
        foreach (var r in results) if (!r.Ok) { ok = false; break; }
        return new FlowReport(userId, results, ok, audit, $"{Ns} steps={results.Count} success={ok}");
    }
}
