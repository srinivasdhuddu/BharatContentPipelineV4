using System.Collections.Concurrent;

namespace AssetFactoryService.Services;

public interface IAssetRegistry
{
    AssetRecord Add(AssetRecord record);
    AssetRecord? Get(Guid assetId);
    AssetRecord? TouchUsage(Guid assetId, DateTime nowUtc);
    AssetRecord? FindReusable(string category, string name, string? nativity, string? behavior, double reuseThreshold);
    IReadOnlyList<AssetRecord> All();
    int Count { get; }
}

/// <summary>
/// In-memory, thread-safe registry. Real persistence (SQL or file-tree scan)
/// lands in Slice 5 follow-up, same interface.
/// </summary>
public sealed class InMemoryAssetRegistry : IAssetRegistry
{
    private readonly ConcurrentDictionary<Guid, AssetRecord> _byId = new();

    public int Count => _byId.Count;

    public AssetRecord Add(AssetRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        _byId[record.AssetId] = record;
        return record;
    }

    public AssetRecord? Get(Guid id) => _byId.TryGetValue(id, out var r) ? r : null;

    public AssetRecord? TouchUsage(Guid id, DateTime nowUtc)
    {
        if (!_byId.TryGetValue(id, out var r)) return null;
        var updated = r with { UseCount = r.UseCount + 1, LastUsedAtUtc = nowUtc };
        _byId[id] = updated;
        return updated;
    }

    public AssetRecord? FindReusable(string category, string name, string? nativity, string? behavior, double reuseThreshold)
    {
        // Best candidate by StyleMatch that matches category+name+nativity+behavior AND meets reuse threshold.
        // Behavior must match (or both be null) so "Ram standing" vs "Ram praying" don't collide — those are
        // resolved via the Asset Mesh delta path instead.
        var behaviorKey = behavior ?? "";
        return _byId.Values
            .Where(a =>
                string.Equals(a.Category, category, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(a.Name,     name,     StringComparison.OrdinalIgnoreCase) &&
                (nativity is null || string.Equals(a.Nativity, nativity, StringComparison.OrdinalIgnoreCase)) &&
                string.Equals(ExtractBehavior(a), behaviorKey, StringComparison.OrdinalIgnoreCase) &&
                a.StyleMatch >= reuseThreshold)
            .OrderByDescending(a => a.StyleMatch)
            .FirstOrDefault();
    }

    // AssetRecord does not currently carry Behavior; we fold it into Tags under the "behavior:" prefix
    // so registry matching stays a function of the record alone. Records without that tag match a null
    // request behavior (the common case).
    private static string ExtractBehavior(AssetRecord a)
    {
        var t = a.Tags?.FirstOrDefault(x => x.StartsWith("behavior:", StringComparison.OrdinalIgnoreCase));
        return t is null ? "" : t.Substring("behavior:".Length);
    }

    public IReadOnlyList<AssetRecord> All() => _byId.Values.ToList();
}
