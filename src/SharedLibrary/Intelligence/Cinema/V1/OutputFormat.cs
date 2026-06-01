// Bharat Cinema OS - Phase B substrate. Output-format dial (F0..F30).
// Source of truth: src/MyBrotherMemory/03_OUTPUT_MATRIX.md section 5.
// EEVEE-Next is the only allowed engine except F13 / F14 / F18 / F20 hero passes.

using SharedLibrary.Intelligence.NoIllusion.V1;

namespace SharedLibrary.Intelligence.Cinema.V1;

/// <summary>
/// 31 output formats. F0 is the intentional slideshow; F1..F30 are
/// real cinematic performance formats. Locked verbatim from matrix.
/// </summary>
public enum OutputFormat
{
    F0Slideshow = 0,
    F1FullThreeDRuntime = 1,
    F2HalfDPerformance = 2,
    F3HybridThreeDPlusHalfD = 3,
    F4StylizedTwoDRuntime = 4,
    F5EmotionalDialogue = 5,
    F6MythologicalRuntime = 6,
    F7AtmosphericStory = 7,
    F8DreamConsciousness = 8,
    F9MassiveBattlefield = 9,
    F10IntimateMicroEmotion = 10,
    F11SpiritualDivinePresence = 11,
    F12SurvivalHarshNature = 12,
    F13PsychologicalFracture = 13,
    F14HyperReality = 14,
    F15SingleTakeLiving = 15,
    F16EnvironmentalConsciousness = 16,
    F17MusicalPerformance = 17,
    F18RitualCinema = 18,
    F19CivilizationScale = 19,
    F20CosmicScale = 20,
    F21MemoryCinema = 21,
    F22MythicSymbol = 22,
    F23LivingDocumentary = 23,
    F24EmotionalHorror = 24,
    F25ChildImagination = 25,
    F26CinematicMeditation = 26,
    F27EmotionallyReactiveAction = 27,
    F28NonHumanPerspective = 28,
    F29RealityBendingPhysics = 29,
    F30LivingMythEngine = 30,
}

public static class OutputFormatExtensions
{
    public const string Ns = "cinema.dial.format";
    public const int ExpectedCount = 31;

    public static string Tag(this OutputFormat f) =>
        "F" + ((int)f).ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>F0 is slideshow; all others require a real performance contract.</summary>
    public static PerformanceContractTag DefaultContractTag(this OutputFormat f) =>
        f == OutputFormat.F0Slideshow
            ? PerformanceContractTag.Slideshow
            : PerformanceContractTag.RealPerformance;

    /// <summary>
    /// Whether the matrix permits a Cycles hero pass for this format.
    /// All other formats must render only with EEVEE-Next (BLENDER_EEVEE_NEXT).
    /// </summary>
    public static bool AllowsCyclesHeroPass(this OutputFormat f) =>
        f == OutputFormat.F13PsychologicalFracture ||
        f == OutputFormat.F14HyperReality ||
        f == OutputFormat.F18RitualCinema ||
        f == OutputFormat.F20CosmicScale;

    /// <summary>Tier I (F1..F8). F0 is reported as tier 0 (slideshow).</summary>
    public static int MatrixTier(this OutputFormat f)
    {
        var v = (int)f;
        if (v == 0) return 0;
        if (v >= 1 && v <= 8) return 1;
        if (v >= 9 && v <= 14) return 2;
        if (v >= 15 && v <= 22) return 3;
        return 4;
    }

    /// <summary>Tag -> enum round-trip. Returns false on null/empty/unknown.</summary>
    public static bool TryParse(string? tag, out OutputFormat result)
    {
        result = default;
        if (string.IsNullOrWhiteSpace(tag)) return false;
        foreach (var f in System.Enum.GetValues<OutputFormat>())
        {
            if (f.Tag().Equals(tag, System.StringComparison.Ordinal))
            {
                result = f;
                return true;
            }
        }
        return false;
    }

    /// <summary>Tag -> enum round-trip. Throws on null/empty/unknown with Ns|parse|unknown-tag:&lt;tag&gt;.</summary>
    public static OutputFormat Parse(string tag)
    {
        if (TryParse(tag, out var result)) return result;
        throw new System.InvalidOperationException(Ns + "|parse|unknown-tag:" + (tag ?? string.Empty));
    }
}
