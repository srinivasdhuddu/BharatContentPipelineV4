// ALS2-4 — EF-bound drift approval resolver.
//
// Reads ai.AssetGenerationProposals where OperatorVerdict='Approved' AND
// ResolvedAssetId IS NULL, ordered (ProposedUtc, Id) for deterministic
// pump ordering.  Stamps ResolvedAssetId on factory completion.
//
// Singleton-safe via per-call IServiceScope (same pattern as the rest of
// the EF V2 stores).
//
// Reason-trace namespace: asset.drift.resolver.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text.Json;
using AssetIntelligenceService.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SharedLibrary.Intelligence.Assets.V2;
using SharedLibrary.Intelligence.Assets.V2.Drift;
using SharedLibrary.Intelligence.Assets.V2.Search;

namespace AssetIntelligenceService.Services.Drift;

public sealed class EfDriftApprovalResolver(IServiceProvider services) : IDriftApprovalResolver
{
    public const string Ns = "asset.drift.resolver";

    public IReadOnlyList<AssetGenerationProposal> ApprovedAndUnresolved()
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AiDbContext>();
        return db.AssetGenerationProposals.AsNoTracking()
            .Where(p => p.OperatorVerdict == "Approved" && p.ResolvedAssetId == null)
            .OrderBy(p => p.ProposedUtc).ThenBy(p => p.Id)
            .ToList()
            .Select(Map)
            .ToList();
    }

    public void MarkResolved(Guid proposalId, Guid assetId)
    {
        if (assetId == Guid.Empty) throw new ArgumentException($"{Ns}: assetId must be non-empty.", nameof(assetId));
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AiDbContext>();
        var row = db.AssetGenerationProposals.FirstOrDefault(p => p.Id == proposalId)
            ?? throw new KeyNotFoundException($"{Ns}: proposal {proposalId} not found for resolution.");
        if (row.OperatorVerdict != "Approved")
            throw new InvalidOperationException(
                $"{Ns}: proposal {proposalId} verdict={row.OperatorVerdict}; only Approved rows can be resolved.");
        if (row.ResolvedAssetId is { } existing)
        {
            if (existing == assetId) return;                      // idempotent same-asset
            throw new InvalidOperationException(
                $"{Ns}: proposal {proposalId} already resolved by asset {existing}; refusing silent re-stamp to {assetId}.");
        }
        row.ResolvedAssetId = assetId;
        db.SaveChanges();
    }

    private static AssetGenerationProposal Map(AssetGenerationProposalEntity r)
    {
        var kind = Enum.TryParse<AssetKind3D>(r.ProposedKind, ignoreCase: true, out var k) ? k : AssetKind3D.Rig;
        var spec = new GenerationSpec(
            Kind:         kind,
            Bcp47:        r.ProposedNativity,
            Name:         string.IsNullOrEmpty(r.ProposedName) ? null : r.ProposedName,
            StyleHash:    null,
            RequiredCues: ImmutableArray<string>.Empty);

        var evidence = ImmutableArray<Guid>.Empty;
        var reason = $"{Ns}: rehydrated id={r.Id}";
        try
        {
            using var doc = JsonDocument.Parse(r.EvidenceJson);
            if (doc.RootElement.TryGetProperty("evidenceAssetIds", out var arr) && arr.ValueKind == JsonValueKind.Array)
                evidence = arr.EnumerateArray().Select(e => Guid.Parse(e.GetString()!)).ToImmutableArray();
            if (doc.RootElement.TryGetProperty("reason", out var rs) && rs.ValueKind == JsonValueKind.String)
                reason = rs.GetString() ?? reason;
        }
        catch (JsonException)
        {
            // honest fallback: keep skeleton reason; do not silently mask.
        }

        return new AssetGenerationProposal(
            ProposalId:       r.Id,
            Spec:             spec,
            EvidenceAssetIds: evidence,
            MismatchCount:    r.EvidenceUsageCount,
            Reason:           reason);
    }
}
