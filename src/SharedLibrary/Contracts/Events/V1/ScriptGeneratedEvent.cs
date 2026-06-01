using SharedLibrary.Models;

namespace SharedLibrary.Events;

/// <summary>
/// Event raised when the script generation stage completes successfully.
/// Contains the generated script with title, description, narration, and metadata.
/// </summary>
public record ScriptGeneratedEvent
{
    /// <summary>Pipeline job ID this event belongs to.</summary>
    public Guid JobId { get; init; }
    
    /// <summary>The generated script containing title, description, narration, and metadata.</summary>
    public required Script Script { get; init; }
    
    /// <summary>Timestamp when the script was generated.</summary>
    public DateTime GeneratedAt { get; init; } = DateTime.UtcNow;
}
