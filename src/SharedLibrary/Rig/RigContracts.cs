// Cinema OS A.5 (KAN-8) — Rig bundle contracts shared between RiggingService
// (Python sidecar over REST) and any .NET caller (operator scripts, future
// AssetFactoryService rig endpoint, AssetBibleService population).

namespace SharedLibrary.Rig;

/// <summary>
/// One animated take of a character: the .blend path + which Mixamo animation
/// it represents. Lives under
/// <c>C:\BharatPipeline\assets\rigs\{characterId}\animations\{animationId}.blend</c>.
/// </summary>
public sealed record RigAnimationClip(
    string AnimationId,
    string BlendPath,
    int FrameStart,
    int FrameEnd,
    int Fps);

/// <summary>
/// All rig artefacts for one character — the source-of-truth registered into
/// <see cref="SharedLibrary.AssetBible.CharacterAsset"/>.
/// </summary>
public sealed record RigBundle(
    string CharacterId,
    string RiggedBlendPath,
    IReadOnlyList<RigAnimationClip> Animations,
    DateTimeOffset GeneratedUtc);

/// <summary>HTTP request for <c>POST /rig/auto-rig</c>.</summary>
public sealed record AutoRigRequest(
    string MeshPath,
    string CharacterId,
    bool IsHumanoid = true);

/// <summary>HTTP response for <c>POST /rig/auto-rig</c>.</summary>
public sealed record AutoRigResponse(
    string CharacterId,
    string RiggedBlendPath,
    double DurationSec);

/// <summary>HTTP request for <c>POST /rig/retarget</c>.</summary>
public sealed record RetargetRequest(
    string RiggedBlendPath,
    string MixamoFbxPath,
    string AnimationId,
    string CharacterId);

/// <summary>HTTP response for <c>POST /rig/retarget</c>.</summary>
public sealed record RetargetResponse(
    string CharacterId,
    string AnimationId,
    string AnimatedBlendPath,
    double DurationSec);
