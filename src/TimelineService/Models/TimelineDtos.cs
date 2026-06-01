using SharedLibrary.Models.World;
using TimelineService.Services;

namespace TimelineService.Models;

public sealed record CompileTimelineRequest(WorldState World);

public sealed record CompileTimelineResponse(
    TimelineLayer Timeline,
    RenderIR Render,
    int TrackCount,
    int CameraKeyframeCount,
    int FxLaneCount,
    double TotalDurationMs);

public sealed record DirectorSuggestRequest(WorldState World, TimelineLayer Timeline);

public sealed record DirectorSuggestResponse(IReadOnlyList<DirectorSuggestion> Suggestions);

public sealed record DirectorAcceptRequest(Guid JobId, string SuggestionId);

public sealed record DirectorAcceptResponse(bool Accepted, string EventType, string PayloadJson);
