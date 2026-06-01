// Cinema OS A.7 (KAN-13) — LipSync contracts shared between LipSyncService
// (sidecar), RiggingService viseme baker, CinematicRenderService facade,
// and the AssetBibleService dialogue-clip slot.

namespace SharedLibrary.LipSync;

/// <summary>One Rhubarb mouth-shape cue: A B C D E F G H X.</summary>
public sealed record VisemeCue(double Start, double End, string Value);

/// <summary>POST /lipsync/visemes body.</summary>
public sealed record VisemesRequest(string AudioPath, string? DialogText = null);

/// <summary>POST /lipsync/visemes response.</summary>
public sealed record VisemesResponse(
    IReadOnlyList<VisemeCue> Visemes,
    double DurationSec,
    string AudioPath);

public enum LipSyncMode { Auto, LivePortrait, SadTalker }

/// <summary>POST /lipsync/2d body.</summary>
public sealed record LipSync2DRequest(
    string CharacterId,
    string PortraitPath,
    string AudioPath,
    LipSyncMode Mode = LipSyncMode.Auto,
    string? OutputPath = null,
    bool EyeBlink = true,
    bool HeadMotion = true,
    string? DialogText = null);

/// <summary>POST /lipsync/2d response.</summary>
public sealed record LipSync2DResponse(
    string CharacterId,
    string Mp4Path,
    string Mode,
    double DriftMs,
    double DurationSec);

/// <summary>POST /lipsync/3d body. <paramref name="RiggingServiceUrl"/> is e.g. <c>http://riggingservice:8080</c>.</summary>
public sealed record LipSync3DRequest(
    string CharacterId,
    string RigBlendPath,
    string AudioPath,
    string RiggingServiceUrl,
    string? DialogText = null,
    bool Render = false,
    IReadOnlyList<int>? RenderFrames = null);

/// <summary>POST /lipsync/3d response.</summary>
public sealed record LipSync3DResponse(
    string CharacterId,
    string AnimatedBlendPath,
    string? Mp4Path,
    int VisemesCount,
    double? DriftMs,
    double DurationSec);

/// <summary>POST /lipsync/drift-check body.</summary>
public sealed record DriftCheckRequest(string VideoPath, string AudioPath, double ThreshMs = 100.0);

/// <summary>POST /lipsync/drift-check response.</summary>
public sealed record DriftCheckResponse(double DriftMs, bool Ok);
