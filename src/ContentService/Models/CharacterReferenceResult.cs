namespace ContentService.Models;

/// <summary>
/// Output of a single character portrait generation.
/// Contains the generated reference image data and paths for use in scene generation.
/// </summary>
public class CharacterReferenceResult
{
    /// <summary>
    /// GUID that identifies the character within the pipeline
    /// (matches <see cref="Character.CharacterId"/>).
    /// </summary>
    public string CharacterId { get; set; } = string.Empty;

    /// <summary>
    /// Public URL of the generated reference image as returned by the image API
    /// (e.g. a signed CDN URL).
    /// </summary>
    public string ReferenceImageUrl { get; set; } = string.Empty;

    /// <summary>
    /// Local file-system path where the image has been persisted
    /// (e.g. "C:/BharatPipeline/media/{ScriptId}/characters/{CharacterId}.png").
    /// </summary>
    public string LocalFilePath { get; set; } = string.Empty;

    /// <summary>
    /// Raw image bytes. Kept in-memory so the image generation service can
    /// pass the portrait directly to the scene generator as a reference image
    /// without a round-trip disk read.
    /// </summary>
    public byte[] ImageBytes { get; set; } = [];
}
