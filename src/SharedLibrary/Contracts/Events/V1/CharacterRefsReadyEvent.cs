using SharedLibrary.Models;

namespace SharedLibrary.Events;

/// <summary>
/// Event raised when character reference images have been generated.
/// These references ensure visual consistency across all scene images.
/// </summary>
public record CharacterRefsReadyEvent
{
    /// <summary>Pipeline job ID this event belongs to.</summary>
    public Guid JobId { get; init; }
    
    /// <summary>List of generated character references with their image URLs.</summary>
    public required List<CharacterReference> CharacterReferences { get; init; }
    
    /// <summary>Total number of characters processed.</summary>
    public int CharacterCount => CharacterReferences.Count;
    
    /// <summary>Timestamp when the character references were generated.</summary>
    public DateTime GeneratedAt { get; init; } = DateTime.UtcNow;
}
