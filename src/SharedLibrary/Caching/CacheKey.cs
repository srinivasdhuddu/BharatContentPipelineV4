using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace SharedLibrary.Caching;

/// <summary>
/// PERF.3 — namespaced cache-key helpers.  Single source of truth for the four
/// namespaces tracked by <c>docs/perf-budgets.md §3</c>.  Always go through this
/// class — never hand-roll cache keys.
///
/// Layout: <c>{namespace}:{schemaVersion}:{contentHash}</c> — so a contract bump
/// (WIRE.4 / ADR-0008) auto-invalidates all entries without a sweep.
/// </summary>
public static class CacheKey
{
    private const int SchemaVersion = 1;

    public static string Script(string promptHash) => Make("script", promptHash);
    public static string Translation(string sourceLang, string targetLang, string contentHash) =>
        Make("translate", $"{sourceLang}-{targetLang}", contentHash);
    public static string Image(string clipKey) => Make("image", clipKey);
    public static string BgmMood(string moodToken, int sceneNumber) =>
        Make("bgm", moodToken, sceneNumber.ToString(CultureInfo.InvariantCulture));

    /// <summary>Generic — joins parts under a namespace + schema-version prefix.</summary>
    public static string Make(string ns, params string[] parts) =>
        $"{ns}:v{SchemaVersion}:{string.Join('|', parts)}";

    /// <summary>SHA-256 the input → first 32 hex chars.  Stable, collision-safe enough for cache keys.</summary>
    public static string Hash(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        var sb = new StringBuilder(32);
        for (var i = 0; i < 16; i++) sb.Append(bytes[i].ToString("x2"));
        return sb.ToString();
    }
}
