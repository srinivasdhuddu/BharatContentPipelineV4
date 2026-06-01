using SharedLibrary.Enums;
using SharedLibrary.Models;

namespace SharedLibrary.Events;

/// <summary>
/// Event raised when translation is complete for one or more language variants.
/// Contains the translated content including title, description, narration, and tags.
/// </summary>
public record TranslationCompleteEvent
{
    /// <summary>Pipeline job ID this event belongs to.</summary>
    public Guid JobId { get; init; }
    
    /// <summary>List of language variants with translated content.</summary>
    public required List<LanguageVariant> TranslatedVariants { get; init; }
    
    /// <summary>Languages that were translated.</summary>
    public IEnumerable<Language> Languages => TranslatedVariants.Select(v => v.Language);
    
    /// <summary>Total number of languages translated.</summary>
    public int LanguageCount => TranslatedVariants.Count;
    
    /// <summary>Timestamp when the translations were completed.</summary>
    public DateTime CompletedAt { get; init; } = DateTime.UtcNow;
}
