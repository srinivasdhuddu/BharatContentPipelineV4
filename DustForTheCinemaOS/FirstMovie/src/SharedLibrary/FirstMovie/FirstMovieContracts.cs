// Cinema OS Phase X · M.1 (KAN-9) — First Real Movie contracts.
// Records consumed by FirstMovieProducer + FirstMovieAcceptanceVerifier
// and surfaced through /api/firstmovie/*. The 12-point Definition of Done
// (numbered 1..9 in KAN-9 — items 4 and 5 each fold two checks) maps
// directly onto AcceptanceReport.Checks.
//
// Determinism contract: every record below is JSON-property-stable so the
// resulting manifest hashes identically across reruns.

using System.Text.Json.Serialization;
using SharedLibrary.Director;

namespace SharedLibrary.FirstMovie;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum FirstMovieGenre { LongFormMythologyDialogue }

/// <summary>
/// KAN-25 (Story 6) — Phase X / Phase Y render-tier selection carried on
/// `FirstMovieRenderRequest`. Distinct from the older string-based
/// `FirstMovieRequest.RenderTier` (produce-time hint) and the Phase X
/// `IRenderTier` registry (hardware-availability dropdown). Per
/// CINEMATIC_OS_PHASE_X_Y_PLAN.md §0.1 row 8: Phase Y is rented compute
/// only — never a creative service. Hard rule: when prerequisites are
/// not met, the orchestrator queues honestly via the pending-render
/// ledger; it never silently downgrades to Standard.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum RenderTier
{
    /// <summary>Phase X laptop default. Always available.</summary>
    Standard = 0,
    /// <summary>Phase X heaviest path: full Cycles / SVD on laptop. Slow but local.</summary>
    PremiumLocal = 1,
    /// <summary>Phase Y: requires A100/4090. Honest-queue when prerequisites unmet.</summary>
    PremiumCloud = 2
}

public record FirstMovieRequest(
    [property: JsonPropertyName("genre")]            FirstMovieGenre Genre,
    [property: JsonPropertyName("targetDurationSec")] double TargetDurationSec,
    [property: JsonPropertyName("renderTier")]       string RenderTier,
    [property: JsonPropertyName("seed")]             int Seed
);

public record FirstMovieScriptBundle(
    [property: JsonPropertyName("scriptId")]         string ScriptId,
    [property: JsonPropertyName("title")]            string Title,
    [property: JsonPropertyName("genre")]            FirstMovieGenre Genre,
    [property: JsonPropertyName("totalDurationSec")] double TotalDurationSec,
    [property: JsonPropertyName("speakers")]         IReadOnlyList<string> Speakers,
    [property: JsonPropertyName("beats")]            IReadOnlyList<DirectorBeat> Beats
);

public record FirstMovieManifest(
    [property: JsonPropertyName("scriptId")]            string ScriptId,
    [property: JsonPropertyName("planId")]              string PlanId,
    [property: JsonPropertyName("cognitiveBundleHash")] string CognitiveBundleHash,
    [property: JsonPropertyName("renderTier")]          string RenderTier,
    [property: JsonPropertyName("totalDurationSec")]    double TotalDurationSec,
    [property: JsonPropertyName("shotCount")]           int ShotCount,
    [property: JsonPropertyName("plan")]                ShotPlan Plan,
    [property: JsonPropertyName("analysis")]            ScriptAnalysis Analysis,
    [property: JsonPropertyName("createdAtUtc")]        string CreatedAtUtc,
    // KAN-17 — populated by the integration finale (FirstMovieRenderer) once
    // the video is on disk. Written conditionally so the produce-step manifest
    // stays byte-identical for reruns that haven't yet rendered.
    [property: JsonPropertyName("videoPath"),   JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? VideoPath = null,
    [property: JsonPropertyName("videoSha256"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? VideoSha256 = null,
    [property: JsonPropertyName("renderedAtUtc"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? RenderedAtUtc = null,
    [property: JsonPropertyName("renderElapsedSec"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? RenderElapsedSec = null,
    [property: JsonPropertyName("shotAssets"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<FirstMovieShotAsset>? ShotAssets = null,
    // FIVE-TIER EPIC (Tier A) — when the manifest carries its own script bundle
    // (beats with dialogueText/visualDescription), the renderer uses it instead
    // of falling back to the canonical Krishna/Arjuna script. This unlocks
    // arbitrary content (news, devotional, mythology, kids…) through the same
    // orchestrator + voice + keyframe + dispatcher pipeline. When null the
    // legacy behaviour (CanonicalScript.Bundle) is preserved bit-for-bit so
    // KAN-9..KAN-34 reruns stay byte-identical.
    [property: JsonPropertyName("bundle"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] FirstMovieScriptBundle? Bundle = null,
    // FIVE-TIER EPIC (Tier A polish) — optional render hints. Currently a single
    // toggle: useSinglePlane. When true, the Parallax2_5D dispatcher skips
    // LayerSplit and feeds the composer a single full-image plane (no FG/BG
    // alpha cutouts) so cutout halos disappear from image-animation reels.
    // When null the legacy behaviour (LayerSplit → multi-plane parallax) is
    // preserved bit-for-bit so KAN-9..KAN-34 reruns stay byte-identical.
    [property: JsonPropertyName("renderOptions"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] FirstMovieRenderOptions? RenderOptions = null
);

/// <summary>
/// Optional render-time hints carried on <see cref="FirstMovieManifest"/>.
/// All members are nullable so the manifest stays byte-identical when the
/// caller doesn't opt in to anything new (KAN-9..KAN-34 invariant).
/// </summary>
public record FirstMovieRenderOptions(
    [property: JsonPropertyName("useSinglePlane"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? UseSinglePlane = null
);

/// <summary>
/// Per-beat asset bundle accumulated during the integration finale (KAN-17).
/// keyframePath is always set; voicePath is set when the beat has a VoiceSpeaker;
/// shotVideoPath is set when the talking-head animator successfully produced
/// a per-shot mp4 (KAN-20 sidecar). KAN-26 (Story 1) adds engine + per-shot
/// SHA + per-shot render-elapsed so the manifest carries full provenance for
/// the per-shot dispatcher refactor.
/// </summary>
public record FirstMovieShotAsset(
    [property: JsonPropertyName("beatId")]        string BeatId,
    [property: JsonPropertyName("shotIndex")]     int ShotIndex,
    [property: JsonPropertyName("keyframePath")]  string KeyframePath,
    [property: JsonPropertyName("voicePath"),   JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]     string? VoicePath = null,
    [property: JsonPropertyName("shotVideoPath"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ShotVideoPath = null,
    [property: JsonPropertyName("voiceSpeaker"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]  string? VoiceSpeaker = null,
    [property: JsonPropertyName("voiceDurationSec"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? VoiceDurationSec = null,
    [property: JsonPropertyName("engine"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ShotEngine? Engine = null,
    [property: JsonPropertyName("shotMp4Sha256"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ShotMp4Sha256 = null,
    [property: JsonPropertyName("shotRenderElapsedSec"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? ShotRenderElapsedSec = null,
    // KAN-30 (Story 4) — TalkingCharacter3D dispatcher records measured A/V drift
    // and the resulting QC verdict ("ok" | "warning"). null when the engine path
    // does not measure drift (e.g. Parallax2_5D / Cinematic3D / Wav2Lip 2D).
    [property: JsonPropertyName("lipSyncDriftMs"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? LipSyncDriftMs = null,
    [property: JsonPropertyName("qc"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Qc = null
);

public record FirstMovieProduceResponse(
    [property: JsonPropertyName("manifest")] FirstMovieManifest Manifest,
    [property: JsonPropertyName("manifestPath")] string ManifestPath
);

public record AcceptanceCheck(
    [property: JsonPropertyName("id")]       string Id,
    [property: JsonPropertyName("title")]    string Title,
    [property: JsonPropertyName("kind")]     string Kind,           // automatic | manual
    [property: JsonPropertyName("passed")]   bool? Passed,          // null = pending (manual)
    [property: JsonPropertyName("expected")] string Expected,
    [property: JsonPropertyName("observed")] string Observed,
    [property: JsonPropertyName("note")]     string? Note
);

public record AcceptanceReport(
    [property: JsonPropertyName("scriptId")]   string ScriptId,
    [property: JsonPropertyName("videoPath")]  string VideoPath,
    [property: JsonPropertyName("videoSha256")] string? VideoSha256,
    [property: JsonPropertyName("checks")]     IReadOnlyList<AcceptanceCheck> Checks,
    [property: JsonPropertyName("automaticPassed")] int AutomaticPassed,
    [property: JsonPropertyName("automaticTotal")]  int AutomaticTotal,
    [property: JsonPropertyName("manualPending")]   int ManualPending,
    [property: JsonPropertyName("allPassed")]   bool AllPassed,
    [property: JsonPropertyName("verifiedAtUtc")] string VerifiedAtUtc
);

public record VerifyRequest(
    [property: JsonPropertyName("videoPath")]      string VideoPath,
    [property: JsonPropertyName("rerunVideoPath")] string? RerunVideoPath,    // for byte-identical check
    [property: JsonPropertyName("scriptId")]       string ScriptId,
    [property: JsonPropertyName("expectedDurationSec")] double ExpectedDurationSec,
    [property: JsonPropertyName("voiceTrackPath")] string? VoiceTrackPath,    // optional voice-only WAV/MP3 for LUFS check
    [property: JsonPropertyName("bgmTrackPath")]   string? BgmTrackPath,      // KAN-22: optional BGM-only render for ducking proof
    [property: JsonPropertyName("hasBgm")]         bool? HasBgm,              // KAN-22: true if final mix contained BGM; false → #4b auto-N/A
    [property: JsonPropertyName("renderElapsedMin")] double? RenderElapsedMin,
    [property: JsonPropertyName("paidApiCallCount")] int PaidApiCallCount,
    [property: JsonPropertyName("krishnaFaceSimilarity")] double? KrishnaFaceSimilarity,
    [property: JsonPropertyName("maxLipSyncDriftMs")] double? MaxLipSyncDriftMs
);
