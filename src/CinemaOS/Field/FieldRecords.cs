// Bharat Master P0e — Pillar Field · sealed records for the emotional
// field. Primary-constructor only (Lock-Practice Charter rule #6).
//
// Reason-trace namespace: cinema.field.emotion.
//
// HONEST SCOPE (charter rule #12): this primitive is a 1-D RING of N
// cells. Brother's vision (CINEMA_OS_BROTHER_VISION_2026.md §1
// layer 3 + Add-on A) ultimately needs a 2-D / 3-D world-cell grid;
// that extension lands in P0h (Cinematic Gravity Tensor). The 1-D
// ring is enough to prove the propagation + decay + signing
// contract and serve as the substrate every later layer plugs into.

using System.Collections.Immutable;

namespace CinemaOS.Field;

/// <summary>
/// A single cell of the emotional field. Each of the eight
/// <see cref="FieldAxis"/> channels carries a clamped scalar
/// <c>[0,1]</c>. Order MUST match <see cref="FieldAxis"/>.
/// </summary>
public sealed record FieldCell(
    string CellId,
    ImmutableArray<double> Channels);

/// <summary>
/// Immutable snapshot of the field at a fixed UTC instant. Cells are
/// laid out as a 1-D ring (cell i's neighbours are i-1 mod N and
/// i+1 mod N). <see cref="Decay"/> is the per-step self-fade (0..1).
/// <see cref="Propagation"/> is the per-step neighbour-mix (0..0.5).
/// </summary>
public sealed record EmotionalField(
    DateTimeOffset TimestampUtc,
    ImmutableArray<FieldCell> Cells,
    double Decay,
    double Propagation);

/// <summary>
/// A scalar impulse injected into one cell along one axis. Used by
/// scene events (e.g. character death, sunset, betrayal reveal) to
/// seed the field before the solver propagates it.
/// </summary>
public sealed record FieldImpulse(
    string CellId,
    FieldAxis Axis,
    double Magnitude,
    string Reason);
