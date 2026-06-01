// RCOS-L8 (KAN-351) — Geometry Nodes world synthesis types.
//
// A WorldSpec is a typed, deterministic description of a procedurally
// synthesised world. KAN-351 ships the Kurukshetra battlefield: terrain    // FORBIDDEN-LITERAL-ALLOWED: comment describing the first concrete WorldSpec consumer.
// heightmap, fog, scatter, look-dev preview score, plus an emitted
// Blender 4.x Geometry Nodes Python script artefact.
//
// Ns: cinema.rcos.world

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.WorldSynthesis.V1;

public enum WorldScaleTier
{
    Intimate,
    Epic,
    Cosmic,
}

public sealed record TerrainStats(
    int WidthMetres,
    int DepthMetres,
    int HeightmapTileMetres,
    int MinElevationMillis,
    int MaxElevationMillis,
    int MeanElevationMillis,
    int RoughnessThousandths,
    string HeightmapSeedHashBlake2b)
{
    public const string SchemaTag = "cinema.rcos.world.terrain.v1";
}

public sealed record ScatterRule(
    string Tag,
    int DensityPerSquareMetreThousandths,
    int SlopeMaskMaxThousandths,
    string SourceMeshPath,
    int RotationJitterDegrees)
{
    public const string SchemaTag = "cinema.rcos.world.scatter.v1";
}

public sealed record GeometryNodeOp(
    int Index,
    string NodeType,
    ImmutableArray<string> Inputs,
    ImmutableArray<string> Outputs)
{
    public const string SchemaTag = "cinema.rcos.world.gnop.v1";
}

public sealed record LookDevPreview(
    int PreviewWidth,
    int PreviewHeight,
    string PreviewHeightmapHashBlake2b,
    int ContrastScoreThousandths,
    int CompositionScoreThousandths,
    int AtmosphericScoreThousandths,
    int LookDevAggregateThousandths)
{
    public const string SchemaTag = "cinema.rcos.world.lookdev.v1";

    /// <summary>Look-dev acceptance threshold (per KAN-345 §4: must add look-dev, not only geometry).</summary>
    public const int AcceptanceFloorThousandths = 500;
}

public sealed record WorldSynthesisBundle(
    string Schema,
    string JobId,
    string WorldId,
    WorldScaleTier ScaleTier,
    string SeedHashBlake2b,
    TerrainStats Terrain,
    ImmutableArray<ScatterRule> ScatterRules,
    ImmutableArray<GeometryNodeOp> NodeGraph,
    string GeometryNodesScriptHashBlake2b,
    LookDevPreview LookDev,
    bool LookDevAccepted,
    string SynthesisedAtUtcIso,
    string WorldHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "cinema.rcos.world.synthesis.v1";
    public const string KurukshetraWorldId = "kurukshetra";  // FORBIDDEN-LITERAL-ALLOWED: story-specific world-id constant (full extraction into a story-keyed registry scheduled to the Cat-A retire wave).
}
