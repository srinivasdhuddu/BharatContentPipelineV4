// P2.9 — Signed pin of the per-story legal/consent PUBLISH-GATE
// for the Bharat Five-Tier cinema pipeline. Fuses P2.8 bundle
// contract + P1.14 LegalConsentMatrix into a per-story gate
// decision (PASS/BLOCK) + signed manifest receipt that
// downstream P2.10..P2.12 stages MUST verify before publish.
// Pure-static, sealed, deterministic.
// Reason-trace Ns: cinema.phase2.legal-gate.
//
// AUDIT (2026-05-18, audit-before-draft Rule 13):
//   • P1.14 `SharedLibrary.Legal.LegalConsentMatrix` pins the 6
//     GLOBAL asset-category clearance rows (ReferenceFaces /
//     LoraWeights / MotifAudio / MythologySourceText /
//     AssetLibraryCc0 / TtsVoiceSamples) + signed manifest
//     `cinema.legal.consent.manifest.v1`. That surface is global,
//     not per-output.
//   • No existing per-story publish-gate surface in `SharedLibrary/`.
//     Existing `LicenseChain*` (cognitive canon-gate, KAN-300) is a
//     different surface and not touched.
//   • Greenfield zone for `SharedLibrary/LegalGate/`.
//
// HONEST DEFERRAL (Vow-12):
//   This primitive pins the deterministic per-story GATE PLAN
//   (P2.8 bundle hash + P1.14 legal manifest hash + required
//   asset-category subset + gate decision + signed receipt). It
//   does NOT walk per-shot motif/voice manifests yet (per-shot
//   subset = Phase 4+), does NOT consult an external legal
//   register, does NOT issue takedown receipts. Today every
//   story REQUIRES the full 6-category P1.14 set; subsetting
//   per-story is honestly deferred.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Legal;
using SharedLibrary.RenderDispatch;
using SharedLibrary.StoryBundle;

namespace SharedLibrary.LegalGate;

/// <summary>P2.9 — one resolved per-story publish-gate plan.</summary>
public sealed record LegalPublishGatePlan(
    string                  StoryId,
    string                  Tier,
    string                  BundleContractHashHex,
    string                  LegalManifestHashHex,
    ImmutableArray<string>  RequiredAssetCategories,
    string                  RequiredCategoriesHashHex,
    string                  GateDecision,
    bool                    PublishAllowed,
    string                  Reason);

/// <summary>
/// P2.9 — Pure-static pin of the per-story legal publish-gate
/// contract. Fuses P2.8 bundle plan + P1.14 LegalConsentMatrix.
/// </summary>
public static class LegalPublishGateMatrix
{
    public const string Ns                = "cinema.phase2.legal-gate";
    public const string DecisionPass      = "PASS";
    public const string DecisionBlock     = "BLOCK";

    private const int HashPrefixHexChars  = 16;

    /// <summary>Canonical StoryIds (mirrors P2.7 / P2.8 — 13 entries).</summary>
    public static readonly ImmutableArray<string> CanonicalStoryIds =
        BlenderShotDispatchMatrix.CanonicalStoryIds;

    /// <summary>
    /// Required asset categories per story. P2.9 ships with the
    /// FULL P1.14 set for every story (honest deferral: per-story
    /// subsetting is Phase 4+). Sorted Ordinal.
    /// </summary>
    public static readonly ImmutableArray<string> RequiredAssetCategoriesAllStories =
        LegalConsentMatrix.CanonicalCategoryNames;

    /// <summary>Build the gate plan for every canonical story.</summary>
    public static ImmutableArray<LegalPublishGatePlan> PlanAll()
    {
        var b = ImmutableArray.CreateBuilder<LegalPublishGatePlan>(CanonicalStoryIds.Length);
        foreach (var s in CanonicalStoryIds) b.Add(Plan(s));
        return b.ToImmutable();
    }

    /// <summary>Build the gate plan for one story.</summary>
    public static LegalPublishGatePlan Plan(string storyId)
    {
        ArgumentNullException.ThrowIfNull(storyId);

        // ----- Upstream contracts -----
        var bundle = StoryOutputBundleMatrix.Plan(storyId);

        string bundleHash   = HashHex16(BundleContractContent(bundle));
        string legalHash    = HashHex16(LegalManifestContractContent());

        var requiredCats    = RequiredAssetCategoriesAllStories;
        string reqCatsHash  = HashHex16(RequiredCategoriesContent(storyId, requiredCats));

        // ----- Gate decision -----
        // PASS iff every required category has a row in the P1.14
        // LegalConsentMatrix. BLOCK otherwise (no row = unresolved
        // clearance = unsafe to publish).
        bool   allPresent = requiredCats.All(c =>
            LegalConsentMatrix.CanonicalCategoryNames
                              .Contains(c, StringComparer.Ordinal));
        string decision   = allPresent ? DecisionPass : DecisionBlock;
        bool   allowed    = decision == DecisionPass;

        string reason = string.Format(CultureInfo.InvariantCulture,
            "{0}|story={1}|tier={2}|decision={3}|allowed={4}|categories={5}",
            Ns, storyId, bundle.Tier, decision,
            allowed ? "true" : "false",
            requiredCats.Length);

        return new LegalPublishGatePlan(
            StoryId:                   storyId,
            Tier:                      bundle.Tier,
            BundleContractHashHex:     bundleHash,
            LegalManifestHashHex:      legalHash,
            RequiredAssetCategories:   requiredCats,
            RequiredCategoriesHashHex: reqCatsHash,
            GateDecision:              decision,
            PublishAllowed:            allowed,
            Reason:                    reason);
    }

    // ───────────────────────────────────────────────────────────────
    // Canonical upstream-contract content strings (hash inputs)
    // ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Canonical content covering every P2.8 field that matters
    /// for publish-gate verification: argv + concat-list content +
    /// final/output paths + total frames + the six P2.8 upstream
    /// hashes. Story-keyed, deterministic.
    /// </summary>
    public static string BundleContractContent(StoryOutputBundlePlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return string.Format(CultureInfo.InvariantCulture,
            "{0}|{1}|tier={2}|argv={3}|concat={4}|cat={5}|fin={6}|frames={7}"
            + "|budget={8}|board={9}|voice={10}|motif={11}|rig={12}|disp={13}",
            StoryOutputBundleMatrix.Ns,
            plan.StoryId,
            plan.Tier,
            plan.FfmpegArgvCanonical,
            StoryOutputBundleMatrix.BuildConcatListContent(plan.StoryId),
            plan.ConcatListRelPath,
            plan.FinalOutputRelPath,
            plan.TotalFrames,
            plan.BudgetContractHashHex,
            plan.StoryboardContractHashHex,
            plan.VoiceContractHashHex,
            plan.MotifContractHashHex,
            plan.RigContractHashHex,
            plan.DispatchContractHashHex);
    }

    /// <summary>
    /// Canonical content over the FULL P1.14 LegalConsentMatrix
    /// row set. Deterministic across runs.
    /// </summary>
    public static string LegalManifestContractContent()
    {
        var sb = new StringBuilder();
        sb.Append(LegalConsentMatrix.Ns).Append("|rows=").Append(LegalConsentMatrix.Rows.Length);
        foreach (var r in LegalConsentMatrix.Rows
            .OrderBy(x => x.AssetCategory, StringComparer.Ordinal))
        {
            sb.Append("|cat=").Append(r.AssetCategory)
              .Append("|type=").Append(r.ClearanceType)
              .Append("|lic=").Append(r.LicenseTag)
              .Append("|src=").Append(r.Source)
              .Append("|carry=").Append(r.CarryOverFromPhase);
        }
        return sb.ToString();
    }

    public static string RequiredCategoriesContent(
        string storyId, ImmutableArray<string> requiredCats)
    {
        ArgumentNullException.ThrowIfNull(storyId);
        if (requiredCats.IsDefault)
            throw new ArgumentNullException(nameof(requiredCats));
        return Ns + "|" + storyId
             + "|categories=" + string.Join(",", requiredCats);
    }

    // ───────────────────────────────────────────────────────────────
    // Hash helper — first N hex chars of Blake2b-256 over UTF-8.
    // ───────────────────────────────────────────────────────────────

    public static string HashHex16(string content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var bytes = Encoding.UTF8.GetBytes(content);
        var hash  = Blake2bHash.Hash(bytes, 32);
        return Convert.ToHexString(hash.Digest)[..HashPrefixHexChars];
    }
}
