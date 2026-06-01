using SharedLibrary.Models;

namespace AssetFactoryService.Services;

/// <summary>
/// Service interface for generating scene images with character consistency.
/// </summary>
public interface IImageGenerationService
{
    /// <summary>
    /// Generates a single scene image using character references.
    /// </summary>
    Task<SceneImageResult> GenerateSceneImageAsync(SceneImageRequest request);

    /// <summary>
    /// Generates images for all scenes with the specified number of variants.
    /// </summary>
    Task<List<SceneImageResult>> GenerateAllScenesAsync(
        List<SceneDescription> scenes,
        Dictionary<string, CharacterReferenceResult> characterRefs,
        string visualArtStyle,
        ContentNiche niche,
        Guid scriptId,
        int variantCount = 2
    );

    /// <summary>
    /// Generates scene images for all scenes using only the specified variant number.
    /// Used for channel-specific generation where each language channel needs only one variant.
    /// </summary>
    Task<List<SceneImageResult>> GenerateScenesForVariantAsync(
        List<SceneDescription> scenes,
        Dictionary<string, CharacterReferenceResult> characterRefs,
        string visualArtStyle,
        ContentNiche niche,
        Guid scriptId,
        int variantNumber
    );
}
