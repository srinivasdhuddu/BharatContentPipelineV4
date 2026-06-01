// P1.14 — Signed pin of the legal / consent / license clearance matrix
// for the operator-supplied asset categories that prior prelaunch
// sub-items (P1.10 motif library, P1.11 TTS, P1.13 character
// identity) honestly deferred to P1.14. Reason-trace Ns:
// cinema.prelaunch.legal.
//
// AUDIT (2026-05-14, audit-before-draft Rule 13):
//   • No repo-root LICENSE file; no docs/legal/ directory.
//   • Existing license primitives: AssetLicenseAllowlist (CC0-only
//     per-source allowlist for 4 ingest sources) and LicenseChain*
//     (cognitive canon-gate, KAN-300 — different surface, NOT
//     touched). Pixabay LicenseInfo + LoRA LicenseNotes strings live
//     inline in BgmService / StyleService and are surface-level only.
//   • P1.13 character-identity runbook §6 + P1.10 motif library
//     README both explicitly defer "license clearance" to P1.14.
//     This primitive owns those carry-over deferrals.
//   • This file is the legal/consent CLEARANCE MATRIX (operator-
//     facing), distinct from the runtime license-allowlist code path.
//     Both are intentionally kept — no consolidation in scope.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace SharedLibrary.Legal;

/// <summary>P1.14 — locked legal clearance row.</summary>
public sealed record LegalClearanceRow(
    string AssetCategory,
    string ClearanceType,
    string LicenseTag,
    string Source,
    string CarryOverFromPhase);

/// <summary>
/// P1.14 — Pure-static pin of the legal / consent / license clearance
/// matrix. Frozen so any prior-phase deferral that gets resolved
/// (e.g. P1.13 face-PNG ingest, P1.11 voice talent licensing) must
/// update this primitive AND the operator runbook in lockstep —
/// drift trips the P1.14 lint suite.
/// </summary>
public static class LegalConsentMatrix
{
    public const string Ns = "cinema.prelaunch.legal";

    // ───── Clearance type constants ─────
    public const string ClearanceTalentRelease    = "TalentRelease";
    public const string ClearanceLikenessConsent  = "LikenessConsent";
    public const string ClearanceWorkForHire      = "WorkForHire";
    public const string ClearanceCc0              = "CC0-Public-Domain";
    public const string ClearancePublicDomain     = "PublicDomain-Source";
    public const string ClearanceModelLicense     = "ModelWeightsLicense";
    public const string ClearanceProviderToS      = "ProviderTermsOfService";

    // ───── Asset category canon ─────
    public const string CategoryReferenceFaces    = "ReferenceFaces";
    public const string CategoryMotifAudio        = "MotifAudio";
    public const string CategoryLoraWeights       = "LoraWeights";
    public const string CategoryTtsVoiceSamples   = "TtsVoiceSamples";
    public const string CategoryAssetLibraryCc0   = "AssetLibraryCc0";
    public const string CategoryMythologySource   = "MythologySourceText";

    /// <summary>
    /// Locked clearance rows — sorted Ordinal by AssetCategory. Every
    /// deferred-asset surface in the prelaunch plan has exactly one
    /// row here.
    /// </summary>
    public static readonly ImmutableArray<LegalClearanceRow> Rows =
        ImmutableArray.Create(
            new LegalClearanceRow(
                CategoryAssetLibraryCc0,
                ClearanceCc0,
                "CC0-1.0",
                "kenney,polyhaven,opengameart,mozilla_cv_indic",
                "Pre-P1 (E6.A4b)"),
            new LegalClearanceRow(
                CategoryLoraWeights,
                ClearanceModelLicense,
                "CreativeML-OpenRAIL-M",
                "indian_painterly_v1.safetensors (operator-supplied)",
                "P1.13"),
            new LegalClearanceRow(
                CategoryMotifAudio,
                ClearanceWorkForHire,
                "Bharat-Internal-Owned",
                "assets/bgm/motifs/* (musician deliverable)",
                "P1.10"),
            new LegalClearanceRow(
                CategoryMythologySource,
                ClearancePublicDomain,
                "Public-Domain",
                "per-story public-domain source (resolved via IStoryRegistry; Phase U Wave U.2)",
                "P1.13"),
            new LegalClearanceRow(
                CategoryReferenceFaces,
                ClearanceLikenessConsent,
                "Bharat-Talent-Release-v1",
                "per-character reference PNGs (operator-supplied; resolved via ICharacterRoster; Phase U Wave U.3)",
                "P1.13"),
            new LegalClearanceRow(
                CategoryTtsVoiceSamples,
                ClearanceProviderToS,
                "Sarvam-API-ToS+AI4Bharat-IndicTTS-License",
                "Sarvam vidya/te-IN + AI4Bharat IndicTTS sidecar",
                "P1.11")
        );

    /// <summary>Lookup by asset category. Throws <see cref="KeyNotFoundException"/>.</summary>
    public static LegalClearanceRow For(string category)
    {
        ArgumentNullException.ThrowIfNull(category);
        foreach (var r in Rows)
            if (string.Equals(r.AssetCategory, category, StringComparison.Ordinal)) return r;
        throw new KeyNotFoundException(Ns + "|category-unknown|" + category);
    }

    /// <summary>Canonical asset-category names sorted Ordinal.</summary>
    public static readonly ImmutableArray<string> CanonicalCategoryNames =
        Rows.Select(r => r.AssetCategory)
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToImmutableArray();

    /// <summary>Carry-over phases — every prior phase that deferred
    /// legal clearance MUST appear here. Sorted Ordinal.</summary>
    public static readonly ImmutableArray<string> CarryOverPhases =
        Rows.Select(r => r.CarryOverFromPhase)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToImmutableArray();
}
