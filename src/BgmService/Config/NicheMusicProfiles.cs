using SharedLibrary.Models;

namespace BgmService.Config;

/// <summary>
/// Maps (ContentNiche, MoodKeyword) combinations to music search keywords.
/// These keywords are used for querying royalty-free music libraries like Pixabay.
/// </summary>
public static class NicheMusicProfiles
{
    /// <summary>
    /// Static mapping of (Niche, Mood) tuples to search keyword strings.
    /// Keywords are optimized for finding culturally appropriate background music.
    /// </summary>
    private static readonly Dictionary<(ContentNiche Niche, MoodKeyword Mood), string> ProfileKeywords = new()
    {
        { (ContentNiche.HinduPhilosophy, MoodKeyword.Devotional), "bansuri flute meditation spiritual" },
        { (ContentNiche.HinduPhilosophy, MoodKeyword.Serene), "tanpura drone meditation peaceful" },
        { (ContentNiche.Vedas, MoodKeyword.Mystical), "sanskrit chant sacred ancient" },
        { (ContentNiche.IndianHistory, MoodKeyword.Epic), "orchestral cinematic india historical" },
        { (ContentNiche.IndianHistory, MoodKeyword.Triumphant), "victory orchestral bollywood" },
        { (ContentNiche.MoralStories, MoodKeyword.Gentle), "acoustic guitar storytelling children" },
        { (ContentNiche.TechForBharat, MoodKeyword.Hopeful), "uplifting electronic modern inspiring" }
    };

    /// <summary>
    /// Default search keywords when no specific profile match is found.
    /// </summary>
    private const string DefaultKeywords = "indian instrumental background music";

    /// <summary>
    /// Gets the music search keywords for the specified niche and mood combination.
    /// Returns default keywords if no specific mapping exists.
    /// </summary>
    /// <param name="niche">Content niche category</param>
    /// <param name="mood">Mood keyword for atmosphere</param>
    /// <returns>Search keyword string for music library queries</returns>
    public static string GetSearchKeywords(ContentNiche niche, MoodKeyword mood)
    {
        return ProfileKeywords.TryGetValue((niche, mood), out var keywords)
            ? keywords
            : DefaultKeywords;
    }

    /// <summary>
    /// Checks if a specific (niche, mood) combination has a defined profile.
    /// </summary>
    /// <param name="niche">Content niche category</param>
    /// <param name="mood">Mood keyword for atmosphere</param>
    /// <returns>True if a specific mapping exists</returns>
    public static bool HasProfile(ContentNiche niche, MoodKeyword mood) =>
        ProfileKeywords.ContainsKey((niche, mood));

    /// <summary>
    /// Gets all defined (Niche, Mood) profiles.
    /// </summary>
    public static IReadOnlyCollection<(ContentNiche Niche, MoodKeyword Mood)> DefinedProfiles =>
        ProfileKeywords.Keys;
}
