// Bharat Cinema OS - Phase B substrate. Story category dial (13 universal categories).
// Source of truth: src/MyBrotherMemory/03_OUTPUT_MATRIX.md section 2.

namespace SharedLibrary.Intelligence.Cinema.V1;

/// <summary>
/// 13 story categories. Locked verbatim from the output matrix.
/// Cross-component payload tag: <see cref="StoryCategoryExtensions.Tag(StoryCategory)"/>.
/// </summary>
public enum StoryCategory
{
    T1NewsShortForm = 1,
    T2DevotionalReel = 2,
    T3MotivationalReel = 3,
    T4LongFormStorytelling = 4,
    T5PodcastVisualiser = 5,
    T6HistoricalDocumentary = 6,
    T7KrishnaArjunaMythology = 7,
    T8KidsRuntimeCinema = 8,
    T9Explainer = 9,
    T10FillerCinematic = 10,
    T11BRollCinematic = 11,
    T12DreamHallucination = 12,
    T13HeroShotRealism = 13,
}

public static class StoryCategoryExtensions
{
    public const string Ns = "cinema.dial.story";
    public const int ExpectedCount = 13;

    public static string Tag(this StoryCategory c) => "T" + ((int)c).ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Tag -> enum round-trip. Returns false on null/empty/unknown.</summary>
    public static bool TryParse(string? tag, out StoryCategory result)
    {
        result = default;
        if (string.IsNullOrWhiteSpace(tag)) return false;
        foreach (var c in System.Enum.GetValues<StoryCategory>())
        {
            if (c.Tag().Equals(tag, System.StringComparison.Ordinal))
            {
                result = c;
                return true;
            }
        }
        return false;
    }

    /// <summary>Tag -> enum round-trip. Throws on null/empty/unknown with Ns|parse|unknown-tag:&lt;tag&gt;.</summary>
    public static StoryCategory Parse(string tag)
    {
        if (TryParse(tag, out var result)) return result;
        throw new System.InvalidOperationException(Ns + "|parse|unknown-tag:" + (tag ?? string.Empty));
    }
}
