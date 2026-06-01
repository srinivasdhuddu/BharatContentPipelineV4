// Bharat Cinema OS - SceneComposer §3.3b.
//
// Deterministic, signed scene description consumed by the existing
// EeveeRenderScriptEmitter. Coordinates are integer-centimetres in
// the right-handed Blender frame (X right, Y forward, Z up). Angles
// are integer degrees. Lumens are integer lumens. No floats in the
// canonical form — Blake2b hashing is exact.
//
// Reason-trace Ns = "rcos.scene".

using System.Collections.Generic;

namespace SharedLibrary.Intelligence.Pae.V1;

public sealed record CameraPose(
    int PositionXCm,
    int PositionYCm,
    int PositionZCm,
    int LookAtXCm,
    int LookAtYCm,
    int LookAtZCm,
    int FocalLengthMm);

public sealed record LightSpec(
    string Role,
    int PositionXCm,
    int PositionYCm,
    int PositionZCm,
    int Lumens,
    int TemperatureK);

public sealed record CharacterPlacement(
    string Role,
    string AssetRequestHashBlake2b,
    int PositionXCm,
    int PositionYCm,
    int PositionZCm,
    int FacingDegZ);

public sealed record PropPlacement(
    int Slot,
    int PositionXCm,
    int PositionYCm,
    int RotationDegZ);

public sealed record SceneSpec(
    string Schema,
    string PlanHashBlake2b,
    string ShotId,
    EnvironmentArchetypeId Environment,
    string EnvironmentRecipeHashBlake2b,
    string MaterialBindingHashBlake2b,
    CameraPose Camera,
    LightSpec KeyLight,
    LightSpec FillLight,
    LightSpec RimLight,
    IReadOnlyList<CharacterPlacement> Characters,
    IReadOnlyList<PropPlacement> Props,
    string CreatedUtcIso,
    string SceneHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "rcos.scene.spec.v1";
}
