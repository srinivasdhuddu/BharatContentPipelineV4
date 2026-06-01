// ALS2-2 — Asset Library v2 Stage-2 · EF V2 store gate.
//
// Pure deterministic — exercises the six EF-bound V2 stores via the
// EF InMemory provider.  Each store gets at least one round-trip
// fact; cross-store integration covered by the librarian fact at
// the bottom (a fresh GlobalLibrarian over the EF stores resolves a
// seeded spec to Resolved).
//
// SqlServer Testcontainer round-trip is explicitly out of scope for
// this phase (deferred to ALS2-6 whole-suite gate per Stage-2 plan);
// the raw-SQL DDL only ships in Program.cs and is exercised by the
// service's runtime bootstrap, not this fixture.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text;
using AssetIntelligenceService.Data;
using AssetIntelligenceService.Services.Stores;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SharedLibrary.Intelligence.Assets.V2;
using SharedLibrary.Intelligence.Assets.V2.Drift;
using SharedLibrary.Intelligence.Assets.V2.FindOrGenerate;
using SharedLibrary.Intelligence.Assets.V2.Fitness;
using SharedLibrary.Intelligence.Assets.V2.Librarian;
using SharedLibrary.Intelligence.Assets.V2.Predictive;
using SharedLibrary.Intelligence.Assets.V2.Provenance;
using SharedLibrary.Intelligence.Assets.V2.Search;
using Xunit;

namespace IntegrationTests.AssetLibrary.Stage2;

public sealed class EfV2StoresTests : IDisposable
{
    private readonly string _blobRoot = Path.Combine(Path.GetTempPath(),
        "als2-2-blob-" + Guid.NewGuid().ToString("N"));
    private readonly ServiceProvider _services;

    public EfV2StoresTests()
    {
        var dbName = "als2_2_" + Guid.NewGuid().ToString("N");
        var sc = new ServiceCollection();
        sc.AddDbContext<AiDbContext>(o => o.UseInMemoryDatabase(dbName));
        sc.AddSingleton<IConfiguration>(new ConfigurationBuilder()
            .AddInMemoryCollection(new[]
            {
                new KeyValuePair<string, string?>("AssetLibrary:BlobRoot", _blobRoot),
            })
            .Build());
        _services = sc.BuildServiceProvider();
    }

    public void Dispose()
    {
        _services.Dispose();
        if (Directory.Exists(_blobRoot)) try { Directory.Delete(_blobRoot, recursive: true); } catch { /* test cleanup */ }
    }

    // ─────────── Ns echo (charter rule #5) ───────────

    [Fact]
    public void All_Six_Stores_Echo_Reason_Trace_Ns()
    {
        EfV2AssetRegistry.Ns.Should().Be("asset.ef.registry");
        EfV2AssetBlobStore.Ns.Should().Be("asset.ef.blob");
        EfV2AssetUsageEventLog.Ns.Should().Be("asset.ef.usage");
        EfV2AssetPredictiveQueue.Ns.Should().Be("asset.ef.predictive");
        EfV2AssetGenerationProposalStore.Ns.Should().Be("asset.ef.proposal");
        EfV2AssetProvenanceStore.Ns.Should().Be("asset.ef.provenance");
    }

    // ─────────── 1. Registry round-trip ───────────

    [Fact]
    public void Registry_RoundTrips_Sha_To_AssetCandidate()
    {
        var store = new EfV2AssetRegistry(_services);
        store.TryGetBySha("absent").Should().BeNull();

        var c = NewCandidate("krishna");
        store.Add("sha-krishna", c);

        var got = store.TryGetBySha("sha-krishna");
        got.Should().NotBeNull();
        got!.AssetId.Should().Be(c.AssetId);
        got.Name.Should().Be("krishna");
        got.Bcp47.Should().Be("hi-IN");
        got.CulturalCues.Should().BeEquivalentTo(new[] { "warrior", "tender" });
        store.All().Should().ContainSingle();
    }

    [Fact]
    public void Registry_Add_Duplicate_Sha_Throws()
    {
        var store = new EfV2AssetRegistry(_services);
        store.Add("sha-x", NewCandidate("x"));
        var act = () => store.Add("sha-x", NewCandidate("y"));
        act.Should().Throw<InvalidOperationException>().WithMessage("*asset.ef.registry*already registered*");
    }

    // ─────────── 2. Blob store round-trip ───────────

    [Fact]
    public void BlobStore_Writes_Bytes_To_Disk_And_Index_Row()
    {
        var cfg = _services.GetRequiredService<IConfiguration>();
        var store = new EfV2AssetBlobStore(_services, cfg);
        store.Exists("sha-blob").Should().BeFalse();

        var bytes = Encoding.UTF8.GetBytes("als2-2-bytes");
        store.Write("sha-blob", "rig/test/krishna.blend", bytes);

        store.Exists("sha-blob").Should().BeTrue();
        var onDisk = Path.Combine(_blobRoot, "rig", "test", "krishna.blend");
        File.Exists(onDisk).Should().BeTrue();
        File.ReadAllBytes(onDisk).Should().Equal(bytes);

        // Idempotent: second write is a no-op.
        store.Write("sha-blob", "rig/test/krishna.blend", bytes);
        store.Exists("sha-blob").Should().BeTrue();
    }

    // ─────────── 3. Usage event log ───────────

    [Fact]
    public void UsageEventLog_Append_RoundTrip_Order_Preserved()
    {
        var log = new EfV2AssetUsageEventLog(_services);
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        log.Write(new AssetUsageEvent(a, "T07", "hi-IN", "warrior", 0.85, new DateTime(2026, 5, 7, 12, 0, 0, DateTimeKind.Utc)));
        log.Write(new AssetUsageEvent(b, "T07", "hi-IN", "tender",  0.42, new DateTime(2026, 5, 7, 12, 0, 1, DateTimeKind.Utc)));

        var all = log.All();
        all.Should().HaveCount(2);
        all[0].AssetId.Should().Be(a);
        all[0].ObservedQuality.Should().BeApproximately(0.85, 0.01);
        all[1].AssetId.Should().Be(b);
    }

    // ─────────── 4. Predictive queue ───────────

    [Fact]
    public void PredictiveQueue_Enqueue_Dedup_Dequeue()
    {
        var q = new EfV2AssetPredictiveQueue(_services);
        var s1 = new GenerationSpec(AssetKind3D.Rig, "hi-IN", "krishna", null, ImmutableArray<string>.Empty);
        var s2 = new GenerationSpec(AssetKind3D.Rig, "hi-IN", "arjuna",  null, ImmutableArray<string>.Empty);

        q.Enqueue(s1).Should().BeTrue();
        q.Enqueue(s1).Should().BeFalse();              // dedup
        q.Enqueue(s2).Should().BeTrue();
        q.Count.Should().Be(2);
        q.Pending().Should().HaveCount(2);

        var drained = q.Dequeue(10);
        drained.Should().HaveCount(2);
        drained.Select(s => s.Name).Should().BeEquivalentTo(new[] { "krishna", "arjuna" });
        q.Count.Should().Be(0);
    }

    // ─────────── 5. Generation proposal store ───────────

    [Fact]
    public void ProposalStore_Add_Approve_Reject_StatusOf()
    {
        var store = new EfV2AssetGenerationProposalStore(_services);
        var pid1 = Guid.NewGuid();
        var pid2 = Guid.NewGuid();
        var spec = new GenerationSpec(AssetKind3D.Rig, "hi-IN", "drift", null, ImmutableArray<string>.Empty);
        var p1 = new AssetGenerationProposal(pid1, spec, ImmutableArray<Guid>.Empty, 5, "asset.drift.detector: t1");
        var p2 = new AssetGenerationProposal(pid2, spec, ImmutableArray<Guid>.Empty, 6, "asset.drift.detector: t2");

        store.Add(p1).Should().BeTrue();
        store.Add(p1).Should().BeFalse();              // dedup
        store.Add(p2).Should().BeTrue();

        store.Pending().Should().HaveCount(2);
        store.Approve(pid1);
        store.Reject(pid2);

        store.StatusOf(pid1).Should().Be(ProposalStatus.Approved);
        store.StatusOf(pid2).Should().Be(ProposalStatus.Rejected);
        store.Pending().Should().BeEmpty();

        store.Approve(pid1);                           // idempotent same-target
        var act = () => store.Reject(pid1);             // re-route forbidden
        act.Should().Throw<InvalidOperationException>().WithMessage("*no silent transition*");
    }

    // ─────────── 6. Provenance store ───────────

    [Fact]
    public void ProvenanceStore_OneShot_Record_Then_TryGet_Then_Descendants()
    {
        var store = new EfV2AssetProvenanceStore(_services);
        var root = Guid.NewGuid();
        var child = Guid.NewGuid();
        var grand = Guid.NewGuid();

        store.Record(new ProvenanceRecord(root,
            new ProvenanceClaim(ImmutableArray<Guid>.Empty, "root prompt", "model.v1", "weights-sha", 42L,
                ImmutableArray<Guid>.Empty),
            new DateTime(2026, 5, 7, 12, 0, 0, DateTimeKind.Utc),
            "asset.provenance: root"));
        store.Record(new ProvenanceRecord(child,
            new ProvenanceClaim(ImmutableArray.Create(root), "child", "model.v1", "weights-sha", 43L,
                ImmutableArray<Guid>.Empty),
            new DateTime(2026, 5, 7, 12, 0, 1, DateTimeKind.Utc), "asset.provenance: child"));
        store.Record(new ProvenanceRecord(grand,
            new ProvenanceClaim(ImmutableArray.Create(child), "grand", "model.v1", "weights-sha", 44L,
                ImmutableArray<Guid>.Empty),
            new DateTime(2026, 5, 7, 12, 0, 2, DateTimeKind.Utc), "asset.provenance: grand"));

        store.TryGet(root)!.Claim.Prompt.Should().Be("root prompt");
        store.TryGet(Guid.NewGuid()).Should().BeNull();

        var descendants = store.GetDescendants(root);
        descendants.Should().Contain(new[] { child, grand });
        descendants.Should().NotContain(root);

        var act = () => store.Record(new ProvenanceRecord(root,
            new ProvenanceClaim(ImmutableArray<Guid>.Empty, "x", "x", "x", 0L, ImmutableArray<Guid>.Empty),
            DateTime.UtcNow, "x"));
        act.Should().Throw<InvalidOperationException>().WithMessage("*one-shot*");
    }

    // ─────────── cross-store: GlobalLibrarian over EF stores ───────────

    [Fact]
    public void GlobalLibrarian_Resolves_Seeded_Asset_Through_EF_Stores()
    {
        var registry = new EfV2AssetRegistry(_services);
        var blobs    = new EfV2AssetBlobStore(_services, _services.GetRequiredService<IConfiguration>());
        var seeded   = NewCandidate("krishna");
        registry.Add("sha-seeded", seeded);

        IAssetCandidateSource src(IAssetRegistry r)
            => new AssetSearcher.InMemoryCandidateSource(r.All().ToImmutableArray());

        var librarian = new GlobalLibrarian(
            source:        src(registry),
            factory:       new RefuseFactory(),       // any miss → refuse (we expect a Hit)
            registry:      registry,
            blobs:         blobs,
            rebuildSource: src);

        var spec = new AssetSearchSpec(
            Kind:            AssetKind3D.Rig,
            Bcp47:           "hi-IN",
            Name:            "krishna",
            StyleHash:       null,
            RequiredCues:    ImmutableArray<string>.Empty,
            HardBlockedCues: ImmutableArray<string>.Empty);

        var trace = librarian.ResolveBatch(ImmutableArray.Create(spec));
        trace.AllOk.Should().BeTrue();
        trace.ResolvedCount.Should().Be(1);
        trace.Entries[0].Reason.Should().Contain("asset.librarian");
    }

    // ─────────── helpers ───────────

    private static AssetCandidate NewCandidate(string name) => new(
        AssetId:            Guid.NewGuid(),
        Kind:               AssetKind3D.Rig,
        Name:               name,
        Bcp47:              "hi-IN",
        NativityFamilyPath: "indic/indo-aryan/hi-IN",
        CulturalCues:       ImmutableArray.Create("warrior", "tender"),
        Revision:           1,
        StyleHash:          "default",
        RelativePath:       $"rig/indic/indo-aryan/hi-IN/{name}/v1/{name}.blend");

    private sealed class RefuseFactory : IAssetFactory
    {
        public AssetFactoryResult Submit(GenerationSpec spec)
            => new AssetFactoryResult.Refused("test: factory should not be called for seeded asset");
    }
}
