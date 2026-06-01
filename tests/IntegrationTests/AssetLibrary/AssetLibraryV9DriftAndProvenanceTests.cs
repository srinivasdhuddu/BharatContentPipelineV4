// AL9 — Asset Library v2 · Cultural Drift Detector + Provenance Chain
// gate suite.
//
// Pure deterministic — fixed UTC fixture (2026-05-04T12:00:00Z),
// no PRNG.  Drift: 30-event synthetic stream against a 1-asset
// registry asserts exactly one ta-IN Krishna proposal fires; below-
// threshold variants stay silent; same-nativity events ignored;
// orphan AssetIds skipped (honest, not silent).  Provenance:
// validated round-trip, immutable on duplicate, descendant chain
// + diamond integrity asserted.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Intelligence.Assets.V2;
using SharedLibrary.Intelligence.Assets.V2.Drift;
using SharedLibrary.Intelligence.Assets.V2.FindOrGenerate;
using SharedLibrary.Intelligence.Assets.V2.Fitness;
using SharedLibrary.Intelligence.Assets.V2.Provenance;
using SharedLibrary.Intelligence.Assets.V2.Search;
using Xunit;

namespace IntegrationTests.AssetLibrary;

public sealed class AssetLibraryV9DriftAndProvenanceTests
{
    private static readonly DateTime FixedUtc =
        new(2026, 5, 4, 12, 0, 0, DateTimeKind.Utc);

    // ─────────── helpers ───────────

    private sealed class InMemEventLog : IAssetUsageEventLog
    {
        private readonly List<AssetUsageEvent> _xs = new();
        private readonly object _lock = new();
        public void Write(AssetUsageEvent ev) { lock (_lock) _xs.Add(ev); }
        public IReadOnlyList<AssetUsageEvent> All() { lock (_lock) return _xs.ToList(); }
    }

    private sealed class InMemRegistry : IAssetRegistry
    {
        private readonly ConcurrentDictionary<string, AssetCandidate> _bySha = new();
        private readonly List<AssetCandidate> _ordered = new();
        public AssetCandidate? TryGetBySha(string sha) => _bySha.TryGetValue(sha, out var v) ? v : null;
        public void Add(string sha, AssetCandidate c) { if (_bySha.TryAdd(sha, c)) _ordered.Add(c); }
        public IReadOnlyList<AssetCandidate> All() => _ordered.ToList();
    }

    private sealed class InMemProposalStore : IAssetGenerationProposalStore
    {
        private readonly Dictionary<Guid, (AssetGenerationProposal Proposal, ProposalStatus Status)> _byId = new();
        private readonly List<AssetGenerationProposal> _ordered = new();
        private readonly object _lock = new();
        public bool Add(AssetGenerationProposal p)
        {
            lock (_lock)
            {
                if (_byId.ContainsKey(p.ProposalId)) return false;
                _byId[p.ProposalId] = (p, ProposalStatus.Pending);
                _ordered.Add(p); return true;
            }
        }
        public IReadOnlyList<AssetGenerationProposal> All() { lock (_lock) return _ordered.ToList(); }
        public IReadOnlyList<AssetGenerationProposal> Pending()
        {
            lock (_lock) return _ordered.Where(p => _byId[p.ProposalId].Status == ProposalStatus.Pending).ToList();
        }
        public ProposalStatus StatusOf(Guid id)
        {
            lock (_lock) return _byId.TryGetValue(id, out var v)
                ? v.Status
                : throw new KeyNotFoundException($"unknown proposal {id}");
        }
        public void Approve(Guid id) => Transition(id, ProposalStatus.Approved);
        public void Reject(Guid id) => Transition(id, ProposalStatus.Rejected);
        private void Transition(Guid id, ProposalStatus target)
        {
            lock (_lock)
            {
                if (!_byId.TryGetValue(id, out var v))
                    throw new KeyNotFoundException($"unknown proposal {id}");
                if (v.Status == target) return; // idempotent
                if (v.Status != ProposalStatus.Pending)
                    throw new InvalidOperationException(
                        $"asset.drift.store: cannot transition {v.Status} → {target} for {id}");
                _byId[id] = (v.Proposal, target);
            }
        }
    }

    private sealed class InMemProvenanceStore : IAssetProvenanceStore
    {
        private readonly Dictionary<Guid, ProvenanceRecord> _byId = new();
        private readonly List<ProvenanceRecord> _ordered = new();
        private readonly object _lock = new();
        public void Record(ProvenanceRecord r)
        {
            lock (_lock)
            {
                if (_byId.ContainsKey(r.AssetId))
                    throw new InvalidOperationException(
                        $"asset.provenance: AssetId {r.AssetId} already recorded — provenance is immutable.");
                _byId[r.AssetId] = r; _ordered.Add(r);
            }
        }
        public ProvenanceRecord? TryGet(Guid id) { lock (_lock) return _byId.GetValueOrDefault(id); }
        public IReadOnlyList<ProvenanceRecord> All() { lock (_lock) return _ordered.ToList(); }
        public ImmutableArray<Guid> GetDescendants(Guid root)
        {
            lock (_lock)
            {
                // child-of-parent reverse index
                var childrenOf = new Dictionary<Guid, List<Guid>>();
                foreach (var r in _ordered)
                    foreach (var p in r.Claim.ParentAssetIds)
                    {
                        if (!childrenOf.TryGetValue(p, out var list))
                        { list = new List<Guid>(); childrenOf[p] = list; }
                        list.Add(r.AssetId);
                    }
                var seen = new HashSet<Guid>();
                var stack = new Stack<Guid>();
                stack.Push(root);
                while (stack.Count > 0)
                {
                    var cur = stack.Pop();
                    if (!childrenOf.TryGetValue(cur, out var kids)) continue;
                    foreach (var k in kids)
                        if (seen.Add(k)) stack.Push(k); // cycle-safe via seen-set
                }
                return seen.OrderBy(g => g).ToImmutableArray();
            }
        }
    }

    private static AssetCandidate Asset(Guid id, AssetKind3D kind, string name, string bcp47,
        params string[] cues)
        => new(id, kind, name, bcp47, $"path/{bcp47}", cues.ToImmutableArray(), 1, "default", $"{kind}/{bcp47}/{name}/v1/{name}.bin");

    private static AssetUsageEvent Event(Guid assetId, string nat) =>
        new(assetId, "story_a", nat, "warrior", ObservedQuality: 0.7, OccurredAtUtc: FixedUtc);

    // ─────────── Drift: contracts / Ns ───────────

    [Fact] public void Drift_Ns_Is_Reason_Traced() =>
        CulturalDriftDetector.Ns.Should().Be("asset.drift.detector");

    // ─────────── Drift: detector unit ───────────

    [Fact]
    public void Detect_Empty_Inputs_Return_Empty()
    {
        CulturalDriftDetector.Detect(new InMemEventLog(), new InMemRegistry()).Should().BeEmpty();
    }

    [Fact]
    public void Detect_Below_Threshold_Emits_Nothing()
    {
        var registry = new InMemRegistry();
        var krishna = Asset(Guid.NewGuid(), AssetKind3D.Rig, "krishna", "hi-IN");
        registry.Add("sha-h", krishna);
        var log = new InMemEventLog();
        for (var i = 0; i < 11; i++) log.Write(Event(krishna.AssetId, "ta-IN"));
        CulturalDriftDetector.Detect(log, registry, threshold: 12).Should().BeEmpty();
    }

    [Fact]
    public void Detect_Same_Nativity_Events_Are_Ignored()
    {
        var registry = new InMemRegistry();
        var krishna = Asset(Guid.NewGuid(), AssetKind3D.Rig, "krishna", "hi-IN");
        registry.Add("sha-h", krishna);
        var log = new InMemEventLog();
        for (var i = 0; i < 50; i++) log.Write(Event(krishna.AssetId, "hi-IN"));
        CulturalDriftDetector.Detect(log, registry).Should().BeEmpty();
    }

    [Fact]
    public void Detect_Orphan_Events_Are_Skipped_Not_Silently_Merged()
    {
        var registry = new InMemRegistry();
        var krishna = Asset(Guid.NewGuid(), AssetKind3D.Rig, "krishna", "hi-IN");
        registry.Add("sha-h", krishna);
        var log = new InMemEventLog();
        // 12 ta-IN uses of krishna → would propose
        for (var i = 0; i < 12; i++) log.Write(Event(krishna.AssetId, "ta-IN"));
        // 50 orphan events with random AssetId → must not contribute
        for (var i = 0; i < 50; i++) log.Write(Event(Guid.NewGuid(), "ta-IN"));
        var proposals = CulturalDriftDetector.Detect(log, registry, threshold: 12);
        proposals.Should().HaveCount(1);
        proposals[0].MismatchCount.Should().Be(12);
    }

    [Fact]
    public void Detect_Threshold_Crossed_Emits_Single_Proposal_With_Correct_Spec()
    {
        var registry = new InMemRegistry();
        var krishna = Asset(Guid.NewGuid(), AssetKind3D.Rig, "krishna", "hi-IN", "warrior", "blue-skin");
        registry.Add("sha-h", krishna);
        var log = new InMemEventLog();
        for (var i = 0; i < 12; i++) log.Write(Event(krishna.AssetId, "ta-IN"));
        var proposals = CulturalDriftDetector.Detect(log, registry, threshold: 12);

        proposals.Should().HaveCount(1);
        var p = proposals[0];
        p.Spec.Kind.Should().Be(AssetKind3D.Rig);
        p.Spec.Bcp47.Should().Be("ta-IN");
        p.Spec.Name.Should().Be("krishna");
        p.Spec.RequiredCues.Should().BeEquivalentTo(new[] { "warrior", "blue-skin" });
        p.MismatchCount.Should().Be(12);
        p.EvidenceAssetIds.Should().ContainSingle().Which.Should().Be(krishna.AssetId);
        p.Reason.Should().StartWith("asset.drift.detector").And.Contain("eventNativity=ta-IN");
    }

    [Fact]
    public void Detect_Is_Idempotent_Same_ProposalId_On_ReRun()
    {
        var registry = new InMemRegistry();
        var krishna = Asset(Guid.NewGuid(), AssetKind3D.Rig, "krishna", "hi-IN");
        registry.Add("sha-h", krishna);
        var log = new InMemEventLog();
        for (var i = 0; i < 15; i++) log.Write(Event(krishna.AssetId, "ta-IN"));

        var first = CulturalDriftDetector.Detect(log, registry);
        var second = CulturalDriftDetector.Detect(log, registry);
        first.Length.Should().Be(1);
        second.Length.Should().Be(1);
        second[0].ProposalId.Should().Be(first[0].ProposalId);
    }

    [Fact]
    public void Detect_Multiple_Proposals_Are_Deterministically_Ordered()
    {
        var registry = new InMemRegistry();
        var k1 = Asset(Guid.NewGuid(), AssetKind3D.Rig, "krishna", "hi-IN");
        var k2 = Asset(Guid.NewGuid(), AssetKind3D.Prop, "sword", "hi-IN");
        registry.Add("sha-1", k1);
        registry.Add("sha-2", k2);
        var log = new InMemEventLog();
        for (var i = 0; i < 12; i++) log.Write(Event(k1.AssetId, "te-IN"));
        for (var i = 0; i < 12; i++) log.Write(Event(k1.AssetId, "ta-IN"));
        for (var i = 0; i < 12; i++) log.Write(Event(k2.AssetId, "ta-IN"));

        var proposals = CulturalDriftDetector.Detect(log, registry);
        proposals.Should().HaveCount(3);
        // ordered by (Kind ascending, then Bcp47 ordinal, then Name ordinal)
        proposals[0].Spec.Kind.Should().Be(AssetKind3D.Rig);   // Rig < Prop ordinal in enum order — verify by chain
        // Strict: assert sequence matches sort key on each pair
        for (var i = 1; i < proposals.Length; i++)
        {
            var a = proposals[i - 1].Spec;
            var b = proposals[i].Spec;
            var cmp = ((int)a.Kind).CompareTo((int)b.Kind);
            if (cmp == 0) cmp = string.CompareOrdinal(a.Bcp47, b.Bcp47);
            if (cmp == 0) cmp = string.CompareOrdinal(a.Name, b.Name);
            cmp.Should().BeLessThanOrEqualTo(0, $"proposal {i - 1} must sort ≤ proposal {i}");
        }
    }

    [Fact]
    public void Detect_Threshold_Below_One_Throws()
    {
        ((Action)(() => CulturalDriftDetector.Detect(new InMemEventLog(), new InMemRegistry(), 0)))
            .Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Detect_Null_Args_Throw()
    {
        ((Action)(() => CulturalDriftDetector.Detect(null!, new InMemRegistry()))).Should().Throw<ArgumentNullException>();
        ((Action)(() => CulturalDriftDetector.Detect(new InMemEventLog(), null!))).Should().Throw<ArgumentNullException>();
    }

    // ─────────── Drift: persist + store transitions ───────────

    [Fact]
    public void Persist_Dedupes_Duplicate_ProposalIds()
    {
        var registry = new InMemRegistry();
        var krishna = Asset(Guid.NewGuid(), AssetKind3D.Rig, "krishna", "hi-IN");
        registry.Add("sha-h", krishna);
        var log = new InMemEventLog();
        for (var i = 0; i < 12; i++) log.Write(Event(krishna.AssetId, "ta-IN"));
        var proposals = CulturalDriftDetector.Detect(log, registry);
        var store = new InMemProposalStore();

        CulturalDriftDetector.Persist(store, proposals).Should().Be(1);
        CulturalDriftDetector.Persist(store, proposals).Should().Be(0); // idempotent
        store.All().Should().HaveCount(1);
        store.Pending().Should().HaveCount(1);
    }

    [Fact]
    public void Approve_Transitions_Pending_To_Approved_Idempotently()
    {
        var registry = new InMemRegistry();
        var krishna = Asset(Guid.NewGuid(), AssetKind3D.Rig, "krishna", "hi-IN");
        registry.Add("sha-h", krishna);
        var log = new InMemEventLog();
        for (var i = 0; i < 12; i++) log.Write(Event(krishna.AssetId, "ta-IN"));
        var store = new InMemProposalStore();
        var proposals = CulturalDriftDetector.Detect(log, registry);
        CulturalDriftDetector.Persist(store, proposals);
        var pid = proposals[0].ProposalId;

        store.StatusOf(pid).Should().Be(ProposalStatus.Pending);
        store.Approve(pid);
        store.StatusOf(pid).Should().Be(ProposalStatus.Approved);
        store.Approve(pid); // idempotent
        store.StatusOf(pid).Should().Be(ProposalStatus.Approved);
        store.Pending().Should().BeEmpty();
    }

    [Fact]
    public void Reject_After_Approve_Throws()
    {
        var registry = new InMemRegistry();
        var krishna = Asset(Guid.NewGuid(), AssetKind3D.Rig, "krishna", "hi-IN");
        registry.Add("sha-h", krishna);
        var log = new InMemEventLog();
        for (var i = 0; i < 12; i++) log.Write(Event(krishna.AssetId, "ta-IN"));
        var store = new InMemProposalStore();
        var proposals = CulturalDriftDetector.Detect(log, registry);
        CulturalDriftDetector.Persist(store, proposals);
        var pid = proposals[0].ProposalId;
        store.Approve(pid);
        ((Action)(() => store.Reject(pid))).Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Persist_Null_Args_Throw()
    {
        ((Action)(() => CulturalDriftDetector.Persist(null!, ImmutableArray<AssetGenerationProposal>.Empty)))
            .Should().Throw<ArgumentNullException>();
        ((Action)(() => CulturalDriftDetector.Persist(new InMemProposalStore(), default)))
            .Should().Throw<ArgumentNullException>();
    }

    // ─────────── Drift: 30-event end-to-end ───────────

    [Fact]
    public void EndToEnd_30_Event_Stream_Proposes_Exactly_The_Expected_Variant()
    {
        // Registry: a single hi-IN Krishna rig.
        var registry = new InMemRegistry();
        var krishna = Asset(Guid.NewGuid(), AssetKind3D.Rig, "krishna", "hi-IN", "warrior");
        registry.Add("sha-krishna", krishna);

        // 30 synthetic events:
        //   • 12 ta-IN uses of Krishna   → drift fires (ta-IN proposal)
        //   • 11 te-IN uses of Krishna   → below threshold (silent)
        //   •  5 hi-IN uses of Krishna   → same-nativity (healthy)
        //   •  2 orphan-id ta-IN events  → skipped (no silent merge)
        var log = new InMemEventLog();
        for (var i = 0; i < 12; i++) log.Write(Event(krishna.AssetId, "ta-IN"));
        for (var i = 0; i < 11; i++) log.Write(Event(krishna.AssetId, "te-IN"));
        for (var i = 0; i < 5;  i++) log.Write(Event(krishna.AssetId, "hi-IN"));
        for (var i = 0; i < 2;  i++) log.Write(Event(Guid.NewGuid(),   "ta-IN"));
        log.All().Should().HaveCount(30);

        var proposals = CulturalDriftDetector.Detect(log, registry, threshold: 12);

        // Exactly one proposal: ta-IN Krishna Rig.
        proposals.Should().HaveCount(1);
        proposals[0].Spec.Kind.Should().Be(AssetKind3D.Rig);
        proposals[0].Spec.Bcp47.Should().Be("ta-IN");
        proposals[0].Spec.Name.Should().Be("krishna");
        proposals[0].MismatchCount.Should().Be(12);

        // Lower threshold → te-IN proposal joins, ta-IN still there → 2 total.
        var lowered = CulturalDriftDetector.Detect(log, registry, threshold: 11);
        lowered.Length.Should().Be(2);
        lowered.Select(p => p.Spec.Bcp47).Should().BeEquivalentTo(new[] { "ta-IN", "te-IN" });

        // Persist + approve flow.
        var store = new InMemProposalStore();
        CulturalDriftDetector.Persist(store, proposals).Should().Be(1);
        store.Approve(proposals[0].ProposalId);
        store.StatusOf(proposals[0].ProposalId).Should().Be(ProposalStatus.Approved);
    }

    // ─────────── Provenance: contracts / Ns ───────────

    [Fact] public void Provenance_Ns_Is_Reason_Traced() =>
        ProvenanceRecorder.Ns.Should().Be("asset.provenance");

    // ─────────── Provenance: recorder ───────────

    [Fact]
    public void Record_RoundTrip_Preserves_Claim_And_Stamps_Reason()
    {
        var store = new InMemProvenanceStore();
        var assetId = Guid.NewGuid();
        var parent = Guid.NewGuid();
        var claim = new ProvenanceClaim(
            ParentAssetIds: ImmutableArray.Create(parent),
            Prompt: "Krishna in Kurukshetra dawn",
            ModelId: "tripo-3d-1.0",
            WeightsHash: "abc123",
            Seed: 42L,
            ClipNeighbourIds: ImmutableArray<Guid>.Empty);

        var record = ProvenanceRecorder.Record(assetId, claim, store, FixedUtc);

        record.AssetId.Should().Be(assetId);
        record.RecordedAtUtc.Should().Be(FixedUtc);
        record.Reason.Should().StartWith("asset.provenance").And.Contain("seed=42");

        var fetched = store.TryGet(assetId);
        fetched.Should().NotBeNull();
        fetched!.Claim.ParentAssetIds.Should().ContainSingle().Which.Should().Be(parent);
        fetched.Claim.Prompt.Should().Be("Krishna in Kurukshetra dawn");
    }

    [Fact]
    public void Record_Normalises_Null_Strings_To_Empty()
    {
        var store = new InMemProvenanceStore();
        var assetId = Guid.NewGuid();
        var claim = new ProvenanceClaim(
            ParentAssetIds: ImmutableArray<Guid>.Empty,
            Prompt: null!, ModelId: null!, WeightsHash: null!,
            Seed: 0L,
            ClipNeighbourIds: ImmutableArray<Guid>.Empty);

        var record = ProvenanceRecorder.Record(assetId, claim, store, FixedUtc);
        record.Claim.Prompt.Should().Be(string.Empty);
        record.Claim.ModelId.Should().Be(string.Empty);
        record.Claim.WeightsHash.Should().Be(string.Empty);
    }

    [Fact]
    public void Record_Duplicate_AssetId_Throws()
    {
        var store = new InMemProvenanceStore();
        var assetId = Guid.NewGuid();
        var claim = new ProvenanceClaim(
            ImmutableArray<Guid>.Empty, "", "", "", 0L, ImmutableArray<Guid>.Empty);
        ProvenanceRecorder.Record(assetId, claim, store, FixedUtc);
        ((Action)(() => ProvenanceRecorder.Record(assetId, claim, store, FixedUtc)))
            .Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Record_Default_Arrays_Throw()
    {
        var store = new InMemProvenanceStore();
        var assetId = Guid.NewGuid();
        var bad = new ProvenanceClaim(default, "", "", "", 0L, ImmutableArray<Guid>.Empty);
        ((Action)(() => ProvenanceRecorder.Record(assetId, bad, store, FixedUtc)))
            .Should().Throw<ArgumentException>();

        var bad2 = new ProvenanceClaim(ImmutableArray<Guid>.Empty, "", "", "", 0L, default);
        ((Action)(() => ProvenanceRecorder.Record(assetId, bad2, store, FixedUtc)))
            .Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Record_NonUtc_Throws()
    {
        var store = new InMemProvenanceStore();
        var local = new DateTime(2026, 5, 4, 12, 0, 0, DateTimeKind.Local);
        var claim = new ProvenanceClaim(
            ImmutableArray<Guid>.Empty, "", "", "", 0L, ImmutableArray<Guid>.Empty);
        ((Action)(() => ProvenanceRecorder.Record(Guid.NewGuid(), claim, store, local)))
            .Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Record_Null_Args_Throw()
    {
        var store = new InMemProvenanceStore();
        var claim = new ProvenanceClaim(
            ImmutableArray<Guid>.Empty, "", "", "", 0L, ImmutableArray<Guid>.Empty);
        ((Action)(() => ProvenanceRecorder.Record(Guid.Empty, claim, store, FixedUtc)))
            .Should().Throw<ArgumentException>();
        ((Action)(() => ProvenanceRecorder.Record(Guid.NewGuid(), null!, store, FixedUtc)))
            .Should().Throw<ArgumentNullException>();
        ((Action)(() => ProvenanceRecorder.Record(Guid.NewGuid(), claim, null!, FixedUtc)))
            .Should().Throw<ArgumentNullException>();
    }

    // ─────────── Provenance: descendants ───────────

    [Fact]
    public void GetDescendants_Unknown_Root_Returns_Empty()
    {
        var store = new InMemProvenanceStore();
        store.GetDescendants(Guid.NewGuid()).Should().BeEmpty();
    }

    [Fact]
    public void GetDescendants_Linear_Chain_Walks_All()
    {
        // A → B → C → D.  GetDescendants(A) must yield {B, C, D}.
        var store = new InMemProvenanceStore();
        var a = Guid.NewGuid(); var b = Guid.NewGuid();
        var c = Guid.NewGuid(); var d = Guid.NewGuid();
        ProvenanceRecorder.Record(a, Claim(), store, FixedUtc);
        ProvenanceRecorder.Record(b, Claim(a), store, FixedUtc);
        ProvenanceRecorder.Record(c, Claim(b), store, FixedUtc);
        ProvenanceRecorder.Record(d, Claim(c), store, FixedUtc);
        var descendants = store.GetDescendants(a);
        descendants.Should().BeEquivalentTo(new[] { b, c, d });
    }

    [Fact]
    public void GetDescendants_Diamond_Yields_Each_Node_Once()
    {
        // A → B, A → C, B → D, C → D.  GetDescendants(A) = {B, C, D}.
        var store = new InMemProvenanceStore();
        var a = Guid.NewGuid(); var b = Guid.NewGuid();
        var c = Guid.NewGuid(); var d = Guid.NewGuid();
        ProvenanceRecorder.Record(a, Claim(), store, FixedUtc);
        ProvenanceRecorder.Record(b, Claim(a), store, FixedUtc);
        ProvenanceRecorder.Record(c, Claim(a), store, FixedUtc);
        ProvenanceRecorder.Record(d, Claim(b, c), store, FixedUtc);
        var descendants = store.GetDescendants(a);
        descendants.Should().BeEquivalentTo(new[] { b, c, d });
        descendants.Length.Should().Be(3, "diamond merge yields each node exactly once");
    }

    private static ProvenanceClaim Claim(params Guid[] parents) =>
        new(parents.ToImmutableArray(), "p", "m", "w", 1L, ImmutableArray<Guid>.Empty);
}
