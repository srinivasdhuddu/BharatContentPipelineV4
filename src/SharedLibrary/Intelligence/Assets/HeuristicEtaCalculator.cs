// AI.3 — HeuristicEtaCalculator.
//
// time = (Σ missing × avgGenSec(kind, nativity)) + queueDepth × avgWaitSec
//
// Per-(kind, nativity) averages live in ai.GenerationStats; cold-start uses
// the static defaults locked here.  Indian nativities run ~25 % slower than
// "generic" (nativity-guard retries inflate the time per tracker §3.2 #5).
// P90 = P50 × 1.4.

using SharedLibrary.Contracts.Asset.V1;

namespace SharedLibrary.Intelligence.Assets;

public sealed class HeuristicEtaCalculator : IEtaCalculator
{
    // Locked cold-start averages, in seconds.  Keyed by AssetKind.
    // Production override comes from ai.GenerationStats at AI.x+.
    private static readonly IReadOnlyDictionary<AssetKind, int> AvgGenSec = new Dictionary<AssetKind, int>
    {
        [AssetKind.Character]  = 90,    // gpt-image-1 / Azure DALL-E
        [AssetKind.Background] = 75,
        [AssetKind.Prop]       = 60,
        [AssetKind.Voice]      = 45,    // Sarvam TTS
        [AssetKind.Bgm]        = 0,     // licensed pool — no generation latency
        [AssetKind.Other]      = 60,
    };

    private const int AvgWaitSecPerQueueItem = 30;  // worker pool latency
    private const float NativityWeightIndia  = 1.25f;

    private static readonly HashSet<string> IndianNativities = new(StringComparer.OrdinalIgnoreCase)
    {
        "telugu", "hindi", "tamil", "kannada", "malayalam", "marathi", "bengali", "gujarati",
    };

    public Task<EtaRange> EstimateAsync(
        AssetManifestV1 manifest,
        IReadOnlyList<AssetResolution> resolutions,
        int currentQueueDepth,
        CancellationToken ct)
    {
        var resolvedKeys = resolutions
            .Where(r => r.Verdict != AssetResolutionVerdict.Miss)
            .Select(r => r.AssetItemKey)
            .ToHashSet(StringComparer.Ordinal);

        var missingItems = manifest.Items
            .Where(i => !resolvedKeys.Contains(i.Key))
            .ToList();

        var nativityWeighted = missingItems.Any(i => IndianNativities.Contains(i.Nativity));

        var genSec = 0f;
        foreach (var item in missingItems)
        {
            var avg = AvgGenSec.TryGetValue(item.Kind, out var s) ? s : 60;
            if (IndianNativities.Contains(item.Nativity)) avg = (int)(avg * NativityWeightIndia);
            genSec += avg;
        }

        var waitSec = currentQueueDepth * AvgWaitSecPerQueueItem;
        var p50 = (int)Math.Ceiling(genSec + waitSec);
        var p90 = (int)Math.Ceiling(p50 * 1.4f);

        return Task.FromResult(new EtaRange(
            P50Seconds:       p50,
            P90Seconds:       p90,
            PrimaryLanguage:  manifest.PrimaryLanguage,
            NativityWeighted: nativityWeighted));
    }
}
