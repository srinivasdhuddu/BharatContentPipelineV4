// AI.7 — InProcessReadinessGate.
//
// Tracks per-job resolution state in a ConcurrentDictionary.  When the
// resolution count for a manifest hits Items.Count, returns the
// AssetReadyEvent the caller MUST publish on the bus (we keep this method
// pure-in-process so the bus binding stays at the call-site — easy to test).
//
// SQL-backed durable variant lands at AI.x+ (survives service restart).

using System.Collections.Concurrent;
using SharedLibrary.Contracts.Asset.V1;

namespace SharedLibrary.Intelligence.Assets;

public sealed class InProcessReadinessGate : IReadinessGate
{
    private sealed class Tracker
    {
        public required AssetManifestV1 Manifest { get; init; }
        public ConcurrentDictionary<string, AssetResolution> ByItemKey { get; } = new(StringComparer.Ordinal);
        public bool Fired;
    }

    private readonly ConcurrentDictionary<Guid, Tracker> _byManifestId = new();

    public Task RegisterManifestAsync(AssetManifestV1 manifest, CancellationToken ct)
    {
        _byManifestId.TryAdd(manifest.Id, new Tracker { Manifest = manifest });
        return Task.CompletedTask;
    }

    public Task<AssetReadyEvent?> RecordResolutionAsync(AssetResolution resolution, CancellationToken ct)
    {
        if (!_byManifestId.TryGetValue(resolution.ManifestId, out var tracker))
            return Task.FromResult<AssetReadyEvent?>(null);

        tracker.ByItemKey[resolution.AssetItemKey] = resolution;

        // Are we 100% terminal?  A Miss without a GenerationJobId is non-terminal.
        var totalItems = tracker.Manifest.Items.Count;
        if (tracker.ByItemKey.Count < totalItems)
            return Task.FromResult<AssetReadyEvent?>(null);

        var anyPending = tracker.ByItemKey.Values.Any(r =>
            r.Verdict == AssetResolutionVerdict.Miss && r.GenerationJobId is null);
        if (anyPending)
            return Task.FromResult<AssetReadyEvent?>(null);

        // First thread to flip Fired wins the publish.
        lock (tracker)
        {
            if (tracker.Fired) return Task.FromResult<AssetReadyEvent?>(null);
            tracker.Fired = true;
        }

        var reused = tracker.ByItemKey.Values.Count(r => r.Verdict != AssetResolutionVerdict.Miss);
        var generated = totalItems - reused;

        return Task.FromResult<AssetReadyEvent?>(new AssetReadyEvent(
            JobId:           tracker.Manifest.JobId,
            ManifestId:      tracker.Manifest.Id,
            TotalItems:      totalItems,
            ReusedItems:     reused,
            GeneratedItems:  generated,
            ReadyAtUtc:      DateTime.UtcNow));
    }
}
