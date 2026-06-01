// Bharat Cinema OS - EnvironmentLibrary §3.3a.
//
// Code-defined parametric recipe for one environment archetype.
// Like MaterialRecipe, all parameters are integers so canonical
// JSON is byte-identical across platforms. The recipe is the
// deterministic input from which the SceneComposer derives the
// per-shot Geometry-Nodes / placement bpy at runtime. None of
// these archetypes are file-on-disk; they are parametric.
//
// Coordinate convention: cm-precision integers in a right-handed
// Blender frame (X right, Y forward, Z up). GroundElevationCm is
// signed; a negative value sinks the ground plane below world Z=0
// (used by ForestPond for the pond cutout).
//
// Reason-trace Ns = "rcos.env".

namespace SharedLibrary.Intelligence.Pae.V1;

public sealed record EnvironmentRecipe(
    EnvironmentArchetypeId Id,
    string Name,
    int GroundExtentCm,
    int GroundElevationCm,
    int SkyTintR,
    int SkyTintG,
    int SkyTintB,
    int AmbientLightLumens,
    int KeyLightAzimuthDeg,
    int KeyLightElevationDeg,
    int KeyLightLumens,
    int FogDensityMilli,
    int PropDensityPerHundredM2,
    int LayoutSeed,
    string Schema)
{
    public const string SchemaTag = "rcos.env.recipe.v1";
}
