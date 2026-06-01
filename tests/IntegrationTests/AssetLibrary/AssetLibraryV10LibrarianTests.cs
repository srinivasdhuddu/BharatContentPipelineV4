// AL10 — Asset Library v2 · GlobalLibrarian + Stage-1 readiness gate.
//
// Pure deterministic — no clock, no PRNG.  Exercises:
//   • Librarian Ns echo + null-arg guards.
//   • Single-spec Resolved (Hit) path.
//   • Single-spec Generated path (factory called, candidate appears).
//   • Single-spec Blocked path (HardBlocked surfaces unchanged).
//   • Single-spec FactoryRefused path.
//   • Multi-spec batch with mixed outcomes — resolution-trace ordering
//     and per-batch counters honest.
//   • Stage-1 readiness smoke: a 6-spec batch that touches AL1
//     (canonical paths via AssetRegistrar), AL2 (search + cue gating),
//     AL6 (FindOrGenerate), AL10 (librarian batch + AllOk).

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.Assets.V2;
using SharedLibrary.Intelligence.Assets.V2.FindOrGenerate;
using SharedLibrary.Intelligence.Assets.V2.Librarian;
using SharedLibrary.Intelligence.Assets.V2.Search;
using Xunit;

namespace IntegrationTests.AssetLibrary;

public sealed class AssetLibraryV10LibrarianTests
{
    // ─────────── helpers ───────────

    private sealed class InMemRegistry : IAssetRegistry
    {
        private readonly ConcurrentDictionary<string, AssetCandidate> _bySha = new();
        private readonly List<AssetCandidate> _ordered = new();
        public AssetCandidate? TryGetBySha(string sha) => _bySha.TryGetValue(sha, out var v) ? v : null;
        public void Add(string sha, AssetCandidate c) { if (_bySha.TryAdd(sha, c)) _ordered.Add(c); }
        public IReadOnlyList<AssetCandidate> All() => _ordered.ToList();
    }

    private sealed class NoopBlobs : IAssetBlobStore
    {
        public bool Exists(string sha) => false;
        public void Write(string sha, string rel, ReadOnlyMemory<byte> bytes) { /* in-mem */ }
    }

    private sealed class FakeProducer : IAssetFactory
    {
        public int SubmitCount { get; private set; }
        public AssetFactoryResult Submit(GenerationSpec spec)
        {
            SubmitCount++;
            var name = string.IsNullOrWhiteSpace(spec.Name) ? $"asset_{spec.Kind}_{spec.Bcp47}" : spec.Name;
            var bytes = Encoding.UTF8.GetBytes($"al10-{spec.Kind}-{spec.Bcp47}-{name}");
            return new AssetFactoryResult.Produced(
                Asset: new AssetFactoryProduce(bytes, name, spec.RequiredCues.IsDefault ? ImmutableArray<string>.Empty : spec.RequiredCues),
                Reason: $"fake: {bytes.Length} bytes");
        }
    }

    private sealed class RefusingFactory : IAssetFactory
    {
        public AssetFactoryResult Submit(GenerationSpec spec)
            => new AssetFactoryResult.Refused("GPU offline");
    }

    private static IAssetCandidateSource Source(IAssetRegistry r)
        => new AssetSearcher.InMemoryCandidateSource(r.All().ToImmutableArray());

    private static AssetSearchSpec Spec(AssetKind3D kind, string bcp47, string? name = null,
        ImmutableArray<string> hardBlocked = default)
        => new(kind, bcp47, name, null, ImmutableArray<string>.Empty,
            hardBlocked.IsDefault ? ImmutableArray<string>.Empty : hardBlocked);

    private static GlobalLibrarian Librarian(IAssetRegistry r, IAssetFactory f)
        => new(Source(r), f, r, new NoopBlobs(), reg => Source(reg));

    private static void Seed(IAssetRegistry registry, AssetKind3D kind, string bcp47, string name,
        params string[] cues)
    {
        var produce = new AssetFactoryProduce(
            Encoding.UTF8.GetBytes($"seed-{kind}-{bcp47}-{name}"),
            name, cues.ToImmutableArray());
        AssetRegistrar.Register(produce, new GenerationSpec(kind, bcp47, name, null, ImmutableArray<string>.Empty),
            registry, new NoopBlobs());
    }

    // ─────────── Ns / contract ───────────

    [Fact] public void Librarian_Ns_Is_Reason_Traced()
        => GlobalLibrarian.Ns.Should().Be("asset.librarian");

    [Fact]
    public void Librarian_Null_Args_Throw_At_Construction()
    {
        var r = new InMemRegistry(); var f = new FakeProducer(); var b = new NoopBlobs();
        IAssetCandidateSource src = Source(r);
        Func<IAssetRegistry, IAssetCandidateSource> rb = reg => Source(reg);

        ((Action)(() => new GlobalLibrarian(null!, f, r, b, rb))).Should().Throw<ArgumentNullException>();
        ((Action)(() => new GlobalLibrarian(src,  null!, r, b, rb))).Should().Throw<ArgumentNullException>();
        ((Action)(() => new GlobalLibrarian(src,  f, null!, b, rb))).Should().Throw<ArgumentNullException>();
        ((Action)(() => new GlobalLibrarian(src,  f, r, null!, rb))).Should().Throw<ArgumentNullException>();
        ((Action)(() => new GlobalLibrarian(src,  f, r, b, null!))).Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void ResolveBatch_Default_Specs_Throws()
    {
        var lib = Librarian(new InMemRegistry(), new FakeProducer());
        ((Action)(() => lib.ResolveBatch(default))).Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void ResolveBatch_Empty_Specs_Returns_Empty_Trace()
    {
        var lib = Librarian(new InMemRegistry(), new FakeProducer());
        var trace = lib.ResolveBatch(ImmutableArray<AssetSearchSpec>.Empty);
        trace.Entries.Should().BeEmpty();
        trace.ResolvedCount.Should().Be(0);
        trace.GeneratedCount.Should().Be(0);
        trace.BlockedCount.Should().Be(0);
        trace.FactoryRefusedCount.Should().Be(0);
        trace.AllOk.Should().BeTrue();
        trace.Reason.Should().StartWith("asset.librarian").And.Contain("n=0");
    }

    // ─────────── Resolved / Generated / Blocked / FactoryRefused ───────────

    [Fact]
    public void Resolved_Single_Hit_When_Asset_Already_Registered()
    {
        var registry = new InMemRegistry();
        Seed(registry, AssetKind3D.Rig, "hi-IN", "krishna", "warrior");
        var lib = Librarian(registry, new FakeProducer());

        var trace = lib.ResolveBatch(ImmutableArray.Create(Spec(AssetKind3D.Rig, "hi-IN", "krishna")));

        trace.Entries.Should().ContainSingle().Which.Should().BeOfType<ResolutionTraceEntry.Resolved>();
        var resolved = (ResolutionTraceEntry.Resolved)trace.Entries[0];
        resolved.Candidate.Name.Should().Be("krishna");
        resolved.Candidate.Bcp47.Should().Be("hi-IN");
        resolved.Reason.Should().Contain("asset.librarian").And.Contain("Hit");
        trace.ResolvedCount.Should().Be(1);
        trace.AllOk.Should().BeTrue();
    }

    [Fact]
    public void Generated_When_Missing_And_Factory_Produces()
    {
        var registry = new InMemRegistry();
        var factory = new FakeProducer();
        var lib = Librarian(registry, factory);

        var trace = lib.ResolveBatch(ImmutableArray.Create(Spec(AssetKind3D.Rig, "hi-IN", "krishna")));

        trace.Entries.Should().ContainSingle().Which.Should().BeOfType<ResolutionTraceEntry.Generated>();
        var gen = (ResolutionTraceEntry.Generated)trace.Entries[0];
        gen.Candidate.Name.Should().Be("krishna");
        gen.CreatedNewRow.Should().BeTrue();
        factory.SubmitCount.Should().Be(1);
        registry.All().Should().HaveCount(1);
        trace.GeneratedCount.Should().Be(1);
        trace.AllOk.Should().BeTrue();
    }

    [Fact]
    public void Blocked_When_HardBlocked_Cue_Hits_Every_Candidate()
    {
        var registry = new InMemRegistry();
        Seed(registry, AssetKind3D.Rig, "hi-IN", "demon", "violent");
        var lib = Librarian(registry, new FakeProducer());

        var spec = Spec(AssetKind3D.Rig, "hi-IN", "demon", ImmutableArray.Create("violent"));
        var trace = lib.ResolveBatch(ImmutableArray.Create(spec));

        trace.Entries.Should().ContainSingle().Which.Should().BeOfType<ResolutionTraceEntry.Blocked>();
        trace.BlockedCount.Should().Be(1);
        trace.AllOk.Should().BeFalse();
        trace.Entries[0].Reason.Should().Contain("asset.librarian").And.Contain("blocked");
    }

    [Fact]
    public void FactoryRefused_When_Factory_Says_No()
    {
        var registry = new InMemRegistry();
        var lib = Librarian(registry, new RefusingFactory());

        var trace = lib.ResolveBatch(ImmutableArray.Create(Spec(AssetKind3D.Rig, "hi-IN", "krishna")));

        trace.Entries.Should().ContainSingle().Which.Should().BeOfType<ResolutionTraceEntry.FactoryRefused>();
        trace.FactoryRefusedCount.Should().Be(1);
        trace.AllOk.Should().BeFalse();
        trace.Entries[0].Reason.Should().Contain("GPU offline");
    }

    // ─────────── Mixed batch + ordering ───────────

    [Fact]
    public void Mixed_Batch_Preserves_Input_Order_And_Counts_Honestly()
    {
        var registry = new InMemRegistry();
        Seed(registry, AssetKind3D.Rig, "hi-IN", "krishna", "warrior");
        Seed(registry, AssetKind3D.Rig, "ta-IN", "demon", "violent");
        var factory = new FakeProducer();
        var lib = Librarian(registry, factory);

        var specs = ImmutableArray.Create(
            Spec(AssetKind3D.Rig, "hi-IN", "krishna"),                                   // Resolved
            Spec(AssetKind3D.Rig, "te-IN", "warrior_te"),                                // Generated
            Spec(AssetKind3D.Rig, "ta-IN", "demon", ImmutableArray.Create("violent"))    // Blocked
        );

        var trace = lib.ResolveBatch(specs);

        trace.Entries.Length.Should().Be(3);
        trace.Entries[0].Should().BeOfType<ResolutionTraceEntry.Resolved>();
        trace.Entries[1].Should().BeOfType<ResolutionTraceEntry.Generated>();
        trace.Entries[2].Should().BeOfType<ResolutionTraceEntry.Blocked>();
        trace.ResolvedCount.Should().Be(1);
        trace.GeneratedCount.Should().Be(1);
        trace.BlockedCount.Should().Be(1);
        trace.FactoryRefusedCount.Should().Be(0);
        trace.AllOk.Should().BeFalse();
        factory.SubmitCount.Should().Be(1, "only the te-IN warrior should have hit the factory");
    }

    [Fact]
    public void Repeated_Spec_Inside_Batch_Is_Generated_Once_Then_Resolved()
    {
        // First reference generates; second reference for the SAME
        // (Kind, Bcp47, Name) must see the freshly-registered candidate
        // and Resolve (no second factory call).
        var registry = new InMemRegistry();
        var factory = new FakeProducer();
        var lib = Librarian(registry, factory);

        var specs = ImmutableArray.Create(
            Spec(AssetKind3D.Rig, "hi-IN", "krishna"),
            Spec(AssetKind3D.Rig, "hi-IN", "krishna"));

        var trace = lib.ResolveBatch(specs);

        trace.Entries[0].Should().BeOfType<ResolutionTraceEntry.Generated>();
        trace.Entries[1].Should().BeOfType<ResolutionTraceEntry.Resolved>();
        factory.SubmitCount.Should().Be(1);
        trace.GeneratedCount.Should().Be(1);
        trace.ResolvedCount.Should().Be(1);
    }

    [Fact]
    public void Determinism_Same_Inputs_Yield_Same_Reasons()
    {
        var r1 = new InMemRegistry(); var r2 = new InMemRegistry();
        Seed(r1, AssetKind3D.Rig, "hi-IN", "krishna", "warrior");
        Seed(r2, AssetKind3D.Rig, "hi-IN", "krishna", "warrior");
        var lib1 = Librarian(r1, new FakeProducer());
        var lib2 = Librarian(r2, new FakeProducer());

        var specs = ImmutableArray.Create(
            Spec(AssetKind3D.Rig, "hi-IN", "krishna"),
            Spec(AssetKind3D.Rig, "ta-IN", "kid_ta"));

        var t1 = lib1.ResolveBatch(specs);
        var t2 = lib2.ResolveBatch(specs);

        t1.Entries.Length.Should().Be(t2.Entries.Length);
        for (var i = 0; i < t1.Entries.Length; i++)
        {
            t1.Entries[i].GetType().Should().Be(t2.Entries[i].GetType());
            t1.Entries[i].Reason.Should().Be(t2.Entries[i].Reason);
        }
    }

    // ─────────── Stage-1 readiness smoke ───────────

    [Fact]
    public void Stage1_Readiness_6Spec_Batch_All_Resolves_Or_Generates()
    {
        // 6-spec batch reflecting Tier-C-shaped intent (3 stories ×
        // {Krishna rig, HDRI prop}).  Some pre-registered, some not.
        var registry = new InMemRegistry();
        Seed(registry, AssetKind3D.Rig,  "hi-IN", "krishna", "warrior");
        Seed(registry, AssetKind3D.Prop, "hi-IN", "kurukshetra_hdri", "outdoor", "dawn");

        var factory = new FakeProducer();
        var lib = Librarian(registry, factory);

        var specs = ImmutableArray.Create(
            Spec(AssetKind3D.Rig,  "hi-IN", "krishna"),           // Resolved (T07)
            Spec(AssetKind3D.Prop, "hi-IN", "kurukshetra_hdri"),  // Resolved (T07)
            Spec(AssetKind3D.Rig,  "hi-IN", "narrator"),          // Generated (T08)
            Spec(AssetKind3D.Prop, "hi-IN", "schoolyard_hdri"),   // Generated (T08)
            Spec(AssetKind3D.Rig,  "hi-IN", "explainer"),         // Generated (T09)
            Spec(AssetKind3D.Prop, "hi-IN", "whiteboard_hdri")    // Generated (T09)
        );

        var trace = lib.ResolveBatch(specs);

        trace.Entries.Length.Should().Be(6);
        trace.AllOk.Should().BeTrue("Stage-1 readiness: every spec must resolve or generate");
        trace.ResolvedCount.Should().Be(2);
        trace.GeneratedCount.Should().Be(4);
        trace.BlockedCount.Should().Be(0);
        trace.FactoryRefusedCount.Should().Be(0);
        factory.SubmitCount.Should().Be(4);
        registry.All().Should().HaveCount(6, "every spec must end with a registry row backing it");

        // Every entry's reason starts with the librarian Ns — manifest
        // can serialise the trace verbatim and downstream operators
        // can grep on "asset.librarian" to audit resolution decisions.
        foreach (var entry in trace.Entries)
            entry.Reason.Should().StartWith("asset.librarian");

        // Trace is canonical: dispatcher embeds it under
        // manifest.assetResolutionTrace[] (Stage-2 wiring).
        trace.Reason.Should().Contain("resolved=2").And.Contain("generated=4");
    }

    [Fact]
    public void Stage1_Readiness_RouterClamp_Shape_Library_Resolves_Without_Cycles_Reference()
    {
        // The librarian itself MUST NOT know about the Cycles router —
        // it just hands out candidates.  This fact-asserting test
        // guards against accidental coupling: the resolution trace
        // contains zero references to "cycles" or "Eevee".
        var registry = new InMemRegistry();
        Seed(registry, AssetKind3D.Rig, "hi-IN", "krishna", "warrior");
        var lib = Librarian(registry, new FakeProducer());

        var trace = lib.ResolveBatch(ImmutableArray.Create(Spec(AssetKind3D.Rig, "hi-IN", "krishna")));

        trace.Reason.Should().NotContainAny("cycles", "Cycles", "eevee", "EEVEE", "Eevee3D",
            "the librarian must remain engine-agnostic — router lives in the dispatcher layer");
        foreach (var entry in trace.Entries)
            entry.Reason.Should().NotContainAny("cycles", "Cycles", "eevee", "EEVEE");
    }
}
