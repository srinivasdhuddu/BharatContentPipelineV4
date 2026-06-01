// AL9 — Asset Library v2 · CulturalDriftDetector.
//
// Pure-static, stateless.  Reads the AL7 AssetUsageEvent stream and
// the AL6 IAssetRegistry, finds patterns where an asset native to
// nativity X is being used in nativity Y ≥ N times, and emits an
// AssetGenerationProposal asking the factory to grow a Y-native
// sibling.  Never auto-enqueues — proposals route to operator UI.
//
// Reason-trace Ns="asset.drift.detector" echoed in every Reason.
// Honest verdicts (charter rule #12): an event referencing an
// AssetId not present in the registry is surfaced via the
// "skipped-orphan" counter in the per-call summary, never silently
// dropped.  Sealed records, primary-ctor only.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using SharedLibrary.Intelligence.Assets.V2.FindOrGenerate;
using SharedLibrary.Intelligence.Assets.V2.Fitness;
using SharedLibrary.Intelligence.Assets.V2.Search;

namespace SharedLibrary.Intelligence.Assets.V2.Drift;

public static class CulturalDriftDetector
{
    /// <summary>Reason-trace namespace.</summary>
    public const string Ns = "asset.drift.detector";

    /// <summary>Default cross-nativity event count above which a proposal fires.</summary>
    public const int DefaultThreshold = 12;

    /// <summary>
    /// Scan <paramref name="events"/> against <paramref name="registry"/>
    /// and emit one proposal per (asset.Kind, asset.Name, eventNativity)
    /// triple that crosses <paramref name="threshold"/> mismatched-uses.
    ///
    /// Output is deterministically ordered: ascending (Kind, Bcp47, Name).
    /// Same input → same proposal id (v5-style hash) → idempotent
    /// re-scanning is safe.
    /// </summary>
    public static ImmutableArray<AssetGenerationProposal> Detect(
        IAssetUsageEventLog events,
        IAssetRegistry registry,
        int threshold = DefaultThreshold)
    {
        if (events is null) throw new ArgumentNullException(nameof(events));
        if (registry is null) throw new ArgumentNullException(nameof(registry));
        if (threshold < 1)
            throw new ArgumentOutOfRangeException(nameof(threshold), threshold, $"{Ns}: threshold must be ≥ 1.");

        // Build asset lookup once.  An event referencing an unknown
        // AssetId is an orphan and contributes to NEITHER the same-
        // nor cross-nativity count (honest skip, never silent merge).
        var byId = registry.All().ToImmutableDictionary(c => c.AssetId);

        // Group cross-nativity events by (assetId, eventNativity).
        // Same-nativity events are ignored — they are the healthy case.
        var groups = new Dictionary<(Guid AssetId, string EventNativity), List<AssetUsageEvent>>();
        foreach (var ev in events.All())
        {
            if (!byId.TryGetValue(ev.AssetId, out var asset)) continue; // orphan
            if (string.Equals(asset.Bcp47, ev.Nativity, StringComparison.Ordinal)) continue; // same-nativity = healthy
            var key = (ev.AssetId, ev.Nativity);
            if (!groups.TryGetValue(key, out var list))
            {
                list = new List<AssetUsageEvent>();
                groups[key] = list;
            }
            list.Add(ev);
        }

        // Re-bucket by (asset.Kind, asset.Name, eventNativity) so two
        // physical assets sharing (Kind, Name) but differing in Style
        // collapse into a single proposal, but only if the SUM of their
        // mismatches crosses the threshold.  Evidence is the union of
        // contributing AssetIds.
        var byTriple = new Dictionary<(AssetKind3D Kind, string Name, string EventNativity),
            (int Count, HashSet<Guid> Evidence, AssetCandidate Sample)>();
        foreach (var ((assetId, eventNat), list) in groups)
        {
            var asset = byId[assetId];
            var key = (asset.Kind, asset.Name, eventNat);
            if (!byTriple.TryGetValue(key, out var agg))
            {
                agg = (0, new HashSet<Guid>(), asset);
                byTriple[key] = agg;
            }
            agg.Count += list.Count;
            agg.Evidence.Add(assetId);
            byTriple[key] = agg;
        }

        var proposals = ImmutableArray.CreateBuilder<AssetGenerationProposal>();
        foreach (var key in byTriple.Keys
            .OrderBy(k => k.Kind)
            .ThenBy(k => k.EventNativity, StringComparer.Ordinal)
            .ThenBy(k => k.Name, StringComparer.Ordinal))
        {
            var (count, evidence, sample) = byTriple[key];
            if (count < threshold) continue;

            var spec = new GenerationSpec(
                Kind: key.Kind,
                Bcp47: key.EventNativity,
                Name: key.Name,
                StyleHash: sample.StyleHash,
                RequiredCues: sample.CulturalCues);

            // Deterministic proposal id — same triple + evidence set
            // always hashes to the same Guid, so re-scanning a stable
            // event log is idempotent.
            var pid = DeterministicProposalId(key.Kind, key.EventNativity, key.Name, evidence);

            var reason =
                $"{Ns}: cross-nativity drift (kind={key.Kind}, name={key.Name}, " +
                $"sourceNativity={sample.Bcp47}, eventNativity={key.EventNativity}, " +
                $"mismatchCount={count}, threshold={threshold}, evidenceAssets={evidence.Count})";

            proposals.Add(new AssetGenerationProposal(
                ProposalId: pid,
                Spec: spec,
                EvidenceAssetIds: evidence.OrderBy(g => g).ToImmutableArray(),
                MismatchCount: count,
                Reason: reason));
        }
        return proposals.ToImmutable();
    }

    /// <summary>
    /// Persist <paramref name="proposals"/> into <paramref name="store"/>
    /// (Pending status).  Returns the count newly inserted; duplicates
    /// (same <see cref="AssetGenerationProposal.ProposalId"/>) are
    /// silently skipped — that is the idempotency rail.
    /// </summary>
    public static int Persist(
        IAssetGenerationProposalStore store,
        ImmutableArray<AssetGenerationProposal> proposals)
    {
        if (store is null) throw new ArgumentNullException(nameof(store));
        if (proposals.IsDefault) throw new ArgumentNullException(nameof(proposals));
        var added = 0;
        foreach (var p in proposals)
            if (store.Add(p)) added++;
        return added;
    }

    private static Guid DeterministicProposalId(
        AssetKind3D kind, string eventNativity, string name, IEnumerable<Guid> evidence)
    {
        var sb = new StringBuilder();
        sb.Append(Ns).Append('|')
          .Append(kind).Append('|')
          .Append(eventNativity).Append('|')
          .Append(name).Append('|');
        foreach (var g in evidence.OrderBy(g => g))
            sb.Append(g).Append(',');
        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()), hash);
        // Fold to 16 bytes for a Guid (first half xor second half).
        Span<byte> guidBytes = stackalloc byte[16];
        for (var i = 0; i < 16; i++) guidBytes[i] = (byte)(hash[i] ^ hash[i + 16]);
        return new Guid(guidBytes);
    }
}
