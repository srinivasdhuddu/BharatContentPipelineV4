// Bharat Master P0c — Pillar Pcr · WorldStateLedger sealed records.
//
// Per audit Section 9.6: typed, append-only ledger of cinematic
// world-state transitions. Same priorWorldState sha + same mutations
// -> same output sha. Cinema OS becomes a temporal database of
// cinematic worlds.
//
// All records: sealed, primary-constructor only, no body validators
// (Lock-Practice Charter rule #6). Equality is structural so canonical-
// JSON signing (RecipeSigner Blake2b-256 pattern, charter rule #9)
// over a transition stays stable.

using System.Collections.Immutable;

namespace CinemaOS.Pcr;

/// <summary>
/// One typed mutation applied to a prior world-state asset. The
/// <paramref name="TargetPath"/> is a logical asset path such as
/// "village/wall_north" or "props/banner.east"; the
/// <paramref name="MutationKind"/> distinguishes geometric, material,
/// physical, or population changes; <paramref name="Magnitude"/> is a
/// 0..1 scalar (e.g. damage intensity); <paramref name="Reason"/>
/// echoes the reason-trace namespace.
/// </summary>
public sealed record Mutation(
    string TargetPath,
    string MutationKind,
    float Magnitude,
    string Reason);

/// <summary>
/// One scene-to-scene world-state transition. Append-only: a ledger
/// is just an <see cref="ImmutableArray{T}"/> of these, signed with
/// RecipeSigner over the canonical JSON of the whole ledger.
/// </summary>
public sealed record WorldStateTransition(
    string SceneId,
    DateTimeOffset Timestamp,
    ImmutableArray<Mutation> Mutations,
    string PriorStateAssetSha,
    string NewStateAssetSha,
    string Reason);
