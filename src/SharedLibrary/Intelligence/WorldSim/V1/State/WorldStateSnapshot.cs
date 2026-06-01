// Bharat Cinema OS · E14.W2 — World state snapshot v1.

using System.Collections.Immutable;
using SharedLibrary.Intelligence.WorldSim.V1.Entity;

namespace SharedLibrary.Intelligence.WorldSim.V1.State;

public sealed record WorldStateSnapshot(
    string Schema,
    string RunId,
    int TickIndex,
    ImmutableArray<WorldEntity> Entities,
    Weather Weather,
    string StateHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.world.sim.state.snapshot.v1";
}
