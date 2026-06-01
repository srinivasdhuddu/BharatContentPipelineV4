namespace BgmService.Models;

/// <summary>
/// Mood keywords for BGM track tagging and scene atmosphere matching.
/// Used by <see cref="BGMTrack"/> to classify the emotional tone of music
/// in the BGM library, and by <c>NicheMusicProfiles</c> to map content niches
/// to suitable mood pools.
/// </summary>
public enum MoodKeyword
{
    /// <summary>Calm, peaceful, and tranquil atmosphere.</summary>
    Serene = 0,

    /// <summary>Deeply reverential and spiritually surrendered.</summary>
    Devotional = 1,

    /// <summary>Intense, emotionally charged, high-stakes.</summary>
    Dramatic = 2,

    /// <summary>Victorious and uplifting.</summary>
    Triumphant = 3,

    /// <summary>Enigmatic and suspenseful.</summary>
    Mysterious = 4,

    /// <summary>Reflective and introspective.</summary>
    Contemplative = 5,

    /// <summary>Grand in scale and heroic in tone.</summary>
    Epic = 6,

    /// <summary>Warm, soft, and nurturing.</summary>
    Gentle = 7,

    /// <summary>Energetic and uplifting.</summary>
    Joyful = 8,

    /// <summary>Sorrowful and somber.</summary>
    Melancholic = 9,
}
