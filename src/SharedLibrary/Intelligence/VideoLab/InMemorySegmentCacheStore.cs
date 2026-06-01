// VL.2 — In-memory segment cache (cold-start).
// Production swap = EF-backed `vlab.SegmentCache` table inside VideoLabService.
using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SharedLibrary.Contracts.VideoLab.V1;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed class InMemorySegmentCacheStore : ISegmentCacheStore
{
    private readonly ConcurrentDictionary<string, SegmentCacheEntry> _entries = new(StringComparer.Ordinal);

    public Task<SegmentCacheEntry?> FindByHashAsync(string contentHash, CancellationToken ct = default)
    {
        if (_entries.TryGetValue(contentHash, out var entry))
        {
            // Bump LastUsed + HitCount on every read (LRU bookkeeping).
            var bumped = entry with { LastUsedAtUtc = DateTime.UtcNow, HitCount = entry.HitCount + 1 };
            _entries[contentHash] = bumped;
            return Task.FromResult<SegmentCacheEntry?>(bumped);
        }
        return Task.FromResult<SegmentCacheEntry?>(null);
    }

    public Task UpsertAsync(SegmentCacheEntry entry, CancellationToken ct = default)
    {
        _entries[entry.ContentHash] = entry;
        return Task.CompletedTask;
    }

    public Task<int> EvictOlderThanAsync(DateTime threshold, CancellationToken ct = default)
    {
        var toEvict = _entries.Where(kv => kv.Value.LastUsedAtUtc < threshold).Select(kv => kv.Key).ToList();
        foreach (var key in toEvict) _entries.TryRemove(key, out _);
        return Task.FromResult(toEvict.Count);
    }
}
