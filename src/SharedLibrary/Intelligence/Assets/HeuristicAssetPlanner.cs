// AI.1 — HeuristicAssetPlanner (cold-start, no LLM).
//
// Extracts asset items from a script via deterministic regex passes:
//   • Characters: capitalised proper nouns appearing in dialogue lines + "narrator".
//   • Backgrounds: scene-tag patterns "[SCENE: ...]" or "Setting: ..." or first sentence.
//   • Voice: one Voice item per language × character (incl. narrator).
//   • Bgm: one Bgm item per scene mood (deferred — empty in cold-start).
//
// All output is tagged Source = "heuristic-cold-start" so MLN.x trainers can
// filter it out of supervised data.  Every nativity defaults to the primary
// language's nativity (Telugu→telugu, etc.); production (LLM-based) variant
// will refine per-character.

using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using SharedLibrary.Contracts.Asset.V1;

namespace SharedLibrary.Intelligence.Assets;

public sealed class HeuristicAssetPlanner : IAssetPlanner
{
    // Match dialogue prefixes like "NAME:" (any character id) at line start.
    private static readonly Regex SpeakerLine = new(
        @"^\s*(?<speaker>[A-Z][A-Za-z]{2,30})\s*:",
        RegexOptions.Compiled | RegexOptions.Multiline);

    // Match scene tags / settings.
    private static readonly Regex SceneTag = new(
        @"\[SCENE\s+\d*\s*:?\s*(?<setting>[^\]]+)\]|Setting\s*:\s*(?<s2>[^\r\n]+)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // Map primary language → nativity hint.
    private static readonly Dictionary<string, string> NativityMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["te"] = "telugu", ["telugu"] = "telugu",
        ["hi"] = "hindi",  ["hindi"]  = "hindi",
        ["ta"] = "tamil",  ["tamil"]  = "tamil",
        ["kn"] = "kannada",["kannada"]= "kannada",
        ["ml"] = "malayalam",["malayalam"] = "malayalam",
        ["en"] = "generic",["english"]= "generic",
    };

    public Task<AssetManifestV1> PlanAsync(
        Guid jobId,
        string scriptText,
        string primaryLanguage,
        IReadOnlyList<string> languages,
        CancellationToken ct)
    {
        var nativity = NativityMap.TryGetValue(primaryLanguage ?? "en", out var n) ? n : "generic";
        var styleHash = StyleHash(primaryLanguage, nativity);

        // ── Characters (incl. narrator) ──────────────────────────────────────
        var charactersByName = new Dictionary<string, HashSet<int>>(StringComparer.OrdinalIgnoreCase)
        {
            ["narrator"] = new(),
        };

        var sceneNumber = 0;
        foreach (var line in (scriptText ?? "").Split('\n'))
        {
            if (SceneTag.IsMatch(line)) sceneNumber++;
            var m = SpeakerLine.Match(line);
            if (!m.Success) continue;
            var speaker = m.Groups["speaker"].Value.Trim();
            if (string.Equals(speaker, "scene", StringComparison.OrdinalIgnoreCase)) continue;
            if (!charactersByName.TryGetValue(speaker, out var scenes))
                charactersByName[speaker] = scenes = new HashSet<int>();
            scenes.Add(sceneNumber == 0 ? 1 : sceneNumber);
        }
        // Narrator is always required across all scenes 1..max.
        var maxScene = Math.Max(1, sceneNumber);
        charactersByName["narrator"] = Enumerable.Range(1, maxScene).ToHashSet();

        var items = new List<AssetItem>();
        foreach (var (name, scenes) in charactersByName)
        {
            items.Add(new AssetItem(
                AssetKind.Character,
                name.ToLowerInvariant(),
                nativity,
                styleHash,
                scenes.OrderBy(x => x).ToList()));
        }

        // ── Backgrounds — one per detected scene tag (deduped by setting text) ──
        var backgrounds = new Dictionary<string, HashSet<int>>(StringComparer.OrdinalIgnoreCase);
        var bgSceneCursor = 0;
        foreach (Match m in SceneTag.Matches(scriptText ?? ""))
        {
            bgSceneCursor++;
            var setting = (m.Groups["setting"].Value + m.Groups["s2"].Value).Trim();
            if (string.IsNullOrWhiteSpace(setting)) setting = $"scene-{bgSceneCursor}";
            // collapse to lowercase-slug, max 60 chars.
            var slug = Regex.Replace(setting.ToLowerInvariant(), @"[^a-z0-9]+", "-").Trim('-');
            if (slug.Length > 60) slug = slug[..60];
            if (!backgrounds.TryGetValue(slug, out var refs))
                backgrounds[slug] = refs = new HashSet<int>();
            refs.Add(bgSceneCursor);
        }
        foreach (var (slug, scenes) in backgrounds)
        {
            items.Add(new AssetItem(
                AssetKind.Background,
                slug,
                nativity,
                styleHash,
                scenes.OrderBy(x => x).ToList()));
        }

        // ── Voice — one Voice item per (language × character).  Narrator first ──
        foreach (var lang in (languages ?? Array.Empty<string>()).DefaultIfEmpty(primaryLanguage ?? "en"))
        {
            var voiceNativity = NativityMap.TryGetValue(lang ?? "en", out var vn) ? vn : "generic";
            foreach (var charName in charactersByName.Keys)
            {
                items.Add(new AssetItem(
                    AssetKind.Voice,
                    $"{charName.ToLowerInvariant()}-{lang}",
                    voiceNativity,
                    styleHash,
                    charactersByName[charName].OrderBy(x => x).ToList()));
            }
        }

        var manifest = new AssetManifestV1(
            Id:              Guid.NewGuid(),
            JobId:           jobId,
            PrimaryLanguage: primaryLanguage ?? "en",
            Languages:       (languages ?? new[] { primaryLanguage ?? "en" }).ToList(),
            Items:           items,
            PlannedAtUtc:    DateTime.UtcNow,
            Source:          "heuristic-cold-start");

        return Task.FromResult(manifest);
    }

    private static string StyleHash(string? primaryLanguage, string nativity)
    {
        var input = $"{primaryLanguage}|{nativity}|cold-start-v1";
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes)[..16].ToLowerInvariant();
    }
}
