// Phase A2 (REAL_CINEMA_OS_LOCK_PLAN) — Character rig + ActionClip schema.
//
// Determinism contract:
//   - All transforms are int thousandths (milli-deg rotation, mm translation).
//   - All frame counts and durations are int.
//   - Canonical JSON uses PascalCase + JsonStringEnumConverter + NumberHandling.Strict.
//   - No float ever appears in a signed field.
//
// Ns: cinema.rcos.runtime.action

using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Runtime.Action.V1;

/// <summary>
/// A named bone in a deterministic biped rig. Bind-pose offsets are in
/// integer millimetres; rotation order is intrinsic XYZ everywhere.
/// </summary>
public sealed record Bone(
    string Name,
    string ParentName,             // empty string for root.
    int BindLocalTranslationXMm,
    int BindLocalTranslationYMm,
    int BindLocalTranslationZMm)
{
    public const string SchemaTag = "cinema.rcos.runtime.action.bone.v1";
}

/// <summary>Per-frame local transform for a single bone, all in thousandths.</summary>
public sealed record BoneFrame(
    string BoneName,
    int TranslationXMm,
    int TranslationYMm,
    int TranslationZMm,
    int RotationXMilliDeg,
    int RotationYMilliDeg,
    int RotationZMilliDeg)
{
    public const string SchemaTag = "cinema.rcos.runtime.action.boneframe.v1";
}

/// <summary>One sampled frame across the whole rig.</summary>
public sealed record ActionFrame(
    int FrameIndex,
    ImmutableArray<BoneFrame> BoneFrames)
{
    public const string SchemaTag = "cinema.rcos.runtime.action.frame.v1";
}

public enum ActionKind
{
    Idle,
    Walk,
    GestureWave,
    GesturePoint,
    LipSync,
    Composed,
}

/// <summary>
/// A signed deterministic animation clip. The hash covers schema, kind,
/// fps, bones, frames, and the parent rig name — anything else (file
/// paths, comments) is metadata.
/// </summary>
public sealed record ActionClip(
    string Schema,
    string JobId,
    string ClipId,
    string RigName,
    ActionKind Kind,
    int FramesPerSecond,
    int FrameCount,
    ImmutableArray<ActionFrame> Frames,
    string SeedHashBlake2b,
    string ClipHashBlake2b,        // filled by signer
    string SignatureHex)            // filled by signer
{
    public const string SchemaTag = "cinema.rcos.runtime.action.clip.v1";
    public int DurationMillis => FramesPerSecond <= 0 ? 0 : (FrameCount * 1000) / FramesPerSecond;
}

/// <summary>
/// A bind-pose rig description. Pure data — the rig is the same object
/// whether it lives in Blender, glTF, or our deterministic kernel.
/// </summary>
public sealed record Rig(
    string Name,
    ImmutableArray<Bone> Bones)
{
    public const string SchemaTag = "cinema.rcos.runtime.action.rig.v1";
}
