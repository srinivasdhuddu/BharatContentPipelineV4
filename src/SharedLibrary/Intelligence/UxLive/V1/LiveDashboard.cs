// Bharat Cinema OS · E28 — Living Dashboard snapshot.
// Operator sees world simulator ticking, taste deliberating,
// music composing, twin scoring — all in real time. Observability
// surfaced as a signed live snapshot.

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.UxLive.V1;

public sealed record LivePanelTick(
    string Schema,
    string PanelTag,
    long PanelEpochCounter,
    long PanelTickCounter,
    string PanelStateHashBlake2b,
    string TickHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.ux.live.tick.v1";
}

public sealed record LiveDashboardSnapshot(
    string Schema,
    string DashboardId,
    long SnapshotAtMicros,
    ImmutableArray<LivePanelTick> Panels,
    string PanelsMerkleHashBlake2b,
    string SnapshotHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.ux.live.snapshot.v1";

    public const string PanelWorldSim    = "world-sim";
    public const string PanelTaste       = "taste-engine";
    public const string PanelMusic       = "music-composer";
    public const string PanelTwinScoring = "twin-scoring";
}
