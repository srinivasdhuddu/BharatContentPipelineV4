// AI.2 — ExactKeyAvailabilityProbe (stage 1 only).
//
// Queries IGlobalLibrarian for the (kind, name, nativity, styleHash) tuple.
// Stage 2 (CLIP cosine ≥ 0.92) lands at MLN.1; stage 3 (LLM story-fit) at AI.8.
// Both stages fall through to Miss in this cold-start impl.

using SharedLibrary.Contracts.Asset.V1;

namespace SharedLibrary.Intelligence.Assets;

public sealed class ExactKeyAvailabilityProbe(IGlobalLibrarian librarian) : IAvailabilityProbe
{
    private readonly IGlobalLibrarian _librarian = librarian;

    public async Task<AssetResolution> ProbeAsync(
        Guid jobId, Guid manifestId, AssetItem item, CancellationToken ct)
    {
        var hit = await _librarian.FindByKeyAsync(item.Kind, item.Name, item.Nativity, item.StyleHash, ct).ConfigureAwait(false);

        if (hit is not null)
        {
            return new AssetResolution(
                Id:              Guid.NewGuid(),
                JobId:           jobId,
                ManifestId:      manifestId,
                AssetItemKey:    item.Key,
                Verdict:         AssetResolutionVerdict.ExactKeyHit,
                RegistryAssetId: hit.Id,
                GenerationJobId: null,
                ResolvedAtUtc:   DateTime.UtcNow);
        }

        // TODO MLN.1 — CLIP cosine probe goes here.
        // TODO AI.8  — LLM story-fit probe goes here.

        return new AssetResolution(
            Id:              Guid.NewGuid(),
            JobId:           jobId,
            ManifestId:      manifestId,
            AssetItemKey:    item.Key,
            Verdict:         AssetResolutionVerdict.Miss,
            RegistryAssetId: null,
            GenerationJobId: Guid.NewGuid(),
            ResolvedAtUtc:   DateTime.UtcNow);
    }
}
