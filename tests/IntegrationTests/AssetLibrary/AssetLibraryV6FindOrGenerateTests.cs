// AL6 — Asset Library v2 · Find-or-Generate seam gate suite.
//
// End-to-end (in-mem registry + temp FS blob store):
//   • Search miss → GenerationRequired
//   • Fake factory returns deterministic bytes
//   • AssetRegistrar.Register writes blob + registry row
//   • Re-search now returns Hit
// + Sha-keyed idempotency (re-submit deduplicates).
// + Refused factory surfaces as Outcome.FactoryRefused.
// + HardBlocked search short-circuits — never invokes factory.
// + Hit on first pass — never invokes factory or registrar.
//
// Charter: pure-static, sealed records, primary-ctor only, fixed UTC,
// reason-trace echoed in every Reason, honest verdicts.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.Assets.V2;
using SharedLibrary.Intelligence.Assets.V2.FindOrGenerate;
using SharedLibrary.Intelligence.Assets.V2.NativityFamily;
using SharedLibrary.Intelligence.Assets.V2.Search;
using Xunit;

namespace IntegrationTests.AssetLibrary;

public sealed class AssetLibraryV6FindOrGenerateTests : IDisposable
{
    private static readonly DateTime FixedUtc = new(2026, 5, 4, 12, 0, 0, DateTimeKind.Utc);

    private readonly string _tempRoot;

    public AssetLibraryV6FindOrGenerateTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"al6-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        try { if (Directory.Exists(_tempRoot)) Directory.Delete(_tempRoot, recursive: true); } catch { }
    }

    // ─────────────────────────── helpers ───────────────────────────

    /// <summary>In-memory <see cref="IAssetRegistry"/> used by tests + by the orchestrator.</summary>
    private sealed class InMemRegistry : IAssetRegistry
    {
        private readonly ConcurrentDictionary<string, AssetCandidate> _bySha = new();
        public AssetCandidate? TryGetBySha(string sha256)
            => _bySha.TryGetValue(sha256, out var v) ? v : null;
        public void Add(string sha256, AssetCandidate candidate)
        {
            if (!_bySha.TryAdd(sha256, candidate))
                throw new InvalidOperationException($"sha already registered: {sha256}");
        }
        public IReadOnlyList<AssetCandidate> All() => _bySha.Values.ToList();
    }

    /// <summary>Filesystem blob store under a per-test temp dir.</summary>
    private sealed class FsBlobStore : IAssetBlobStore
    {
        private readonly string _root;
        public FsBlobStore(string root) => _root = root;

        public bool Exists(string sha256)
            => File.Exists(Path.Combine(_root, "_cas", sha256 + ".bin"));

        public void Write(string sha256, string relativePath, ReadOnlyMemory<byte> bytes)
        {
            var cas = Path.Combine(_root, "_cas");
            Directory.CreateDirectory(cas);
            var casPath = Path.Combine(cas, sha256 + ".bin");
            if (!File.Exists(casPath))
                File.WriteAllBytes(casPath, bytes.ToArray());

            // Mirror to the canonical relative path so on-disk layout matches AL1.
            var canonical = Path.Combine(_root, relativePath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(canonical)!);
            if (!File.Exists(canonical))
                File.WriteAllBytes(canonical, bytes.ToArray());
        }
    }

    /// <summary>
    /// Deterministic factory — emits "krishna-bytes-{kind}-{bcp47}" payload
    /// so the same spec always produces the same SHA, exercising idempotency.
    /// </summary>
    private sealed class FakeProducer : IAssetFactory
    {
        public int SubmitCount { get; private set; }

        public AssetFactoryResult Submit(GenerationSpec spec)
        {
            SubmitCount++;
            var name = string.IsNullOrWhiteSpace(spec.Name) ? "produced_asset" : spec.Name;
            var payload = $"al6-{spec.Kind}-{spec.Bcp47}-{name}";
            var bytes = Encoding.UTF8.GetBytes(payload);
            return new AssetFactoryResult.Produced(
                Asset: new AssetFactoryProduce(
                    Bytes: bytes,
                    Name: name,
                    CulturalCues: spec.RequiredCues.IsDefault ? ImmutableArray<string>.Empty : spec.RequiredCues),
                Reason: $"fake-factory: produced {bytes.Length} bytes");
        }
    }

    /// <summary>Always-refusing factory — used to assert the no-silent-fallback rule.</summary>
    private sealed class RefusingFactory : IAssetFactory
    {
        public AssetFactoryResult Submit(GenerationSpec spec)
            => new AssetFactoryResult.Refused("fake-factory: GPU offline");
    }

    /// <summary>
    /// Rebuild an <see cref="IAssetCandidateSource"/> from the registry's
    /// current snapshot.  The orchestrator calls this after a successful
    /// register to surface the new row to <see cref="AssetSearcher.Search"/>.
    /// </summary>
    private static IAssetCandidateSource Rebuild(IAssetRegistry r)
        => new AssetSearcher.InMemoryCandidateSource(r.All().ToImmutableArray());

    private static AssetSearchSpec Spec(
        AssetKind3D kind,
        string bcp47,
        string? name = null,
        IEnumerable<string>? required = null,
        IEnumerable<string>? blocked = null) =>
        new(
            Kind: kind,
            Bcp47: bcp47,
            Name: name,
            StyleHash: null,
            RequiredCues: (required ?? Array.Empty<string>()).ToImmutableArray(),
            HardBlockedCues: (blocked ?? Array.Empty<string>()).ToImmutableArray());

    // ─────────────────────────── AssetRegistrar core ───────────────────────────

    [Fact]
    public void Registrar_Ns_Is_Reason_Traced()
    {
        AssetRegistrar.Ns.Should().Be("asset.registrar");
    }

    [Fact]
    public void Registrar_Sha256_Hex_Is_Lowercase_64_Chars()
    {
        var sha = AssetRegistrar.ComputeSha256Hex(Encoding.UTF8.GetBytes("hello"));
        sha.Length.Should().Be(64);
        sha.Should().MatchRegex("^[0-9a-f]{64}$");
    }

    [Fact]
    public void Registrar_Canonical_Path_Layout_Matches_AL1()
    {
        var p = AssetRegistrar.BuildCanonicalPath(
            AssetKind3D.Rig, "universal/indic/indo-aryan/hi-IN", "krishna", 1);
        p.Should().Be("rig/universal_indic_indo-aryan_hi-IN/krishna/v1/krishna.bin");
    }

    [Fact]
    public void Registrar_Empty_Bytes_Throws()
    {
        var registry = new InMemRegistry();
        var blobs = new FsBlobStore(_tempRoot);
        var produce = new AssetFactoryProduce(ReadOnlyMemory<byte>.Empty, "x", ImmutableArray<string>.Empty);
        var spec = new GenerationSpec(AssetKind3D.Rig, "hi-IN", null, null, ImmutableArray<string>.Empty);
        Action act = () => AssetRegistrar.Register(produce, spec, registry, blobs);
        act.Should().Throw<ArgumentException>().WithMessage("*0 bytes*");
    }

    [Fact]
    public void Registrar_Null_Args_Throw()
    {
        var registry = new InMemRegistry();
        var blobs = new FsBlobStore(_tempRoot);
        var produce = new AssetFactoryProduce(new byte[] { 1 }, "x", ImmutableArray<string>.Empty);
        var spec = new GenerationSpec(AssetKind3D.Rig, "hi-IN", null, null, ImmutableArray<string>.Empty);
        ((Action)(() => AssetRegistrar.Register(null!, spec, registry, blobs))).Should().Throw<ArgumentNullException>();
        ((Action)(() => AssetRegistrar.Register(produce, null!, registry, blobs))).Should().Throw<ArgumentNullException>();
        ((Action)(() => AssetRegistrar.Register(produce, spec, null!, blobs))).Should().Throw<ArgumentNullException>();
        ((Action)(() => AssetRegistrar.Register(produce, spec, registry, null!))).Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Registrar_First_Submit_Creates()
    {
        var registry = new InMemRegistry();
        var blobs = new FsBlobStore(_tempRoot);
        var produce = new AssetFactoryProduce(
            Bytes: Encoding.UTF8.GetBytes("payload-A"),
            Name: "krishna",
            CulturalCues: ImmutableArray.Create("warrior"));
        var spec = new GenerationSpec(AssetKind3D.Rig, "hi-IN", null, null, ImmutableArray<string>.Empty);

        var r = AssetRegistrar.Register(produce, spec, registry, blobs);
        r.Should().BeOfType<RegistrationResult.Created>();
        var c = ((RegistrationResult.Created)r).Candidate;
        c.Name.Should().Be("krishna");
        c.Kind.Should().Be(AssetKind3D.Rig);
        c.Bcp47.Should().Be("hi-IN");
        c.NativityFamilyPath.Should().Be(NativityFamilyTree.PathOf("hi-IN"));
        c.CulturalCues.Should().ContainSingle().Which.Should().Be("warrior");
        c.RelativePath.Should().Be("rig/universal_indic_indo-aryan_hi-IN/krishna/v1/krishna.bin");
        r.Reason.Should().Contain("asset.registrar").And.Contain("created");
    }

    [Fact]
    public void Registrar_Second_Submit_Same_Bytes_Returns_Existing()
    {
        var registry = new InMemRegistry();
        var blobs = new FsBlobStore(_tempRoot);
        var produce = new AssetFactoryProduce(
            Bytes: Encoding.UTF8.GetBytes("payload-B"),
            Name: "arjuna",
            CulturalCues: ImmutableArray<string>.Empty);
        var spec = new GenerationSpec(AssetKind3D.Rig, "hi-IN", null, null, ImmutableArray<string>.Empty);

        var first = AssetRegistrar.Register(produce, spec, registry, blobs);
        var second = AssetRegistrar.Register(produce, spec, registry, blobs);

        first.Should().BeOfType<RegistrationResult.Created>();
        second.Should().BeOfType<RegistrationResult.Existing>();
        ((RegistrationResult.Created)first).Candidate.AssetId
            .Should().Be(((RegistrationResult.Existing)second).Candidate.AssetId);
        registry.All().Should().HaveCount(1);
    }

    [Fact]
    public void Registrar_Different_Bytes_Yield_Different_Rows()
    {
        var registry = new InMemRegistry();
        var blobs = new FsBlobStore(_tempRoot);
        var spec = new GenerationSpec(AssetKind3D.Rig, "hi-IN", null, null, ImmutableArray<string>.Empty);

        var p1 = new AssetFactoryProduce(Encoding.UTF8.GetBytes("one"), "alpha", ImmutableArray<string>.Empty);
        var p2 = new AssetFactoryProduce(Encoding.UTF8.GetBytes("two"), "beta",  ImmutableArray<string>.Empty);

        AssetRegistrar.Register(p1, spec, registry, blobs).Should().BeOfType<RegistrationResult.Created>();
        AssetRegistrar.Register(p2, spec, registry, blobs).Should().BeOfType<RegistrationResult.Created>();
        registry.All().Should().HaveCount(2);
    }

    [Fact]
    public void Registrar_Writes_Bytes_To_Both_Cas_And_Canonical_Path()
    {
        var registry = new InMemRegistry();
        var blobs = new FsBlobStore(_tempRoot);
        var bytes = Encoding.UTF8.GetBytes("payload-canon");
        var produce = new AssetFactoryProduce(bytes, "krishna", ImmutableArray<string>.Empty);
        var spec = new GenerationSpec(AssetKind3D.Rig, "hi-IN", null, null, ImmutableArray<string>.Empty);

        var r = (RegistrationResult.Created)AssetRegistrar.Register(produce, spec, registry, blobs);

        var canonical = Path.Combine(_tempRoot, r.Candidate.RelativePath.Replace('/', Path.DirectorySeparatorChar));
        File.Exists(canonical).Should().BeTrue();
        File.ReadAllBytes(canonical).Should().Equal(bytes);

        var cas = Path.Combine(_tempRoot, "_cas", r.Sha256 + ".bin");
        File.Exists(cas).Should().BeTrue();
    }

    // ─────────────────────────── FindOrGenerate orchestrator ───────────────────────────

    [Fact]
    public void Run_Find_Hit_On_First_Pass_Never_Invokes_Factory()
    {
        // Pre-seed registry with a perfect Hit candidate.
        var registry = new InMemRegistry();
        var blobs = new FsBlobStore(_tempRoot);
        var spec = Spec(AssetKind3D.Rig, "hi-IN");
        var preExisting = new AssetCandidate(
            AssetId: Guid.NewGuid(),
            Kind: AssetKind3D.Rig,
            Name: "krishna",
            Bcp47: "hi-IN",
            NativityFamilyPath: NativityFamilyTree.PathOf("hi-IN"),
            CulturalCues: ImmutableArray<string>.Empty,
            Revision: 1,
            StyleHash: "default",
            RelativePath: "rig/universal_indic_indo-aryan_hi-IN/krishna/v1/krishna.bin");
        registry.Add("seed-sha", preExisting);

        var factory = new FakeProducer();
        var source = Rebuild(registry);

        var outcome = FindOrGenerate.Run(spec, source, factory, registry, blobs, Rebuild);

        outcome.Should().BeOfType<FindOrGenerate.Outcome.Found>();
        ((FindOrGenerate.Outcome.Found)outcome).Verdict.Should().BeOfType<AssetSearchVerdict.Hit>();
        factory.SubmitCount.Should().Be(0); // never called
    }

    [Fact]
    public void Run_Generation_Loop_Closes_The_Loop_End_To_End()
    {
        // Empty registry → search is GenerationRequired → factory produces →
        // registrar persists → re-search MUST return Hit.
        var registry = new InMemRegistry();
        var blobs = new FsBlobStore(_tempRoot);
        var factory = new FakeProducer();
        var spec = Spec(AssetKind3D.Rig, "hi-IN", name: "krishna");

        var outcome = FindOrGenerate.Run(spec, Rebuild(registry), factory, registry, blobs, Rebuild);

        outcome.Should().BeOfType<FindOrGenerate.Outcome.Generated>();
        var gen = (FindOrGenerate.Outcome.Generated)outcome;
        gen.Verdict.Should().BeOfType<AssetSearchVerdict.Hit>();
        gen.Registration.Should().BeOfType<RegistrationResult.Created>();
        factory.SubmitCount.Should().Be(1);
        registry.All().Should().HaveCount(1);

        // The registered candidate MUST surface in a fresh search.
        var verdict = AssetSearcher.Search(Rebuild(registry), spec);
        verdict.Should().BeOfType<AssetSearchVerdict.Hit>();
    }

    [Fact]
    public void Run_Generation_Reason_Echoes_Findorgen_Ns()
    {
        var registry = new InMemRegistry();
        var blobs = new FsBlobStore(_tempRoot);
        var factory = new FakeProducer();
        var spec = Spec(AssetKind3D.Rig, "hi-IN", name: "krishna");
        var outcome = FindOrGenerate.Run(spec, Rebuild(registry), factory, registry, blobs, Rebuild);
        outcome.Reason.Should().Contain(FindOrGenerate.Ns);
    }

    [Fact]
    public void Run_Idempotent_When_Same_Spec_Submitted_Twice()
    {
        var registry = new InMemRegistry();
        var blobs = new FsBlobStore(_tempRoot);
        var factory = new FakeProducer();
        var spec = Spec(AssetKind3D.Rig, "hi-IN", name: "krishna");

        // First call generates and registers.
        var first = FindOrGenerate.Run(spec, Rebuild(registry), factory, registry, blobs, Rebuild);
        first.Should().BeOfType<FindOrGenerate.Outcome.Generated>();

        // Second call with the same spec must short-circuit at search-Hit.
        var second = FindOrGenerate.Run(spec, Rebuild(registry), factory, registry, blobs, Rebuild);
        second.Should().BeOfType<FindOrGenerate.Outcome.Found>();

        factory.SubmitCount.Should().Be(1, "factory must NOT be invoked when search hits");
        registry.All().Should().HaveCount(1, "no duplicate registry rows for the same sha");
    }

    [Fact]
    public void Run_Refused_Factory_Surfaces_Outcome_FactoryRefused()
    {
        var registry = new InMemRegistry();
        var blobs = new FsBlobStore(_tempRoot);
        var factory = new RefusingFactory();
        var spec = Spec(AssetKind3D.Rig, "hi-IN");

        var outcome = FindOrGenerate.Run(spec, Rebuild(registry), factory, registry, blobs, Rebuild);

        outcome.Should().BeOfType<FindOrGenerate.Outcome.FactoryRefused>();
        outcome.Reason.Should().Contain("GPU offline");
        registry.All().Should().BeEmpty();
    }

    [Fact]
    public void Run_HardBlocked_Search_Never_Invokes_Factory()
    {
        // Pre-seed a candidate carrying the hard-blocked cue so search returns HardBlocked.
        var registry = new InMemRegistry();
        var blobs = new FsBlobStore(_tempRoot);
        var c = new AssetCandidate(
            AssetId: Guid.NewGuid(),
            Kind: AssetKind3D.Rig,
            Name: "demon",
            Bcp47: "hi-IN",
            NativityFamilyPath: NativityFamilyTree.PathOf("hi-IN"),
            CulturalCues: ImmutableArray.Create("violent"),
            Revision: 1,
            StyleHash: "default",
            RelativePath: "rig/universal_indic_indo-aryan_hi-IN/demon/v1/demon.bin");
        registry.Add("seed-blocked", c);

        var factory = new FakeProducer();
        var spec = Spec(AssetKind3D.Rig, "hi-IN", blocked: new[] { "violent" });

        var outcome = FindOrGenerate.Run(spec, Rebuild(registry), factory, registry, blobs, Rebuild);

        outcome.Should().BeOfType<FindOrGenerate.Outcome.Blocked>();
        outcome.Reason.Should().Contain("hard-blocked");
        factory.SubmitCount.Should().Be(0);
    }

    [Fact]
    public void Run_Null_Args_Throw()
    {
        var registry = new InMemRegistry();
        var blobs = new FsBlobStore(_tempRoot);
        var factory = new FakeProducer();
        var spec = Spec(AssetKind3D.Rig, "hi-IN");
        Func<IAssetRegistry, IAssetCandidateSource> rebuild = Rebuild;
        var src = Rebuild(registry);

        ((Action)(() => FindOrGenerate.Run(null!, src, factory, registry, blobs, rebuild)))
            .Should().Throw<ArgumentNullException>();
        ((Action)(() => FindOrGenerate.Run(spec, null!, factory, registry, blobs, rebuild)))
            .Should().Throw<ArgumentNullException>();
        ((Action)(() => FindOrGenerate.Run(spec, src, null!, registry, blobs, rebuild)))
            .Should().Throw<ArgumentNullException>();
        ((Action)(() => FindOrGenerate.Run(spec, src, factory, null!, blobs, rebuild)))
            .Should().Throw<ArgumentNullException>();
        ((Action)(() => FindOrGenerate.Run(spec, src, factory, registry, null!, rebuild)))
            .Should().Throw<ArgumentNullException>();
        ((Action)(() => FindOrGenerate.Run(spec, src, factory, registry, blobs, null!)))
            .Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Run_Cultural_Cues_Are_Persisted_From_Factory_Output()
    {
        var registry = new InMemRegistry();
        var blobs = new FsBlobStore(_tempRoot);
        var factory = new FakeProducer();
        var spec = Spec(AssetKind3D.Rig, "hi-IN", name: "krishna",
                        required: new[] { "warrior", "ancient" });

        var outcome = (FindOrGenerate.Outcome.Generated)FindOrGenerate.Run(
            spec, Rebuild(registry), factory, registry, blobs, Rebuild);

        var hit = (AssetSearchVerdict.Hit)outcome.Verdict;
        hit.Candidate.CulturalCues.Should().Contain(new[] { "warrior", "ancient" });
    }
}
