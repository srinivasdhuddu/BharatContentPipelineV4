// Bharat Master P0g — Pillar World · Memory Gravity + Reality Tick records.
//
// Sealed records, primary-constructor only (Lock-Practice Charter rule #6).
// Equality is structural so canonical-JSON signing is stable.

using System.Collections.Immutable;
using CinemaOS.Field;
using CinemaOS.Pcr;
using CinemaOS.Symbol;

namespace CinemaOS.World;

/// <summary>
/// One target's accumulated emotional history. Weight is a scalar
/// (≥ 0) that grows as scenes deposit emotion onto this target and
/// decays each Reality Tick. <paramref name="DominantAxis"/> is the
/// emotion-field axis that contributed most over the lifetime of
/// this node. <paramref name="LastSceneId"/> records the most recent
/// scene that touched this target.
/// </summary>
public sealed record GravityNode(
    string TargetPath,
    double Weight,
    FieldAxis DominantAxis,
    string LastSceneId);

/// <summary>
/// The full memory-gravity map for a film at a given tick. Pure
/// data — all mutation goes through <c>MemoryGravityMap</c> static
/// service.
/// </summary>
public sealed record MemoryGravityField(
    ImmutableArray<GravityNode> Nodes);

/// <summary>
/// State carried into one Reality Tick. Caller composes this from
/// the previous tick output + new scene inputs.
/// </summary>
public sealed record WorldTickInput(
    string SceneId,
    DateTimeOffset Timestamp,
    EmotionalField Field,
    ImmutableArray<SymbolTag> SymbolTags,
    ImmutableArray<(string TargetPath, string CellId)> GravityBindings,
    MemoryGravityField PriorGravity,
    ImmutableArray<WorldStateTransition> PriorLedger,
    string PriorStateAssetSha,
    string NewStateAssetSha,
    ImmutableArray<Mutation> Mutations);

/// <summary>
/// Output of one Reality Tick. Signed downstream by the caller via
/// <c>WorldTick.SignHex</c>.
/// </summary>
public sealed record WorldTickOutput(
    EmotionalField Field,
    MemoryGravityField Gravity,
    ImmutableArray<WorldStateTransition> Ledger,
    string Reason);
