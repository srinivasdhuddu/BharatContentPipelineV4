// Bharat Cinema OS · Tier 6.2 · Stream04 Environment GN+ENS records.
//
// GeometryNodesScene = deterministic procedural scene composition (props placed via seed).
// EnvironmentNarrativeSnapshot = the ENS — binds GN scene to BRF anchor + activation mode +
//   12-channel performance hooks. Additive substrate; no existing file modified (Law 15).

using System.Collections.Generic;
using SharedLibrary.Intelligence.Brf.V1;
using SharedLibrary.Intelligence.Performance.V1;
using SharedLibrary.Intelligence.Taxonomy.V1;

namespace SharedLibrary.Intelligence.EnvironmentScene.V1;

public enum PropClass
{
    Tree           = 1,
    Rock           = 2,
    Pillar         = 3,
    BannerCloth    = 4,
    OilLamp        = 5,
    WaterVessel    = 6,
    Weapon         = 7,
    SeatThrone     = 8,
    Altar          = 9,
    GrassClump     = 10,
    Pebble         = 11,
    FlowerCluster  = 12,
}

public sealed record GnPropPlacement(
    PropClass Class,
    int       ClassOrdinal,
    int       InstanceIndex,
    double    PositionX,
    double    PositionY,
    double    PositionZ,
    double    YawRadians,
    double    Scale)
{
    public const double PositionMin = -100.0;
    public const double PositionMax =  100.0;
    public const double ScaleMin    =  0.05;
    public const double ScaleMax    =  25.0;
}

public sealed record GeometryNodesScene(
    string                                Schema,
    TerrainArchetypeId                    Terrain,
    int                                   TerrainOrdinal,
    long                                  Seed,
    IReadOnlyList<GnPropPlacement>        Placements,
    string                                SceneHashBlake2bHex,
    string                                SignatureHex)
{
    public const string SchemaTag        = "cinema.environment.gn.scene.v1";
    public const int    MinPlacements    = 1;
    public const int    MaxPlacements    = 4096;
    public const int    HashHexBytes     = 64;
}

public sealed record EnvironmentNarrativeSnapshot(
    string                                Schema,
    string                                BeatId,
    LokaAnchorId                          AnchorRef,
    string                                AnchorHashHex,
    string                                ActivationHashHex,
    LiminalActivationMode                 Mode,
    int                                   ModeOrdinal,
    string                                SceneHashHex,
    IReadOnlyList<BodyPoseChannel>        PoseHookChannels,
    IReadOnlyList<int>                    PoseHookChannelOrdinals,
    IReadOnlyList<string>                 ReasonTrace,
    string                                SnapshotHashBlake2bHex,
    string                                SignatureHex)
{
    public const string SchemaTag           = "cinema.environment.ens.v1";
    public const int    MinReasonTraceCount = 4;
    public const int    HashHexBytes        = 64;
    public const int    PoseChannelCount    = 12;
}
