using System;
using System.Collections.Generic;
using SharedLibrary.Contracts;

namespace SharedLibrary.Slideshow;

/// <summary>
/// INNOVATION-LOCK Phase 1.7/1.10 — canonical recipe. This is the ONE
/// authoritative artefact a job emits. Every field is deterministic given
/// (JobContract, script). Downstream renderers (ffmpeg compositor, voice
/// API, image API) consume this recipe; replaying the recipe with the
/// same renderers produces a content-equal MP4.
/// </summary>
public sealed record SlideshowRecipe(
    string JobId,
    long MasterSeed,
    string Mode,
    string PrimaryLanguage,
    IReadOnlyList<string> AdditionalLanguages,
    int DurationSeconds,
    string KernelVersion,
    string CreatedUtcIso,
    SlideshowPlan Plan,
    IReadOnlyList<VoiceLine> Voice,
    IReadOnlyList<CaptionEntry> Captions,
    IReadOnlyList<ReasonTraceDto> Reasons,
    string ContentHashBlake2b,
    string SignatureHex);

public sealed record VoiceLine(
    int ShotIndex,
    string Text,
    string LanguageTag,
    string VoiceId,
    double TargetDurationSeconds,
    double StartSeconds,
    double EndSeconds);

public sealed record CaptionEntry(
    int Index,
    double StartSeconds,
    double EndSeconds,
    string Text,
    string LanguageTag);

public sealed record ReasonTraceDto(
    string StageId,
    string Namespace,
    string Reason);
