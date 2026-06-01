using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SharedLibrary.Fusion;
using SharedLibrary.Provenance;

namespace SharedLibrary.Cognitive;

/// <summary>
/// COGNITIVE-LOCK Phase 12.3 + 12.4 — 8-step external-user flow with
/// the cognitive layer enabled.
///
/// Extends <see cref="ExternalUserFlow"/>'s 6-step contract to:
///   kit-check → recipe-build → render → cil-predict → cil-simulate
///     → sign → publish → verify
///
/// The two new steps (<c>cil-predict</c>, <c>cil-simulate</c>) consume
/// CIL kernels behind the privacy gate. Their digests are bundled into
/// a <see cref="CognitiveBundle"/> whose hash is embedded into the
/// existing provenance claim's <c>PrimitiveCallCounts</c> as
/// <c>cil.digest:&lt;short&gt;</c> AND surfaced verbatim on the
/// resulting <see cref="CilFlowReport.CognitiveBundleHash"/>. Tampering
/// with any CIL output flips the hash and breaks the existing
/// signature path — verifiers don't need a new primitive.
///
/// The classic 6-step flow remains as fallback when <c>intent</c> is
/// null (handled by callers that don't construct an <see cref="IntentVector"/>).
/// </summary>
public static class CilExternalUserFlow
{
    private const string Ns = "VL.cog.cil.extuser";

    public static readonly string[] Steps =
    {
        "kit-check", "recipe-build", "render",
        "cil-predict", "cil-simulate",
        "sign", "publish", "verify",
    };

    public sealed record StepResult(string Step, bool Ok, string Reason);

    public sealed record CilFlowReport(
        string UserId,
        IReadOnlyList<StepResult> Results,
        bool Success,
        AuditTrail? Audit,
        CognitiveBundle Bundle,
        string CognitiveBundleHash,
        string Reason,
        FusedRecipe? FusedRecipe = null,
        PublishHold? PublishHold = null);

    public sealed record CilFlowRequest(
        IntentVector Intent,
        OutcomeInput Outcome,
        CinematicManifest CinematicManifest,
        long CognitiveSeed,
        string PrivacyScope);

    /// <summary>
    /// Runs the 8-step CIL flow. Mutates the supplied
    /// <see cref="PublishSagaRequest"/> by appending
    /// <c>cil.digest:&lt;short&gt;</c> to its <c>PrimitiveCallCounts</c>
    /// (returning a new request — no in-place mutation).
    /// </summary>
    public static CilFlowReport Run(
        string userId,
        PublishSaga saga,
        PublishSagaRequest request,
        CilFlowRequest cil,
        OutcomePredictorModel outcomeModel,
        RetentionCurveModel experienceModel,
        ICognitiveInferenceCache cache,
        IPrivacyGate privacyGate,
        BigInteger d, BigInteger e, BigInteger n,
        IntentDelta? proposedDelta = null,
        AdaptiveAction? proposedAction = null)
    {
        if (string.IsNullOrWhiteSpace(userId)) throw new ArgumentException("userId required", nameof(userId));
        if (saga is null) throw new ArgumentNullException(nameof(saga));
        if (request is null) throw new ArgumentNullException(nameof(request));
        if (cil is null) throw new ArgumentNullException(nameof(cil));
        if (outcomeModel is null) throw new ArgumentNullException(nameof(outcomeModel));
        if (experienceModel is null) throw new ArgumentNullException(nameof(experienceModel));
        if (cache is null) throw new ArgumentNullException(nameof(cache));
        if (privacyGate is null) throw new ArgumentNullException(nameof(privacyGate));

        var results = new List<StepResult>();
        AuditTrail? audit = null;

        // 1. kit-check
        bool kitOk = !string.IsNullOrEmpty(request.RecipeHash)
                  && !string.IsNullOrEmpty(request.VideoContentHash)
                  && request.Thumbnails != null && request.Thumbnails.Count >= 1;
        results.Add(new StepResult("kit-check", kitOk, kitOk ? $"{Ns} kit ok" : $"{Ns} kit missing fields"));
        if (!kitOk) return new CilFlowReport(userId, results, false, null,
            CognitiveBundle.Empty, "", $"{Ns} aborted at kit-check");

        // 2. recipe-build — LEVEL3 Phase 13: optional cognitive proposal
        //    (IntentDelta + AdaptiveAction) is fused on top of the
        //    deterministic baseline ONLY when the privacy gate allows the
        //    fuse-scope. Frozen ⇒ baseline is byte-identical; proposal-only.
        var fuseScope = $"{cil.PrivacyScope}:fuse";
        bool fuseAllowed = (proposedDelta is not null || proposedAction is not null)
                        && privacyGate.Allow(fuseScope, out _);
        FusedRecipe? fused = null;
        string activeRecipeHash = request.RecipeHash;
        if (fuseAllowed)
        {
            fused = RecipeFusion.Apply(request.RecipeHash, proposedDelta, proposedAction);
            activeRecipeHash = fused.FusedRecipeHash;
        }
        else if (proposedDelta is not null || proposedAction is not null)
        {
            // Proposal supplied but privacy frozen — record the no-op explicitly.
            fused = new FusedRecipe(request.RecipeHash, Array.Empty<FusionTraceEntry>(), IsIdentity: true);
        }
        results.Add(new StepResult("recipe-build", true,
            fused is null
                ? $"{Ns} recipe={request.RecipeHash[..Math.Min(8, request.RecipeHash.Length)]}"
                : (fused.IsIdentity
                    ? $"{Ns} recipe={request.RecipeHash[..Math.Min(8, request.RecipeHash.Length)]} fuse=identity"
                    : $"{Ns} recipe={activeRecipeHash[..Math.Min(8, activeRecipeHash.Length)]} fuse=nudges:{fused.Trace.Count}")));
        results.Add(new StepResult("render", true,
            $"{Ns} video={request.VideoContentHash[..Math.Min(8, request.VideoContentHash.Length)]}"));

        // 4. cil-predict — outcome prediction (charges privacy).
        cil.Intent.Validated();
        var derived = IntentSeedDerivation.WithIntent(cil.CognitiveSeed, cil.Intent);
        var predScope = $"{cil.PrivacyScope}:predict";
        var prediction = CILBus.Predict(outcomeModel, cil.Outcome, derived.Value, cache, privacyGate, predScope);
        bool predOk = !string.IsNullOrEmpty(prediction.CognitiveDigest);
        results.Add(new StepResult("cil-predict", predOk, $"{Ns} predict {prediction.Reason}"));

        // 5. cil-simulate — viewer-experience (charges privacy).
        var simScope = $"{cil.PrivacyScope}:simulate";
        var simulation = CILBus.Predict(experienceModel, cil.CinematicManifest, derived.Value, cache, privacyGate, simScope);
        bool simOk = !string.IsNullOrEmpty(simulation.CognitiveDigest);
        results.Add(new StepResult("cil-simulate", simOk, $"{Ns} simulate {simulation.Reason}"));

        // LEVEL3 Phase 14 — PublishGate proposal. Frozen ⇒ PublishHold.Frozen.
        //   ProposeHold is RECORDED but NEVER auto-vetoes the saga: the
        //   deterministic kernels still own the verdict.
        PublishHold publishHold;
        if (!predOk || !simOk)
        {
            publishHold = PublishHold.Frozen;
        }
        else
        {
            var curve = simulation.Top.Value;
            publishHold = PublishGate.Evaluate(
                outcomeScore:  prediction.Top.Score,
                retentionArea: curve.AreaUnder,
                dropOffCount:  curve.DropOffPoints.Count);
        }

        // Bundle the CIL outputs and prepare the augmented provenance request.
        var bundle = new CognitiveBundle(
            OutcomeDigest:    prediction.CognitiveDigest ?? "",
            IntentDigest:     derived.IntentDigest,
            AdaptiveDigest:   "",
            ExperienceDigest: simulation.CognitiveDigest ?? "");
        var bundleHash = CognitiveBundleHasher.Hash(bundle);
        var bundleShort = CognitiveBundleHasher.ShortHash(bundle);

        var augmented = new Dictionary<string, int>(request.PrimitiveCallCounts, StringComparer.Ordinal);
        // LEVEL3 Phase 15 — the bundle hash is now a first-class field on
        // ProvenanceClaim (see PublishSagaRequest.CognitiveBundleHash below).
        // The legacy `cil.digest:<short>` PrimitiveCallCounts entry is
        // retained for one cycle for migration safety, gated by
        // CognitiveBinding.LegacyShortDigest (default true).
        if (CognitiveBinding.LegacyShortDigest)
        {
            augmented[$"cil.digest:{bundleShort}"] = 1;
        }
        var cilRequest = request with
        {
            PrimitiveCallCounts = augmented,
            RecipeHash          = activeRecipeHash,
            CognitiveBundleHash = bundleHash,
        };

        // 6. sign, 7. publish, 8. verify — delegated to PublishSaga.
        try
        {
            audit = saga.PublishSigned(cilRequest, d, e, n);
            results.Add(new StepResult("sign",
                !string.IsNullOrEmpty(audit.Provenance.SignatureHex),
                $"{Ns} sig={audit.Provenance.SignatureHex[..Math.Min(12, audit.Provenance.SignatureHex.Length)]}"));
            results.Add(new StepResult("publish",
                !string.IsNullOrEmpty(audit.Receipt.ExternalVideoId),
                $"{Ns} ext={audit.Receipt.ExternalVideoId}"));
            results.Add(new StepResult("verify",
                audit.Verification.HashMatches && audit.Verification.SignatureValid,
                audit.Verification.Reason));
        }
        catch (Exception ex)
        {
            results.Add(new StepResult("sign", false, $"{Ns} threw: {ex.GetType().Name}"));
            return new CilFlowReport(userId, results, false, audit,
                bundle, bundleHash, $"{Ns} aborted at sign/publish", fused, publishHold);
        }

        bool ok = results.All(r => r.Ok);
        return new CilFlowReport(userId, results, ok, audit, bundle, bundleHash,
            $"{Ns} steps={results.Count} success={ok} bundle={bundleShort}", fused, publishHold);
    }
}

/// <summary>
/// COGNITIVE-LOCK Phase 12.4 — independent verifier endpoint.
/// Recomputes the cognitive bundle hash from the report's bundle and
/// re-runs <see cref="ProvenanceManifest.Verify"/> against the
/// receipt's signed claim.
/// </summary>
public sealed record CognitiveVerification(
    bool BundleHashMatches,
    bool ProvenanceSignatureValid,
    string ExpectedBundleHash,
    string ActualBundleHash,
    string Reason);

public static class CognitiveVerifier
{
    private const string Ns = "VL.cog.cil.verifier";

    public static CognitiveVerification Verify(
        CilExternalUserFlow.CilFlowReport report,
        BigInteger e, BigInteger n)
    {
        if (report is null) throw new ArgumentNullException(nameof(report));
        var actual = CognitiveBundleHasher.Hash(report.Bundle);
        bool bundleOk = string.Equals(actual, report.CognitiveBundleHash, StringComparison.OrdinalIgnoreCase);

        // LEVEL3 Phase 15 — in addition to recomputing the bundle hash,
        // cross-check that the signed ProvenanceClaim's first-class
        // CognitiveBundleHash field matches the recomputed hash. Catches
        // an attacker who re-signs a swapped bundle: the RSA signature
        // path may pass, but the structural binding fails.
        bool claimOk = true;
        bool sigOk = false;
        if (report.Audit is not null)
        {
            var v = ProvenanceManifest.Verify(report.Audit.Provenance, e, n);
            sigOk = v.HashMatches && v.SignatureValid;
            if (!string.IsNullOrEmpty(report.Audit.Provenance.CognitiveBundleHash))
            {
                claimOk = string.Equals(
                    report.Audit.Provenance.CognitiveBundleHash,
                    actual,
                    StringComparison.OrdinalIgnoreCase);
            }
        }

        bool overallBundleOk = bundleOk && claimOk;
        return new CognitiveVerification(
            BundleHashMatches:        overallBundleOk,
            ProvenanceSignatureValid: sigOk,
            ExpectedBundleHash:       report.CognitiveBundleHash,
            ActualBundleHash:         actual,
            Reason:                   $"{Ns} bundle={(overallBundleOk ? "match" : "MISMATCH")} claim={(claimOk ? "bound" : "UNBOUND")} sig={(sigOk ? "valid" : "INVALID")}");
    }
}
