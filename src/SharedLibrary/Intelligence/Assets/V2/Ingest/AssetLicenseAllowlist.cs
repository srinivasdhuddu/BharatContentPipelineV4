// Bharat Cinema OS · E6.A4b — Per-source license allowlist.
//
// Each external CC0 source has a fixed set of acceptable license
// tags. Anything outside the allowlist is refused at ingest time —
// guarantees no ARR / unknown license bytes ever enter the ledger.

using System.Collections.Generic;
using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Assets.V2.Ingest;

public static class AssetLicenseAllowlist
{
    public const string Ns = "cinema.assets.real.ingest.license";

    public const string SourceKenney = "kenney";
    public const string SourcePolyHaven = "polyhaven";
    public const string SourceOpenGameArt = "opengameart";
    public const string SourceMozillaCvIndic = "mozilla_cv_indic";

    public const string LicenseCc0 = "CC0-1.0";

    private static readonly ImmutableDictionary<string, ImmutableHashSet<string>> Map =
        new Dictionary<string, ImmutableHashSet<string>>(System.StringComparer.OrdinalIgnoreCase)
        {
            [SourceKenney]          = ImmutableHashSet.Create(LicenseCc0),
            [SourcePolyHaven]       = ImmutableHashSet.Create(LicenseCc0),
            [SourceOpenGameArt]     = ImmutableHashSet.Create(LicenseCc0),
            [SourceMozillaCvIndic]  = ImmutableHashSet.Create(LicenseCc0),
        }.ToImmutableDictionary();

    public static ImmutableArray<string> KnownSources =>
        ImmutableArray.Create(SourceKenney, SourcePolyHaven, SourceOpenGameArt, SourceMozillaCvIndic);

    public static bool IsKnownSource(string source) =>
        !string.IsNullOrWhiteSpace(source) && Map.ContainsKey(source);

    public static bool IsAllowed(string source, string licenseTag)
    {
        if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(licenseTag)) return false;
        return Map.TryGetValue(source, out var set) && set.Contains(licenseTag);
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
