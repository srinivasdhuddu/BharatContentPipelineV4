namespace AssetFactoryService.Services;

// ─────────────────────────────────────────────────────────────────────────────
// Generative Asset Mesh (Innovation #2)
//
// Each asset can either be a *base* or a *delta* layered over another base.
// A delta stores only the parameter diff (e.g. "farmer-01 + happy + monsoon")
// without regenerating pixels. The factory looks for compatible bases before
// generating from scratch: if one exists, a MeshDelta is returned instead.
// ─────────────────────────────────────────────────────────────────────────────

public sealed record AssetMeshBase(
    Guid BaseId,
    string Category,
    string Name,
    string? Nativity,
    IReadOnlyList<string> Tags);

public sealed record AssetMeshDelta(
    Guid DeltaId,
    Guid BaseId,
    IReadOnlyDictionary<string, string> Parameters);

public interface IAssetMeshStore
{
    /// <summary>Find a registered base that can receive a delta for this request.</summary>
    AssetMeshBase? FindCompatibleBase(FactoryRequest req);
    void RegisterBase(AssetMeshBase b);
    AssetMeshDelta RegisterDelta(Guid baseId, IReadOnlyDictionary<string, string> parameters);
    int BaseCount { get; }
    int DeltaCount { get; }
}

public sealed class InMemoryAssetMeshStore : IAssetMeshStore
{
    private readonly List<AssetMeshBase> _bases = new();
    private readonly List<AssetMeshDelta> _deltas = new();
    private readonly object _lock = new();

    public int BaseCount { get { lock (_lock) return _bases.Count; } }
    public int DeltaCount { get { lock (_lock) return _deltas.Count; } }

    public AssetMeshBase? FindCompatibleBase(FactoryRequest req)
    {
        lock (_lock)
        {
            // Compatibility = exact category + case-insensitive name match + matching nativity (or base nativity null).
            return _bases.FirstOrDefault(b =>
                string.Equals(b.Category, req.Category, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(b.Name,     req.Name,     StringComparison.OrdinalIgnoreCase) &&
                (b.Nativity is null || string.Equals(b.Nativity, req.Nativity, StringComparison.OrdinalIgnoreCase)));
        }
    }

    public void RegisterBase(AssetMeshBase b)
    {
        ArgumentNullException.ThrowIfNull(b);
        lock (_lock) _bases.Add(b);
    }

    public AssetMeshDelta RegisterDelta(Guid baseId, IReadOnlyDictionary<string, string> parameters)
    {
        var delta = new AssetMeshDelta(Guid.NewGuid(), baseId, parameters);
        lock (_lock) _deltas.Add(delta);
        return delta;
    }
}
