// P1.13 — Signed pin of the Krishna identity rig + the 3-character
// FirstMovie reference-face roster (krishna / arjuna / narrator).
// Pure-static, deterministic, sealed. Reason-trace Ns:
// cinema.prelaunch.krishna-identity.
//
// AUDIT (2026-05-14, audit-before-draft Rule 13):
//   • Pre-existing canon for the 3 FirstMovie characters lives in
//     `src/AssetFactoryService/Services/FirstMovie/FirstMovieReferenceFaces.cs`
//     (KAN-23). That file owns the prompt descriptors + LoRA filenames.
//     This SharedLibrary primitive duplicates the minimum-required
//     identity surface (filename + LoRA + opening prompt phrase +
//     distinctive signature phrase) so it stays in the kernel-side
//     layer that signers can reach without taking an AssetFactoryService
//     dependency. The lint test in tests/ asserts byte-equivalence.
//   • `assets/rigs/krishna/v1/rig.blend` does NOT exist in the repo
//     (greenfield gap). The physical .blend file is an honest deferral
//     pinned at the BlendPath axis so operators know the expected
//     mount location. Same applies to `*.png` reference faces and
//     the `indian_painterly_v1.safetensors` LoRA file.
//   • Identity-lock mode = IPAdapter-FaceID PLUS V2 + prompt descriptor
//     + optional Indian-painterly LoRA. This matches
//     `FirstMovieKeyframeService.cs` (KAN-23) wiring; documented in
//     KRISHNA_IDENTITY_RUNBOOK.md §4.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace SharedLibrary.Identity;

/// <summary>P1.13 — locked identity-axis row.</summary>
public sealed record KrishnaIdentityAxis(
    string Name,
    string Value,
    string Source);

/// <summary>P1.13 — one row in the FirstMovie reference-face roster.</summary>
public sealed record ReferenceFaceEntry(
    string CharacterId,
    string ReferenceFileName,
    string LoraFileName,
    double LoraStrength);

/// <summary>
/// P1.13 — Pure-static pin of the Krishna identity rig surface and the
/// 3-character FirstMovie reference-face roster. Stays frozen so any
/// drift in `FirstMovieReferenceFaces.cs` or in the runbook triggers a
/// lint test failure.
/// </summary>
public static class KrishnaIdentityRig
{
    public const string Ns = "cinema.prelaunch.krishna-identity";

    // ───── Krishna primary identity ─────
    public const string CharacterId         = "krishna";
    public const string ReferenceFileName   = "krishna.png";
    public const string LoraFileName        = "indian_painterly_v1.safetensors";
    public const string LoraStrengthText    = "0.55";
    public const double LoraStrength        = 0.55;
    public const string PromptOpening       = "young Lord Krishna, soft cobalt-blue skin,";
    public const string PromptSignature     = "peacock feather";
    public const string BlendPath           = "assets/rigs/krishna/v1/rig.blend";

    // ───── Global identity-lock surface ─────
    public const string ReferenceFacesRoot  = "/app/media/firstmovie/refs";
    public const string RigRoot             = "assets/rigs";
    public const string IPAdapterModel      = "ip-adapter-faceid-plusv2_sd15.bin";
    public const string FaceIdMode          = "IPAdapter-FaceID PLUS V2";
    public const string IdentityLockMode    = "IPAdapter-FaceID+prompt+optional-LoRA";

    /// <summary>FirstMovie reference-face roster — sorted Ordinal by CharacterId.</summary>
    public static readonly ImmutableArray<ReferenceFaceEntry> ReferenceFaceRoster =
        ImmutableArray.Create(
            new ReferenceFaceEntry("arjuna",   "arjuna.png",   "indian_painterly_v1.safetensors", 0.55),
            new ReferenceFaceEntry("krishna",  "krishna.png",  "indian_painterly_v1.safetensors", 0.55),
            new ReferenceFaceEntry("narrator", "narrator.png", "<none>",                          0.00)
        );

    /// <summary>Locked axis table — sorted Ordinal by axis name.</summary>
    public static readonly ImmutableArray<KrishnaIdentityAxis> Axes =
        ImmutableArray.Create(
            new KrishnaIdentityAxis("BlendPath",          BlendPath,          "PRELAUNCH_LOCK_PLAN"),
            new KrishnaIdentityAxis("CharacterId",        CharacterId,        "PRELAUNCH_LOCK_PLAN"),
            new KrishnaIdentityAxis("FaceIdMode",         FaceIdMode,         "FirstMovieKeyframeService"),
            new KrishnaIdentityAxis("IPAdapterModel",     IPAdapterModel,     "FirstMovieKeyframeService"),
            new KrishnaIdentityAxis("IdentityLockMode",   IdentityLockMode,   "PRELAUNCH_LOCK_PLAN"),
            new KrishnaIdentityAxis("LoraFileName",       LoraFileName,       "FirstMovieReferenceFaces"),
            new KrishnaIdentityAxis("LoraStrength",       LoraStrengthText,   "FirstMovieReferenceFaces"),
            new KrishnaIdentityAxis("PromptOpening",      PromptOpening,      "FirstMovieReferenceFaces"),
            new KrishnaIdentityAxis("PromptSignature",    PromptSignature,    "FirstMovieReferenceFaces"),
            new KrishnaIdentityAxis("RefFace.arjuna",
                "arjuna.png|indian_painterly_v1.safetensors|0.55",            "FirstMovieReferenceFaces"),
            new KrishnaIdentityAxis("RefFace.krishna",
                "krishna.png|indian_painterly_v1.safetensors|0.55",           "FirstMovieReferenceFaces"),
            new KrishnaIdentityAxis("RefFace.narrator",
                "narrator.png|<none>|0.00",                                   "FirstMovieReferenceFaces"),
            new KrishnaIdentityAxis("ReferenceFacesRoot", ReferenceFacesRoot, "FirstMovieReferenceFacesOptions"),
            new KrishnaIdentityAxis("ReferenceFileName",  ReferenceFileName,  "FirstMovieReferenceFaces"),
            new KrishnaIdentityAxis("RigRoot",            RigRoot,            "PRELAUNCH_LOCK_PLAN")
        );

    /// <summary>Lookup by axis name. Throws <see cref="KeyNotFoundException"/> with Ns prefix.</summary>
    public static KrishnaIdentityAxis For(string axisName)
    {
        ArgumentNullException.ThrowIfNull(axisName);
        foreach (var a in Axes)
            if (string.Equals(a.Name, axisName, StringComparison.Ordinal)) return a;
        throw new KeyNotFoundException(Ns + "|axis-unknown|" + axisName);
    }

    /// <summary>Canonical axis names sorted Ordinal — pinned so reorder is a lint failure.</summary>
    public static readonly ImmutableArray<string> CanonicalAxisNames =
        Axes.Select(a => a.Name).OrderBy(n => n, StringComparer.Ordinal).ToImmutableArray();
}
