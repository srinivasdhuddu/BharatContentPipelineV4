// Bharat Cinema OS · E33 — No-Illusion Performance Contract.
// Receipt-level enforcement primitive (Master Plan v2 §11.2).

namespace SharedLibrary.Intelligence.NoIllusion.V1;

/// <summary>
/// Declares whether a cinematic output is an intentional slideshow
/// (still images + voice) or a real cinematic performance.
/// </summary>
public enum PerformanceContractTag
{
    /// <summary>Intentional slideshow output. Exempt from real-performance kinds.</summary>
    Slideshow = 0,

    /// <summary>True motion cinema. Must declare character/lipsync/environment/bgm/vfx kinds.</summary>
    RealPerformance = 1,
}

public static class PerformanceContractTagExtensions
{
    public const string Ns = "cinema.dial.contract";
    public const int ExpectedCount = 2;

    public static string Tag(this PerformanceContractTag t) => t switch
    {
        PerformanceContractTag.Slideshow       => "slideshow",
        PerformanceContractTag.RealPerformance => "real-performance",
        _ => throw new System.InvalidOperationException(Ns + "|unknown-contract"),
    };

    /// <summary>Tag -> enum round-trip. Returns false on null/empty/unknown.</summary>
    public static bool TryParse(string? tag, out PerformanceContractTag result)
    {
        result = default;
        if (string.IsNullOrWhiteSpace(tag)) return false;
        foreach (var t in System.Enum.GetValues<PerformanceContractTag>())
        {
            if (t.Tag().Equals(tag, System.StringComparison.Ordinal))
            {
                result = t;
                return true;
            }
        }
        return false;
    }

    /// <summary>Tag -> enum round-trip. Throws on null/empty/unknown with Ns|parse|unknown-tag:&lt;tag&gt;.</summary>
    public static PerformanceContractTag Parse(string tag)
    {
        if (TryParse(tag, out var result)) return result;
        throw new System.InvalidOperationException(Ns + "|parse|unknown-tag:" + (tag ?? string.Empty));
    }
}
