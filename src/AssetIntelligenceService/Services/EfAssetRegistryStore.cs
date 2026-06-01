// AI.0 — EfAssetRegistryStore.
//
// EF Core-backed AssetRegistry store (single writer, schema 'ai').
// Implements the IAssetRegistryStore seam from SharedLibrary so the
// FsGlobalLibrarian can stay framework-agnostic.

using AssetIntelligenceService.Data;
using Microsoft.EntityFrameworkCore;
using SharedLibrary.Contracts.Asset.V1;
using SharedLibrary.Intelligence.Assets;

namespace AssetIntelligenceService.Services;

public sealed class EfAssetRegistryStore(IServiceProvider services) : IAssetRegistryStore
{
    public async Task<AssetRegistryEntry?> FindByKeyAsync(
        AssetKind kind, string name, string nativity, string styleHash, CancellationToken ct)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AiDbContext>();
        var kindStr = kind.ToString();
        var row = await db.AssetRegistry
            .AsNoTracking()
            .Where(r => r.Kind == kindStr && r.Name == name && r.Nativity == nativity && r.StyleHash == styleHash)
            .OrderByDescending(r => r.Version)
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);
        return row is null ? null : Map(row);
    }

    public async Task<int> NextVersionAsync(AssetKind kind, string name, CancellationToken ct)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AiDbContext>();
        var kindStr = kind.ToString();
        var max = await db.AssetRegistry
            .Where(r => r.Kind == kindStr && r.Name == name)
            .Select(r => (int?)r.Version)
            .MaxAsync(ct).ConfigureAwait(false);
        return (max ?? 0) + 1;
    }

    public async Task InsertAsync(AssetRegistryEntry entry, CancellationToken ct)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AiDbContext>();
        db.AssetRegistry.Add(new AssetRegistryEntity
        {
            Id                = entry.Id,
            Kind              = entry.Kind.ToString(),
            Name              = entry.Name,
            Version           = entry.Version,
            Nativity          = entry.Nativity,
            StyleHash         = entry.StyleHash,
            ClipEmbeddingJson = entry.ClipEmbeddingJson,
            QualityScore      = entry.QualityScore,
            RelativePath      = entry.RelativePath,
            CreatedAtUtc      = entry.CreatedAtUtc,
        });
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    private static AssetRegistryEntry Map(AssetRegistryEntity r) => new(
        Id:                r.Id,
        Kind:              Enum.Parse<AssetKind>(r.Kind),
        Name:              r.Name,
        Version:           r.Version,
        Nativity:          r.Nativity,
        StyleHash:         r.StyleHash,
        ClipEmbeddingJson: r.ClipEmbeddingJson,
        QualityScore:      r.QualityScore,
        RelativePath:      r.RelativePath,
        CreatedAtUtc:      r.CreatedAtUtc);
}
