// Bharat Master P0j — Pillar Music · MotifDNA + symbolic music records.
//
// Per CINEMA_OS_BROTHER_VISION_2026.md §1 doc 6 ("Emergent Music
// Intelligence") + §1 "Self-Owned, Subscription-Free Music Brain":
// music EMERGES from the emotional field, the symbol layer and the
// cinematic-gravity tensor. No SaaS. No external AI music-gen API.
// Every byte that becomes music is generated from data we own.
//
// This phase ships the SYMBOLIC layer only — motif selection,
// transposition, tempo, dynamics, density, instrument-role hints.
// Render (procedural orchestration, stem render, runtime mixer) is
// a later phase. Charter rule #12: honest scope.
//
// Sealed records, primary-constructor only (Lock-Practice Charter
// rule #6). Equality is structural so canonical-JSON signing is
// stable across runs.

using System.Collections.Immutable;
using CinemaOS.Field;

namespace CinemaOS.Music;

/// <summary>
/// One unit of owned musical IP — a motif's symbolic DNA. The motif
/// is NOT audio bytes; it is a deterministic recipe:
/// * <see cref="IntervalsSemitones"/> — pitch-class deltas from the
///   tonic, e.g. (0, 2, 4, 7, 9) for a pentatonic-ish gesture.
///   Values are reduced modulo 12 by the brain before use.
/// * <see cref="GestureContour"/> — small signed integers (-3..+3
///   typical) describing the up/down shape across beats; preserved
///   verbatim, no clamping (caller-owned).
/// * <see cref="AxisAffinity"/> — which emotional <see cref="FieldAxis"/>
///   this motif resonates with most strongly.
/// * <see cref="Tonality"/> — "major" | "minor" | "modal" | "drone";
///   advisory hint for downstream orchestration.
/// * <see cref="BaseTempoBpm"/> — neutral tempo before tensor scaling.
/// * <see cref="BaseDynamics"/> ∈ [0,1] — neutral loudness before
///   tensor scaling.
/// </summary>
public sealed record MotifDna(
    string MotifId,
    string Tonality,
    FieldAxis AxisAffinity,
    ImmutableArray<int> IntervalsSemitones,
    ImmutableArray<int> GestureContour,
    double BaseTempoBpm,
    double BaseDynamics);

/// <summary>
/// A library of motifs the brain may select from. Pure data.
/// </summary>
public sealed record MusicalPalette(
    string PaletteId,
    ImmutableArray<MotifDna> Motifs);

/// <summary>
/// One signed music proposal. Advisory; downstream renderers and the
/// P0k Reflective Pass may override. <see cref="TranspositionSemitones"/>
/// is the offset applied to the selected motif's tonic;
/// <see cref="Density"/> ∈ [0,1] is how thick the texture should be;
/// <see cref="InstrumentRole"/> is a coarse label
/// ("lead" | "drone" | "pulse" | "rest").
/// </summary>
public sealed record MusicProposal(
    DateTimeOffset TimestampUtc,
    string PaletteId,
    string MotifId,
    string InstrumentRole,
    int TranspositionSemitones,
    double TempoBpm,
    double Dynamics,
    double Density,
    FieldAxis DominantAxis,
    double AxisStrength,
    double Confidence,
    string Reason);
