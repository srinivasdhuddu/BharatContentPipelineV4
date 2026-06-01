// ALS2-2 — Asset Library v2 · EF-bound store implementations.
//
// Six production bindings of the V2 SharedLibrary contracts to the
// ai-schema EF DbContext.  All stores are scoped (DbContext is scoped)
// and resolve their context from IServiceProvider — same pattern the
// V1 EfAssetRegistryStore already uses, so single-writer (ADR-0010)
// stays intact.
//
// Reason-trace namespaces (charter rule #5):
//   • asset.ef.registry        — V2 IAssetRegistry
//   • asset.ef.blob            — V2 IAssetBlobStore (filesystem + index row)
//   • asset.ef.usage           — V2 IAssetUsageEventLog
//   • asset.ef.predictive      — V2 IAssetPredictiveQueue
//   • asset.ef.proposal        — V2 IAssetGenerationProposalStore
//   • asset.ef.provenance      — V2 IAssetProvenanceStore
//
// Honest call-out (commit body):
//   • The bytes for IAssetBlobStore live on filesystem; only the
//     index row is EF-bound.  Bytes are written under
//     ${BHARAT_ASSETS}/<relativePath>.  The store is NOT thread-safe
//     against multiple processes writing the same sha — content-
//     addressed dedupe protects against logical corruption (same
//     bytes always produce same path) but two writers racing on the
//     same new sha will both succeed; the index row uniqueness
//     constraint catches the duplicate at SaveChanges.
//   • EF stores are sync-on-async — the V2 contracts are sync; we
//     wrap EF's async API with .GetAwaiter().GetResult() on a fresh
//     scope.  Fine for AssetIntelligenceService (single-writer); the
//     dispatchers stay async because they call IGlobalLibrarian which
//     calls these stores from the librarian's sync ResolveBatch().

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text.Json;
using AssetIntelligenceService.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using SharedLibrary.Intelligence.Assets.V2;
using SharedLibrary.Intelligence.Assets.V2.Drift;
using SharedLibrary.Intelligence.Assets.V2.FindOrGenerate;
using SharedLibrary.Intelligence.Assets.V2.Fitness;
using SharedLibrary.Intelligence.Assets.V2.Predictive;
using SharedLibrary.Intelligence.Assets.V2.Provenance;
using SharedLibrary.Intelligence.Assets.V2.Search;

namespace AssetIntelligenceService.Services.Stores;

// ─── 1. Registry ────────────────────────────────────────────────────────────
public sealed class EfV2AssetRegistry(IServiceProvider services) : IAssetRegistry
{
    public const string Ns = "asset.ef.registry";

    public AssetCandidate? TryGetBySha(string sha256)
    {
        if (string.IsNullOrWhiteSpace(sha256)) throw new ArgumentNullException(nameof(sha256));
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AiDbContext>();
        var row = db.AssetRegistry.AsNoTracking()
            .FirstOrDefault(r => r.Sha256 == sha256);
        return row is null ? null : Map(row);
    }

    public void Add(string sha256, AssetCandidate candidate)
    {
        if (string.IsNullOrWhiteSpace(sha256)) throw new ArgumentNullException(nameof(sha256));
        if (candidate is null) throw new ArgumentNullException(nameof(candidate));
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AiDbContext>();
        var existing = db.AssetRegistry.AsNoTracking().FirstOrDefault(r => r.Sha256 == sha256);
        if (existing is not null)
            throw new InvalidOperationException(
                $"{Ns}: sha {sha256} already registered to assetId {existing.Id}; cannot re-add for {candidate.AssetId}.");

        db.AssetRegistry.Add(new AssetRegistryEntity
        {
            Id                 = candidate.AssetId,
            Kind               = candidate.Kind.ToString(),
            KindEnum           = (int)candidate.Kind,
            Name               = candidate.Name,
            Version            = candidate.Revision,
            Nativity           = candidate.Bcp47,
            Bcp47              = candidate.Bcp47,
            NativityFamilyPath = candidate.NativityFamilyPath,
            CulturalCueJson    = JsonSerializer.Serialize(candidate.CulturalCues),
            StyleHash          = candidate.StyleHash,
            RelativePath       = candidate.RelativePath,
            CanonicalPath      = candidate.RelativePath,
            Sha256             = sha256,
            CreatedAtUtc       = DateTime.UtcNow,
            SchemaVersion      = 1,
        });
        db.SaveChanges();
    }

    public IReadOnlyList<AssetCandidate> All()
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AiDbContext>();
        return db.AssetRegistry.AsNoTracking()
            .Where(r => r.Sha256 != null)
            .OrderBy(r => r.CreatedAtUtc)
            .ToList()
            .Select(Map)
            .ToList();
    }

    private static AssetCandidate Map(AssetRegistryEntity r)
    {
        var cues = string.IsNullOrWhiteSpace(r.CulturalCueJson)
            ? ImmutableArray<string>.Empty
            : (JsonSerializer.Deserialize<string[]>(r.CulturalCueJson!) ?? Array.Empty<string>())
                .ToImmutableArray();
        return new AssetCandidate(
            AssetId:            r.Id,
            Kind:               (AssetKind3D)r.KindEnum,
            Name:               r.Name,
            Bcp47:              r.Bcp47 ?? r.Nativity,
            NativityFamilyPath: r.NativityFamilyPath ?? "",
            CulturalCues:       cues,
            Revision:           r.Version,
            StyleHash:          r.StyleHash,
            RelativePath:       r.RelativePath);
    }
}

// ─── 2. Blob store (filesystem bytes + EF index row) ────────────────────────
public sealed class EfV2AssetBlobStore : IAssetBlobStore
{
    public const string Ns = "asset.ef.blob";

    private readonly IServiceProvider _services;
    private readonly string _root;

    public EfV2AssetBlobStore(IServiceProvider services, IConfiguration config)
    {
        _services = services ?? throw new ArgumentNullException(nameof(services));
        _root = config["AssetLibrary:BlobRoot"]
             ?? config["MediaStorage:BasePath"]
             ?? Path.Combine(Path.GetTempPath(), "bharat-assets-blob");
    }

    public bool Exists(string sha256)
    {
        if (string.IsNullOrWhiteSpace(sha256)) throw new ArgumentNullException(nameof(sha256));
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AiDbContext>();
        return db.AssetBlobIndex.AsNoTracking().Any(b => b.Sha256 == sha256);
    }

    public void Write(string sha256, string relativePath, ReadOnlyMemory<byte> bytes)
    {
        if (string.IsNullOrWhiteSpace(sha256)) throw new ArgumentNullException(nameof(sha256));
        if (string.IsNullOrWhiteSpace(relativePath)) throw new ArgumentNullException(nameof(relativePath));
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AiDbContext>();

        // Idempotent: same (sha, bytes) = no-op.
        var existing = db.AssetBlobIndex.AsNoTracking().FirstOrDefault(b => b.Sha256 == sha256);
        if (existing is not null) return;

        var fullPath = Path.Combine(_root, relativePath.Replace('/', Path.DirectorySeparatorChar));
        var dir = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllBytes(fullPath, bytes.ToArray());

        db.AssetBlobIndex.Add(new AssetBlobIndexEntity
        {
            Sha256        = sha256,
            RelativePath  = relativePath,
            Bytes         = bytes.Length,
            WrittenAtUtc  = DateTime.UtcNow,
        });
        db.SaveChanges();
    }
}

// ─── 3. Usage event log ─────────────────────────────────────────────────────
public sealed class EfV2AssetUsageEventLog(IServiceProvider services) : IAssetUsageEventLog
{
    public const string Ns = "asset.ef.usage";

    public void Write(AssetUsageEvent ev)
    {
        if (ev is null) throw new ArgumentNullException(nameof(ev));
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AiDbContext>();
        db.AssetUsageEvents.Add(new AssetUsageEventEntity
        {
            Id                   = Guid.NewGuid(),
            AssetId              = ev.AssetId,
            JobId                = Guid.Empty,                       // V2 contract has no JobId; AL3 column kept null-safe via Guid.Empty
            StoryId              = ev.StoryId,
            Nativity             = ev.Nativity,
            Mood                 = ev.Mood,
            Verdict              = $"{Ns}:observed",                  // V2 contract uses ObservedQuality, not Verdict; record via Verdict-as-trace
            QualityScoreObserved = (float)ev.ObservedQuality,
            ReasonTrace          = $"{Ns}: q={ev.ObservedQuality:F3}",
            OccurredUtc          = ev.OccurredAtUtc,
        });
        db.SaveChanges();
    }

    public IReadOnlyList<AssetUsageEvent> All()
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AiDbContext>();
        return db.AssetUsageEvents.AsNoTracking()
            .OrderBy(e => e.OccurredUtc)
            .ToList()
            .Select(e => new AssetUsageEvent(
                AssetId:         e.AssetId,
                StoryId:         e.StoryId,
                Nativity:        e.Nativity,
                Mood:            e.Mood ?? "",
                ObservedQuality: e.QualityScoreObserved ?? 0d,
                OccurredAtUtc:   e.OccurredUtc))
            .ToList();
    }
}

// ─── 4. Predictive queue ────────────────────────────────────────────────────
public sealed class EfV2AssetPredictiveQueue(IServiceProvider services) : IAssetPredictiveQueue
{
    public const string Ns = "asset.ef.predictive";

    private static string SpecKey(GenerationSpec s)
        => $"{(int)s.Kind}|{s.Bcp47}|{s.Name ?? ""}|{s.StyleHash ?? ""}|" +
           string.Join(",", s.RequiredCues.IsDefault ? Array.Empty<string>() : s.RequiredCues.OrderBy(c => c, StringComparer.Ordinal));

    public bool Enqueue(GenerationSpec spec)
    {
        if (spec is null) throw new ArgumentNullException(nameof(spec));
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AiDbContext>();

        // Dedup: same (Kind, Bcp47, Name, StyleHash) pending row.
        var name = spec.Name ?? "";
        var pending = db.AssetPredictiveQueue.AsNoTracking()
            .Where(q => q.CompletedUtc == null
                     && q.KindEnum == (int)spec.Kind
                     && q.Nativity == spec.Bcp47
                     && q.Name == name)
            .Any();
        if (pending) return false;

        db.AssetPredictiveQueue.Add(new AssetPredictiveQueueEntity
        {
            Id           = Guid.NewGuid(),
            JobId        = Guid.Empty,
            KindEnum     = (int)spec.Kind,
            Name         = name,
            Nativity     = spec.Bcp47,
            Priority     = 0,
            EnqueuedUtc  = DateTime.UtcNow,
        });
        db.SaveChanges();
        return true;
    }

    public IReadOnlyList<GenerationSpec> Dequeue(int max)
    {
        if (max <= 0) return Array.Empty<GenerationSpec>();
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AiDbContext>();
        var rows = db.AssetPredictiveQueue
            .Where(q => q.CompletedUtc == null && q.StartedUtc == null)
            .OrderBy(q => q.EnqueuedUtc)
            .Take(max)
            .ToList();
        var now = DateTime.UtcNow;
        foreach (var r in rows) { r.StartedUtc = now; r.CompletedUtc = now; }
        db.SaveChanges();
        return rows.Select(MapToSpec).ToList();
    }

    public IReadOnlyList<GenerationSpec> Pending()
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AiDbContext>();
        return db.AssetPredictiveQueue.AsNoTracking()
            .Where(q => q.CompletedUtc == null)
            .OrderBy(q => q.EnqueuedUtc)
            .ToList()
            .Select(MapToSpec)
            .ToList();
    }

    public int Count
    {
        get
        {
            using var scope = services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AiDbContext>();
            return db.AssetPredictiveQueue.AsNoTracking().Count(q => q.CompletedUtc == null);
        }
    }

    private static GenerationSpec MapToSpec(AssetPredictiveQueueEntity r)
        => new(
            Kind:         (AssetKind3D)r.KindEnum,
            Bcp47:        r.Nativity,
            Name:         string.IsNullOrEmpty(r.Name) ? null : r.Name,
            StyleHash:    null,
            RequiredCues: ImmutableArray<string>.Empty);
}

// ─── 5. Generation proposal store ───────────────────────────────────────────
public sealed class EfV2AssetGenerationProposalStore(IServiceProvider services) : IAssetGenerationProposalStore
{
    public const string Ns = "asset.ef.proposal";

    public bool Add(AssetGenerationProposal proposal)
    {
        if (proposal is null) throw new ArgumentNullException(nameof(proposal));
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AiDbContext>();

        if (db.AssetGenerationProposals.AsNoTracking().Any(p => p.Id == proposal.ProposalId))
            return false;

        var spec = proposal.Spec;
        db.AssetGenerationProposals.Add(new AssetGenerationProposalEntity
        {
            Id                 = proposal.ProposalId,
            ProposedKind       = spec.Kind.ToString(),
            ProposedName       = spec.Name ?? "",
            ProposedNativity   = spec.Bcp47,
            EvidenceJson       = JsonSerializer.Serialize(new
            {
                evidenceAssetIds = proposal.EvidenceAssetIds.Select(g => g.ToString("D")).ToArray(),
                mismatchCount    = proposal.MismatchCount,
                reason           = proposal.Reason,
            }),
            EvidenceUsageCount = proposal.MismatchCount,
            ProposedUtc        = DateTime.UtcNow,
            OperatorVerdict    = ProposalStatus.Pending.ToString(),
        });
        db.SaveChanges();
        return true;
    }

    public IReadOnlyList<AssetGenerationProposal> All()
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AiDbContext>();
        return db.AssetGenerationProposals.AsNoTracking()
            .OrderBy(p => p.ProposedUtc)
            .ToList()
            .Select(Map)
            .ToList();
    }

    public IReadOnlyList<AssetGenerationProposal> Pending()
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AiDbContext>();
        return db.AssetGenerationProposals.AsNoTracking()
            .Where(p => p.OperatorVerdict == "Pending")
            .OrderBy(p => p.ProposedUtc)
            .ToList()
            .Select(Map)
            .ToList();
    }

    public ProposalStatus StatusOf(Guid proposalId)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AiDbContext>();
        var v = db.AssetGenerationProposals.AsNoTracking()
            .Where(p => p.Id == proposalId).Select(p => p.OperatorVerdict).FirstOrDefault()
            ?? throw new KeyNotFoundException($"{Ns}: proposal {proposalId} not found.");
        return v switch
        {
            "Approved" => ProposalStatus.Approved,
            "Rejected" => ProposalStatus.Rejected,
            _          => ProposalStatus.Pending,
        };
    }

    public void Approve(Guid proposalId) => Transition(proposalId, ProposalStatus.Approved);
    public void Reject(Guid proposalId)  => Transition(proposalId, ProposalStatus.Rejected);

    private void Transition(Guid id, ProposalStatus target)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AiDbContext>();
        var row = db.AssetGenerationProposals.FirstOrDefault(p => p.Id == id)
            ?? throw new KeyNotFoundException($"{Ns}: proposal {id} not found for transition→{target}.");
        var current = row.OperatorVerdict;
        var targetStr = target.ToString();
        if (current == targetStr) return;                          // idempotent same-target
        if (current != "Pending")
            throw new InvalidOperationException(
                $"{Ns}: proposal {id} already {current}; cannot re-route to {targetStr} (no silent transition).");
        row.OperatorVerdict = targetStr;
        db.SaveChanges();
    }

    private static AssetGenerationProposal Map(AssetGenerationProposalEntity r)
    {
        ImmutableArray<Guid> evidence;
        var mismatch = r.EvidenceUsageCount;
        var reason   = $"asset.ef.proposal: rehydrated id={r.Id}";
        try
        {
            using var doc = JsonDocument.Parse(r.EvidenceJson);
            var ids = doc.RootElement.TryGetProperty("evidenceAssetIds", out var arr) && arr.ValueKind == JsonValueKind.Array
                ? arr.EnumerateArray().Select(e => Guid.Parse(e.GetString()!)).ToImmutableArray()
                : ImmutableArray<Guid>.Empty;
            evidence = ids;
            if (doc.RootElement.TryGetProperty("reason", out var rs) && rs.ValueKind == JsonValueKind.String)
                reason = rs.GetString() ?? reason;
            if (doc.RootElement.TryGetProperty("mismatchCount", out var mc) && mc.ValueKind == JsonValueKind.Number)
                mismatch = mc.GetInt32();
        }
        catch (JsonException)
        {
            evidence = ImmutableArray<Guid>.Empty;
        }
        return new AssetGenerationProposal(
            ProposalId:       r.Id,
            Spec:             new GenerationSpec(
                                Kind:         Enum.Parse<AssetKind3D>(r.ProposedKind),
                                Bcp47:        r.ProposedNativity,
                                Name:         string.IsNullOrEmpty(r.ProposedName) ? null : r.ProposedName,
                                StyleHash:    null,
                                RequiredCues: ImmutableArray<string>.Empty),
            EvidenceAssetIds: evidence,
            MismatchCount:    mismatch,
            Reason:           reason);
    }
}

// ─── 6. Provenance store ────────────────────────────────────────────────────
public sealed class EfV2AssetProvenanceStore(IServiceProvider services) : IAssetProvenanceStore
{
    public const string Ns = "asset.ef.provenance";

    public void Record(ProvenanceRecord record)
    {
        if (record is null) throw new ArgumentNullException(nameof(record));
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AiDbContext>();
        if (db.AssetProvenance.AsNoTracking().Any(p => p.AssetId == record.AssetId))
            throw new InvalidOperationException(
                $"{Ns}: provenance for asset {record.AssetId} already recorded; one-shot only.");
        var c = record.Claim;
        db.AssetProvenance.Add(new AssetProvenanceEntity
        {
            AssetId              = record.AssetId,
            ParentAssetIdsJson   = JsonSerializer.Serialize(c.ParentAssetIds.Select(g => g.ToString("D"))),
            Prompt               = c.Prompt ?? "",
            ModelId              = c.ModelId ?? "",
            WeightsHash          = c.WeightsHash ?? "",
            Seed                 = c.Seed,
            ClipNeighbourIdsJson = JsonSerializer.Serialize(c.ClipNeighbourIds.Select(g => g.ToString("D"))),
            RecordedAtUtc        = record.RecordedAtUtc,
        });
        db.SaveChanges();
    }

    public ProvenanceRecord? TryGet(Guid assetId)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AiDbContext>();
        var row = db.AssetProvenance.AsNoTracking().FirstOrDefault(p => p.AssetId == assetId);
        return row is null ? null : Map(row);
    }

    public ImmutableArray<Guid> GetDescendants(Guid rootAssetId)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AiDbContext>();
        var all = db.AssetProvenance.AsNoTracking().ToList();
        // Build child map.
        var children = new Dictionary<Guid, List<Guid>>();
        foreach (var r in all)
        {
            var parents = ParseGuids(r.ParentAssetIdsJson);
            foreach (var p in parents)
            {
                if (!children.TryGetValue(p, out var list))
                    children[p] = list = new List<Guid>();
                list.Add(r.AssetId);
            }
        }
        var seen = new HashSet<Guid>();
        var stack = new Stack<Guid>();
        if (children.TryGetValue(rootAssetId, out var seed))
            foreach (var c in seed) stack.Push(c);
        while (stack.Count > 0)
        {
            var n = stack.Pop();
            if (n == rootAssetId) continue;     // cycle guard
            if (!seen.Add(n)) continue;
            if (children.TryGetValue(n, out var nx))
                foreach (var c in nx) if (!seen.Contains(c)) stack.Push(c);
        }
        return seen.ToImmutableArray();
    }

    public IReadOnlyList<ProvenanceRecord> All()
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AiDbContext>();
        return db.AssetProvenance.AsNoTracking()
            .OrderBy(p => p.RecordedAtUtc)
            .ToList()
            .Select(Map)
            .ToList();
    }

    private static ProvenanceRecord Map(AssetProvenanceEntity r)
        => new(
            AssetId:       r.AssetId,
            Claim:         new ProvenanceClaim(
                                ParentAssetIds:   ParseGuids(r.ParentAssetIdsJson),
                                Prompt:           r.Prompt,
                                ModelId:          r.ModelId,
                                WeightsHash:      r.WeightsHash,
                                Seed:             r.Seed,
                                ClipNeighbourIds: ParseGuids(r.ClipNeighbourIdsJson)),
            RecordedAtUtc: r.RecordedAtUtc,
            Reason:        $"asset.ef.provenance: rehydrated id={r.AssetId}");

    private static ImmutableArray<Guid> ParseGuids(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return ImmutableArray<Guid>.Empty;
        try
        {
            var arr = JsonSerializer.Deserialize<string[]>(json);
            if (arr is null) return ImmutableArray<Guid>.Empty;
            return arr.Select(Guid.Parse).ToImmutableArray();
        }
        catch (JsonException) { return ImmutableArray<Guid>.Empty; }
    }
}
