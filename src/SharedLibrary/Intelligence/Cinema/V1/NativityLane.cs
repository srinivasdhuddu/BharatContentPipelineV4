// Bharat Cinema OS - Phase B substrate. Nativity-lane dial (17 lanes).
// Source of truth: src/MyBrotherMemory/03_OUTPUT_MATRIX.md section 3.
// Lane list locked from matrix; enum names use N01..N17 prefix.

namespace SharedLibrary.Intelligence.Cinema.V1;

/// <summary>
/// 17 nativity lanes. Locked verbatim from the output matrix.
/// </summary>
public enum NativityLane
{
    N01Telugu = 1,
    N02Hindi = 2,
    N03Tamil = 3,
    N04Kannada = 4,
    N05Malayalam = 5,
    N06Marathi = 6,
    N07Bengali = 7,
    N08Gujarati = 8,
    N09Punjabi = 9,
    N10Odia = 10,
    N11Assamese = 11,
    N12EnglishIN = 12,
    N13Sanskrit = 13,
    N14Urdu = 14,
    N15Bhojpuri = 15,
    N16Sinhala = 16,
    N17Nepali = 17,
}

public static class NativityLaneExtensions
{
    public const string Ns = "cinema.dial.nativity";
    public const int ExpectedCount = 17;

    public static string Tag(this NativityLane l) =>
        "N" + ((int)l).ToString("D2", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Tag -> enum round-trip. Returns false on null/empty/unknown.</summary>
    public static bool TryParse(string? tag, out NativityLane result)
    {
        result = default;
        if (string.IsNullOrWhiteSpace(tag)) return false;
        foreach (var l in System.Enum.GetValues<NativityLane>())
        {
            if (l.Tag().Equals(tag, System.StringComparison.Ordinal))
            {
                result = l;
                return true;
            }
        }
        return false;
    }

    /// <summary>Tag -> enum round-trip. Throws on null/empty/unknown with Ns|parse|unknown-tag:&lt;tag&gt;.</summary>
    public static NativityLane Parse(string tag)
    {
        if (TryParse(tag, out var result)) return result;
        throw new System.InvalidOperationException(Ns + "|parse|unknown-tag:" + (tag ?? string.Empty));
    }
}
