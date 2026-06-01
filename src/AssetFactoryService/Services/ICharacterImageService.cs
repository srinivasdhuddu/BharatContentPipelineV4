using SharedLibrary.Models;

namespace AssetFactoryService.Services;

/// <summary>
/// Generates canonical reference portraits for every character in a script.
/// These portraits are produced once per character before any scene images are
/// rendered, and are used as conditioning inputs to keep visual identity
/// consistent across all scenes.
/// </summary>
public interface ICharacterImageService
{
    /// <summary>
    /// Generates a single character portrait from the full Character Bible entry.
    /// </summary>
    Task<CharacterReferenceResult> GenerateCharacterPortraitAsync(
        CharacterReferenceRequest request);

    /// <summary>
    /// Generates reference portraits for all characters in a script in one call.
    /// Returns a dictionary keyed by Character.CharacterId (GUID)
    /// so callers can write Character.ReferenceImageUrl and
    /// Character.ReferenceImagePath back onto each Character Bible entry.
    /// </summary>
    Task<Dictionary<string, CharacterReferenceResult>> GenerateAllCharacterPortraitsAsync(
        List<Character> characters,
        string          visualArtStyle,
        ContentNiche    niche,
        Guid            scriptId);
}
