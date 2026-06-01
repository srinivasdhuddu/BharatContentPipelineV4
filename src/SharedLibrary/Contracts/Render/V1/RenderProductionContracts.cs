// Domain contracts for CinematicRenderService (multi-channel video production orchestration).
// Physically located under Contracts/Render/V1/ per CL.9 (Centralise message contracts).
// Namespace pinned to SharedLibrary.Models for backward compatibility with consumer using-directives.
// New Render contracts going forward MUST use namespace SharedLibrary.Contracts.Render.V1.
// (See also SharedLibrary/RenderIR/ for the lane-based IR contracts authored under CL.7.)
using System;
using System.Collections.Generic;

namespace SharedLibrary.Models
{
    public class ProduceAllChannelVideosRequest
    {
        public Guid ScriptId { get; set; }
        public List<CharacterReference> CharacterRefs { get; set; } = new();
        public Dictionary<int, List<SceneImageResult>> SceneImagesByVariant { get; set; } = new();
        public Dictionary<string, string> MixedAudioPaths { get; set; } = new();
        public Dictionary<string, TranslatedScriptInfo> Translations { get; set; } = new();
        public List<SceneInfo> Scenes { get; set; } = new();
        public ContentNiche Niche { get; set; }
    }

    public class ProduceAllChannelVideosResponse
    {
        public Guid ScriptId { get; set; }
        public Dictionary<string, string> RenderIds { get; set; } = new();
        public List<string> FailedLanguages { get; set; } = new();
        public int SuccessCount => RenderIds.Count;
        public int TotalAttempted { get; set; }
        public bool IsSuccess => FailedLanguages.Count == 0 && RenderIds.Count > 0;
        public DateTime CompletedAt { get; set; } = DateTime.UtcNow;
    }

    public class RenderStatusResponse
    {
        public string RenderId { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string? VideoUrl { get; set; }
        public string? Error { get; set; }
        public double Progress { get; set; }
        public DateTime CheckedAt { get; set; } = DateTime.UtcNow;
    }

    public class TranslatedScriptInfo
    {
        public string Title { get; set; } = string.Empty;
        public List<TranslatedSceneInfo> Scenes { get; set; } = new();
    }

    public class TranslatedSceneInfo
    {
        public int SceneNumber { get; set; }
        public string NarrationSegment { get; set; } = string.Empty;
    }
}
