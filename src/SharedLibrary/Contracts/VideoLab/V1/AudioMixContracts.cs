// Domain contracts for VideoLabService (audio mixing, ducking, timeline edit).
// Physically located under Contracts/VideoLab/V1/ per CL.9 (Centralise message contracts).
// Namespace pinned to SharedLibrary.Models for backward compatibility with consumer using-directives.
// New VideoLab contracts going forward MUST use namespace SharedLibrary.Contracts.VideoLab.V1.
// Note: standalone TTS-style AudioRequest/AudioResult were deleted in CL.9 (zero live consumers
// after CL.2 removed MediaService TTS — narration now flows through VoiceService.VoiceGenerationRequest).
using System.Collections.Generic;

namespace SharedLibrary.Models
{
    public class AudioMixRequest
    {
        public string NarrationFilePath { get; set; } = string.Empty;
        public string BackgroundMusicFilePath { get; set; } = string.Empty;
        public double NarrationVolume { get; set; } = 1.0;
        public double BGMVolume { get; set; } = 0.25;
        public bool FadeInBGM { get; set; } = true;
        public bool FadeOutBGM { get; set; } = true;
        public int FadeInSeconds { get; set; } = 2;
        public int FadeOutSeconds { get; set; } = 3;
        public string OutputFilePath { get; set; } = string.Empty;
        public double TargetDuration { get; set; }
    }

    public class AudioMixResult
    {
        public bool Success { get; set; }
        public string OutputFilePath { get; set; } = string.Empty;
        public double Duration { get; set; }
        public string? ErrorMessage { get; set; }
        // Added for ContentService compatibility
        public string LanguageVariantId { get; set; } = string.Empty;
        public string Language { get; set; } = string.Empty;
        public string MixedAudioFilePath { get; set; } = string.Empty;
        public int DurationSeconds { get; set; }
    }

    public class SceneTimingInfo
    {
        public int SceneNumber { get; set; }
        public double StartTime { get; set; }
        public double EndTime { get; set; }
        public double Duration => EndTime - StartTime;
        public double BGMVolumeLevel { get; set; }
        public bool IsEmotionalScene { get; set; }
    }

    public class SceneDuckingMixRequest
    {
        public string NarrationFilePath { get; set; } = string.Empty;
        public string BackgroundMusicFilePath { get; set; } = string.Empty;
        public string OutputFilePath { get; set; } = string.Empty;
        public List<SceneTimingInfo> Scenes { get; set; } = new();
    }
}
