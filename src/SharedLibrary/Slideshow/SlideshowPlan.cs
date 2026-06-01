using System;
using System.Collections.Generic;

namespace SharedLibrary.Slideshow;

/// <summary>
/// INNOVATION-LOCK Phase 1.6 — deterministic plan for one slideshow shot.
/// Encodes a Ken-Burns rectangle pair (start -&gt; end) within a chosen
/// safe-area, plus duration and overlay text. The plan is computed from
/// the per-stage seed so two runs produce identical shots.
/// </summary>
public sealed record SlideshowShot(
    int Index,
    string ImagePromptSeed,
    double DurationSeconds,
    KenBurnsRect StartRect,
    KenBurnsRect EndRect,
    string CaptionText,
    string LanguageTag);

public sealed record KenBurnsRect(double X, double Y, double Width, double Height);

public sealed record SafeArea(double X, double Y, double Width, double Height);

public sealed record SlideshowPlan(
    string JobId,
    long MasterSeed,
    int StageSeed,
    SafeArea SafeArea,
    IReadOnlyList<SlideshowShot> Shots,
    IReadOnlyList<string> Reasons);
