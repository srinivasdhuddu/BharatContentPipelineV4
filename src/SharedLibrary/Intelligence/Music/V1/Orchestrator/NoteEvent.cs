// Bharat Cinema OS · E7.M2 — Procedural orchestrator: note event.

namespace SharedLibrary.Intelligence.Music.V1.Orchestrator;

/// <summary>
/// One pure-data note event in a <see cref="MotifArrangement"/>.
/// Time is expressed in ticks where 1 quarter-note = 480 ticks
/// (industry-standard MIDI PPQ). StemTag must be one of the four
/// canonical stems: <c>lead</c>, <c>pad</c>, <c>perc</c>, <c>bass</c>.
/// </summary>
public sealed record NoteEvent(
    long StartTickQuarter,
    long DurationTicks,
    int ScaleDegreeIndex,
    double VelocityFraction,
    string StemTag);
