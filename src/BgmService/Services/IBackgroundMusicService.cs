using SharedLibrary.Models;

namespace BgmService.Services;

/// <summary>
/// Service interface for fetching background music tracks from royalty-free libraries.
/// </summary>
public interface IBackgroundMusicService
{
    /// <summary>
    /// Fetches a background music track based on the specified request parameters.
    /// Uses niche and mood to determine appropriate search keywords.
    /// </summary>
    /// <param name="request">BGM request containing niche, mood, and duration requirements</param>
    /// <returns>A background music track with local file path and metadata</returns>
    Task<BGMTrack> GetBackgroundMusicAsync(BGMRequest request);
}
