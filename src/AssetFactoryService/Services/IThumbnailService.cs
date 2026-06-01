using SharedLibrary.Enums;

namespace AssetFactoryService.Services;

/// <summary>
/// Service interface for generating unique YouTube thumbnails per language channel.
/// Each channel gets a DIFFERENT layout + translated title + niche colors + channel-specific element.
/// </summary>
public interface IThumbnailService
{
    /// <summary>
    /// Generates a unique 1280x720 JPEG thumbnail for a specific language channel.
    /// Uses one of 5 layout templates based on language index for visual differentiation.
    /// </summary>
    /// <param name="scriptId">Script identifier for file organization.</param>
    /// <param name="title">Translated title text in the target language.</param>
    /// <param name="language">Target language for layout selection and channel-specific elements.</param>
    /// <param name="niche">Content niche for color palette selection.</param>
    /// <param name="backgroundImagePath">Optional path to background scene image.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Path to the generated thumbnail JPEG file.</returns>
    Task<string> GenerateUniqueThumbnailAsync(
        Guid scriptId,
        string title,
        Language language,
        Niche niche,
        string? backgroundImagePath = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Generates unique thumbnails for all 11 language channels.
    /// </summary>
    /// <param name="scriptId">Script identifier for file organization.</param>
    /// <param name="titles">Dictionary mapping language to translated title.</param>
    /// <param name="niche">Content niche for color palette selection.</param>
    /// <param name="backgroundImagePath">Optional path to background scene image.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Dictionary mapping language to generated thumbnail path.</returns>
    Task<Dictionary<Language, string>> GenerateAllThumbnailsAsync(
        Guid scriptId,
        Dictionary<Language, string> titles,
        Niche niche,
        string? backgroundImagePath = null,
        CancellationToken cancellationToken = default);
}
