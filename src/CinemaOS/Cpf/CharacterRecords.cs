// Bharat Master P0i — Pillar CPF · Character Pressure records.
//
// Sealed records, primary-constructor only (Lock-Practice Charter
// rule #6). Equality is structural so canonical-JSON signing is
// stable across runs.

using System.Collections.Immutable;

namespace CinemaOS.Cpf;

/// <summary>
/// One character's internal pressure field. <see cref="Pressures"/>
/// is an 8-element vector indexed by <see cref="CharacterPressureAxis"/>,
/// each value clamped [0,1] by the solver. <see cref="MemoryGravity"/>
/// is the carried weight of this character's accumulated emotional
/// history (read from P0g world memory at compose time).
/// <see cref="CinematicInfluence"/> is the prior-tick attention scalar
/// (read from P0h tensor at compose time) — characters the camera
/// has been watching exert more pressure on the emergent beat.
/// </summary>
public sealed record CharacterPressure(
    string CharacterId,
    ImmutableArray<double> Pressures,
    double MemoryGravity,
    double CinematicInfluence);

/// <summary>
/// Directed bond between two characters. <see cref="Tension"/> ∈ [0,1]
/// is the hostile/oppositional weight; <see cref="Affinity"/> ∈ [0,1]
/// is the bonded/sympathetic weight. Solver permits a pair to carry
/// both — a parent who fears the choice their child is making has
/// high affinity AND non-zero tension simultaneously.
/// </summary>
public sealed record CharacterRelation(
    string FromId,
    string ToId,
    double Tension,
    double Affinity);

/// <summary>
/// One scene's resolved pressure field. <see cref="Imbalance"/>
/// ∈ [0,1] is the relation-weighted polarity across characters;
/// <see cref="Polarisation"/> ∈ [0,1] is the per-character spread on
/// the dominant axis; <see cref="DominantAxis"/> is the
/// <see cref="CharacterPressureAxis"/> whose summed pressure across
/// characters is highest (tie-break: lowest enum index).
/// </summary>
public sealed record ScenePressureField(
    DateTimeOffset TimestampUtc,
    ImmutableArray<CharacterPressure> Characters,
    ImmutableArray<CharacterRelation> Relations,
    double Imbalance,
    double Polarisation,
    CharacterPressureAxis DominantAxis);

/// <summary>
/// Brother's promised "emergent beat" — a signed proposal for what
/// the next beat should BE, derived from the scene pressure field
/// rather than from a screenplay graph. Not authoritative; downstream
/// orchestration (and P0k reflection) may override. The reason
/// string echoes <c>cinema.cpf.beat</c>.
/// </summary>
public sealed record EmergentBeatProposal(
    DateTimeOffset TimestampUtc,
    string BeatKind,
    string FocusCharacterId,
    string? CounterCharacterId,
    CharacterPressureAxis DominantAxis,
    double Intensity,
    double Confidence,
    string Reason);
