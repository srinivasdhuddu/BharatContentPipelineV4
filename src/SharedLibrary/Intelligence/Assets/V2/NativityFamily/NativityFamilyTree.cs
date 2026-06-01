// AL1 — NativityFamily tree.
//
// Parallel to SharedLibrary.Models.Nativity.NativityRegistry (which is keyed by
// the 11-value Language enum).  This tree is keyed by BCP-47 string tags so it
// can carry the future-extension 6 langs (fr-FR, ru-RU, zh-CN, ja-JP, ko-KR,
// ar-SA) WITHOUT bloating the Language enum and breaking every downstream
// dictionary that throws on missing key.
//
// Total leaves = 17.  Used by:
//   • AssetPathContract — to validate that the bcp47 segment of a canonical
//     asset path is one of the 17 supported tags, and to reconstruct the
//     family path used as the on-disk folder hierarchy.
//   • AssetSearcher (AL4)     — for FamilyClimbFinder ancestor walk.
//   • CulturalDriftDetector (AL9a) — for cross-nativity event analysis.
//
// Ns="asset.nativity.family".  All operations are pure / stateless.

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace SharedLibrary.Intelligence.Assets.V2.NativityFamily;

/// <summary>
/// One node of the nativity family tree.  Leaves carry a BCP-47 tag; internal
/// nodes have <see cref="Bcp47Tag"/> = null.
/// </summary>
public sealed record NativityFamilyNode(
    string Path,           // e.g. "universal/indic/indo-aryan/hi-IN"
    string? Bcp47Tag,      // non-null only on leaves
    string DisplayName,    // e.g. "Indo-Aryan" or "Hindi (India)"
    ImmutableArray<string> ChildPaths);

/// <summary>
/// 17-leaf tree of nativity families.  Pure-static · immutable · reason-traced.
/// </summary>
public static class NativityFamilyTree
{
    private const string Ns = "asset.nativity.family";

    /// <summary>Root path string.  Always present.</summary>
    public const string RootPath = "universal";

    /// <summary>Path separator inside a family path.  Always '/'.</summary>
    public const char Separator = '/';

    private static readonly ImmutableDictionary<string, NativityFamilyNode> NodesByPath =
        BuildTree();

    private static readonly ImmutableDictionary<string, NativityFamilyNode> NodesByBcp47 =
        NodesByPath.Values
            .Where(n => n.Bcp47Tag is not null)
            .ToImmutableDictionary(n => n.Bcp47Tag!, System.StringComparer.Ordinal);

    /// <summary>All 17 BCP-47 leaf tags in deterministic declaration order.</summary>
    public static readonly ImmutableArray<string> AllBcp47Tags =
        NodesByPath.Values
            .Where(n => n.Bcp47Tag is not null)
            .Select(n => n.Bcp47Tag!)
            .ToImmutableArray();

    /// <summary>All node paths (internal + leaves) in deterministic order.</summary>
    public static readonly ImmutableArray<string> AllPaths =
        NodesByPath.Keys.ToImmutableArray();

    /// <summary>Lookup a leaf by BCP-47 tag.  Returns null on unknown.</summary>
    public static NativityFamilyNode? TryFindByBcp47(string bcp47) =>
        NodesByBcp47.TryGetValue(bcp47, out var n) ? n : null;

    /// <summary>Lookup any node (leaf or internal) by full slash-delimited path.</summary>
    public static NativityFamilyNode? TryFindByPath(string path) =>
        NodesByPath.TryGetValue(path, out var n) ? n : null;

    /// <summary>True if the BCP-47 tag is one of the 17 supported leaves.</summary>
    public static bool IsKnownBcp47(string bcp47) =>
        NodesByBcp47.ContainsKey(bcp47);

    /// <summary>
    /// Family path for a BCP-47 leaf, e.g. "universal/indic/indo-aryan/hi-IN".
    /// Throws <see cref="KeyNotFoundException"/> if tag is unknown.
    /// </summary>
    public static string PathOf(string bcp47) =>
        NodesByBcp47.TryGetValue(bcp47, out var n)
            ? n.Path
            : throw new KeyNotFoundException(
                $"{Ns}: unknown bcp47 tag '{bcp47}'.  Known tags: {string.Join(",", AllBcp47Tags)}");

    /// <summary>
    /// Ancestor chain from root → leaf, INCLUSIVE of the leaf itself.
    /// E.g. for "hi-IN" returns ["universal", "universal/indic",
    /// "universal/indic/indo-aryan", "universal/indic/indo-aryan/hi-IN"].
    /// </summary>
    public static ImmutableArray<string> AncestorsOf(string bcp47)
    {
        var leaf = TryFindByBcp47(bcp47);
        if (leaf is null)
            return ImmutableArray<string>.Empty;
        var parts = leaf.Path.Split(Separator);
        var result = ImmutableArray.CreateBuilder<string>(parts.Length);
        for (int i = 0; i < parts.Length; i++)
            result.Add(string.Join(Separator, parts, 0, i + 1));
        return result.ToImmutable();
    }

    /// <summary>All BCP-47 leaf tags whose family path is rooted at <paramref name="ancestorPath"/>.</summary>
    public static ImmutableArray<string> LeavesUnder(string ancestorPath)
    {
        if (!NodesByPath.ContainsKey(ancestorPath))
            return ImmutableArray<string>.Empty;
        var prefix = ancestorPath + Separator;
        return NodesByPath.Values
            .Where(n => n.Bcp47Tag is not null
                        && (n.Path == ancestorPath || n.Path.StartsWith(prefix, System.StringComparison.Ordinal)))
            .Select(n => n.Bcp47Tag!)
            .ToImmutableArray();
    }

    // ─── Tree construction (declarative) ──────────────────────────────────────

    private static ImmutableDictionary<string, NativityFamilyNode> BuildTree()
    {
        // (path, bcp47?, display, children)
        var rows = new (string Path, string? Tag, string Display, string[] Children)[]
        {
            // Root
            ("universal", null, "Universal", new[]
            {
                "universal/indic", "universal/germanic", "universal/romance",
                "universal/slavic", "universal/sinitic", "universal/japonic",
                "universal/koreanic", "universal/semitic"
            }),

            // Indic
            ("universal/indic", null, "Indic", new[]
            {
                "universal/indic/indo-aryan", "universal/indic/dravidian"
            }),
            ("universal/indic/indo-aryan", null, "Indo-Aryan", new[]
            {
                "universal/indic/indo-aryan/hi-IN",
                "universal/indic/indo-aryan/bn-IN",
                "universal/indic/indo-aryan/mr-IN",
                "universal/indic/indo-aryan/gu-IN",
                "universal/indic/indo-aryan/pa-IN",
                "universal/indic/indo-aryan/or-IN",
            }),
            ("universal/indic/indo-aryan/hi-IN", "hi-IN", "Hindi (India)",       System.Array.Empty<string>()),
            ("universal/indic/indo-aryan/bn-IN", "bn-IN", "Bengali (India)",     System.Array.Empty<string>()),
            ("universal/indic/indo-aryan/mr-IN", "mr-IN", "Marathi (India)",     System.Array.Empty<string>()),
            ("universal/indic/indo-aryan/gu-IN", "gu-IN", "Gujarati (India)",    System.Array.Empty<string>()),
            ("universal/indic/indo-aryan/pa-IN", "pa-IN", "Punjabi (India)",     System.Array.Empty<string>()),
            ("universal/indic/indo-aryan/or-IN", "or-IN", "Odia (India)",        System.Array.Empty<string>()),

            ("universal/indic/dravidian", null, "Dravidian", new[]
            {
                "universal/indic/dravidian/te-IN",
                "universal/indic/dravidian/ta-IN",
                "universal/indic/dravidian/kn-IN",
                "universal/indic/dravidian/ml-IN",
            }),
            ("universal/indic/dravidian/te-IN", "te-IN", "Telugu (India)",      System.Array.Empty<string>()),
            ("universal/indic/dravidian/ta-IN", "ta-IN", "Tamil (India)",       System.Array.Empty<string>()),
            ("universal/indic/dravidian/kn-IN", "kn-IN", "Kannada (India)",     System.Array.Empty<string>()),
            ("universal/indic/dravidian/ml-IN", "ml-IN", "Malayalam (India)",   System.Array.Empty<string>()),

            // Other families (one leaf each)
            ("universal/germanic", null, "Germanic", new[] { "universal/germanic/en-US" }),
            ("universal/germanic/en-US", "en-US", "English (United States)",    System.Array.Empty<string>()),

            ("universal/romance", null, "Romance",  new[] { "universal/romance/fr-FR" }),
            ("universal/romance/fr-FR", "fr-FR", "French (France)",             System.Array.Empty<string>()),

            ("universal/slavic",  null, "Slavic",   new[] { "universal/slavic/ru-RU" }),
            ("universal/slavic/ru-RU", "ru-RU", "Russian (Russia)",             System.Array.Empty<string>()),

            ("universal/sinitic", null, "Sinitic",  new[] { "universal/sinitic/zh-CN" }),
            ("universal/sinitic/zh-CN", "zh-CN", "Mandarin (China)",            System.Array.Empty<string>()),

            ("universal/japonic", null, "Japonic",  new[] { "universal/japonic/ja-JP" }),
            ("universal/japonic/ja-JP", "ja-JP", "Japanese (Japan)",            System.Array.Empty<string>()),

            ("universal/koreanic", null, "Koreanic", new[] { "universal/koreanic/ko-KR" }),
            ("universal/koreanic/ko-KR", "ko-KR", "Korean (Korea)",             System.Array.Empty<string>()),

            ("universal/semitic", null, "Semitic",  new[] { "universal/semitic/ar-SA" }),
            ("universal/semitic/ar-SA", "ar-SA", "Arabic (Saudi Arabia)",       System.Array.Empty<string>()),
        };

        var b = ImmutableDictionary.CreateBuilder<string, NativityFamilyNode>(System.StringComparer.Ordinal);
        foreach (var r in rows)
            b[r.Path] = new NativityFamilyNode(
                r.Path,
                r.Tag,
                r.Display,
                r.Children.ToImmutableArray());
        return b.ToImmutable();
    }
}
