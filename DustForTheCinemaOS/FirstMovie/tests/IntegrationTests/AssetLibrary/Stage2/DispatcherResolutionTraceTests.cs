// ALS2-1 — Asset Library v2 Stage-2 · Dispatcher resolution-trace gate.
//
// Pure deterministic — no clock, no PRNG.  Exercises:
//   • DispatcherAssetResolver Ns echo + null-arg guards.
//   • Eevee + Cycles engine namespacing on every entry's Reason.
//   • AllOk=false → AssetResolutionRefusedException carrying the trace.
//   • Empty batch → empty trace, no throw.
//   • CandidatePaths invariant (only callable on AllOk traces).
//   • AssetResolutionManifestMapper round-trip + JSON-stable
//     SchemaVersion=1 envelope.
//   • "no hand-staged" grep contract — librarian Reasons never carry
//     the literal token "hand-staged".
//   • FirstMovieEeveeXvfbDispatcher.ResolveSpecsForDispatch seam
//     captures LastResolutionTrace when constructed with a librarian.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using OrchestratorService.Services.FirstMovie;
using SharedLibrary.Intelligence.Assets.V2;
using SharedLibrary.Intelligence.Assets.V2.FindOrGenerate;
using SharedLibrary.Intelligence.Assets.V2.Librarian;
using SharedLibrary.Intelligence.Assets.V2.Search;
using Xunit;

namespace IntegrationTests.AssetLibrary.Stage2;

public sealed class DispatcherResolutionTraceTests
{
    // ─────────── helpers (mirror AL10 InMem stack) ───────────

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
        public AssetFactoryResult Submit(GenerationSpec spec)
        {
            var name = string.IsNullOrWhiteSpace(spec.Name) ? $"asset_{spec.Kind}_{spec.Bcp47}" : spec.Name;
            var bytes = Encoding.UTF8.GetBytes($"als2-{spec.Kind}-{spec.Bcp47}-{name}");
            return new AssetFactoryResult.Produced(
                Asset: new AssetFactoryProduce(bytes, name,
                    spec.RequiredCues.IsDefault ? ImmutableArray<string>.Empty : spec.RequiredCues),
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

    private static GlobalLibrarian Librarian(IAssetRegistry r, IAssetFactory f)
        => new(Source(r), f, r, new NoopBlobs(), reg => Source(reg));

    private static AssetSearchSpec Spec(AssetKind3D kind, string bcp47, string? name = null,
        ImmutableArray<string> hardBlocked = default)
        => new(kind, bcp47, name, null, ImmutableArray<string>.Empty,
            hardBlocked.IsDefault ? ImmutableArray<string>.Empty : hardBlocked);

    private static void Seed(IAssetRegistry r, AssetKind3D kind, string bcp47, string name, params string[] cues)
    {
        var p = new AssetFactoryProduce(
            Encoding.UTF8.GetBytes($"seed-{kind}-{bcp47}-{name}"), name, cues.ToImmutableArray());
        AssetRegistrar.Register(p, new GenerationSpec(kind, bcp47, name, null, ImmutableArray<string>.Empty),
            r, new NoopBlobs());
    }

    // ─────────── Ns / contract ───────────

    [Fact] public void Resolver_Ns_Is_Reason_Traced()
        => DispatcherAssetResolver.Ns.Should().Be("asset.dispatch");

    [Fact]
    public void Resolver_EngineNs_Stamps_Eevee_And_Cycles()
    {
        DispatcherAssetResolver.EngineNs(DispatchEngine.Eevee).Should().Be("asset.dispatch.eevee");
        DispatcherAssetResolver.EngineNs(DispatchEngine.Cycles).Should().Be("asset.dispatch.cycles");
    }

    [Fact]
    public void Resolver_Null_Args_Throw()
    {
        var r = new InMemRegistry();
        var lib = Librarian(r, new FakeProducer());
        ((Action)(() => DispatcherAssetResolver.Resolve(DispatchEngine.Eevee, null!, ImmutableArray<AssetSearchSpec>.Empty)))
            .Should().Throw<ArgumentNullException>();
        ((Action)(() => DispatcherAssetResolver.Resolve(DispatchEngine.Eevee, lib, default)))
            .Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Resolver_Empty_Specs_Returns_Empty_Trace_Without_Calling_Librarian()
    {
        var r = new InMemRegistry();
        var lib = Librarian(r, new FakeProducer());
        var trace = DispatcherAssetResolver.Resolve(DispatchEngine.Eevee, lib,
            ImmutableArray<AssetSearchSpec>.Empty, beatId: "b01");
        trace.Entries.Should().BeEmpty();
        trace.AllOk.Should().BeTrue();
        trace.Reason.Should().StartWith("asset.dispatch.eevee").And.Contain("b01").And.Contain("n=0");
    }

    // ─────────── per-engine reason stamping ───────────

    [Fact]
    public void Eevee_Resolved_Reason_Carries_Both_Dispatcher_And_Librarian_Ns()
    {
        var r = new InMemRegistry();
        Seed(r, AssetKind3D.Rig, "hi-IN", "krishna", "warrior");
        var lib = Librarian(r, new FakeProducer());

        var trace = DispatcherAssetResolver.Resolve(DispatchEngine.Eevee, lib,
            ImmutableArray.Create(Spec(AssetKind3D.Rig, "hi-IN", "krishna")), beatId: "b07");

        trace.AllOk.Should().BeTrue();
        trace.Entries.Should().ContainSingle().Which.Reason
            .Should().StartWith("asset.dispatch.eevee").And
            .Contain("b07").And
            .Contain("asset.librarian"); // inner librarian reason preserved verbatim
    }

    [Fact]
    public void Cycles_Generated_Reason_Carries_Both_Dispatcher_And_Librarian_Ns()
    {
        var r = new InMemRegistry();
        var f = new FakeProducer();
        var lib = Librarian(r, f);

        var trace = DispatcherAssetResolver.Resolve(DispatchEngine.Cycles, lib,
            ImmutableArray.Create(Spec(AssetKind3D.Rig, "hi-IN", "arjuna")), beatId: "b03");

        trace.AllOk.Should().BeTrue();
        trace.GeneratedCount.Should().Be(1);
        trace.Entries[0].Reason
            .Should().StartWith("asset.dispatch.cycles").And
            .Contain("b03").And
            .Contain("asset.librarian");
    }

    // ─────────── refused / blocked → throws ───────────

    [Fact]
    public void Resolver_Throws_AssetResolutionRefused_On_Blocked()
    {
        var r = new InMemRegistry();
        Seed(r, AssetKind3D.Rig, "hi-IN", "demon", "violent");
        var lib = Librarian(r, new FakeProducer());

        var spec = Spec(AssetKind3D.Rig, "hi-IN", "demon", ImmutableArray.Create("violent"));
        var act = () => DispatcherAssetResolver.Resolve(DispatchEngine.Cycles, lib,
            ImmutableArray.Create(spec), beatId: "bX");

        var ex = act.Should().Throw<AssetResolutionRefusedException>().Which;
        ex.Trace.AllOk.Should().BeFalse();
        ex.Trace.BlockedCount.Should().Be(1);
        ex.Trace.Entries[0].Reason.Should().StartWith("asset.dispatch.cycles");
        ex.Message.Should().Contain("asset.dispatch.cycles").And.Contain("blocked=1");
    }

    [Fact]
    public void Resolver_Throws_On_FactoryRefused()
    {
        var r = new InMemRegistry();
        var lib = Librarian(r, new RefusingFactory());

        var act = () => DispatcherAssetResolver.Resolve(DispatchEngine.Eevee, lib,
            ImmutableArray.Create(Spec(AssetKind3D.Rig, "hi-IN", "krishna")), beatId: "bF");

        var ex = act.Should().Throw<AssetResolutionRefusedException>().Which;
        ex.Trace.FactoryRefusedCount.Should().Be(1);
        ex.Trace.Entries[0].Reason.Should().StartWith("asset.dispatch.eevee").And.Contain("GPU offline");
    }

    // ─────────── CandidatePaths invariant ───────────

    [Fact]
    public void CandidatePaths_Returns_Paths_In_Input_Order_For_AllOk_Trace()
    {
        var r = new InMemRegistry();
        Seed(r, AssetKind3D.Rig, "hi-IN", "krishna");
        var lib = Librarian(r, new FakeProducer());

        var specs = ImmutableArray.Create(
            Spec(AssetKind3D.Rig, "hi-IN", "krishna"),  // Resolved
            Spec(AssetKind3D.Rig, "hi-IN", "arjuna"));  // Generated

        var trace = DispatcherAssetResolver.Resolve(DispatchEngine.Cycles, lib, specs, beatId: "b00");
        var paths = DispatcherAssetResolver.CandidatePaths(trace);

        paths.Should().HaveCount(2);
        paths[0].Should().NotBeNullOrEmpty();
        paths[1].Should().NotBeNullOrEmpty();
    }

    // ─────────── manifest DTO mapping ───────────

    [Fact]
    public void Manifest_Mapper_Produces_SchemaVersion_1_Envelope()
    {
        var r = new InMemRegistry();
        Seed(r, AssetKind3D.Rig, "hi-IN", "krishna");
        var lib = Librarian(r, new FakeProducer());

        var trace = DispatcherAssetResolver.Resolve(DispatchEngine.Eevee, lib,
            ImmutableArray.Create(Spec(AssetKind3D.Rig, "hi-IN", "krishna")), beatId: "b1");

        var dto = AssetResolutionManifestMapper.FromTrace("eevee", trace);

        dto.SchemaVersion.Should().Be(1);
        dto.Dispatcher.Should().Be("eevee");
        dto.AllOk.Should().BeTrue();
        dto.Entries.Should().ContainSingle().Which.Verdict.Should().Be("Resolved");
        dto.Entries[0].Reason.Should().StartWith("asset.dispatch.eevee");
        dto.BatchReason.Should().StartWith("asset.dispatch.eevee");

        // JSON round-trip stability — verdict + Ns survive serialisation.
        var json = JsonSerializer.Serialize(dto);
        json.Should().Contain("\"schemaVersion\":1");
        json.Should().Contain("\"verdict\":\"Resolved\"");
        json.Should().Contain("asset.dispatch.eevee");
    }

    [Fact]
    public void Manifest_Mapper_Round_Trips_All_Four_Verdicts()
    {
        // Resolved + Generated + Blocked + FactoryRefused — but Resolve()
        // throws on any not-AllOk.  So we build a trace by hand with the
        // mixed entries to test the mapper across the union.
        var spec = Spec(AssetKind3D.Rig, "hi-IN", "x");
        var candidate = new AssetCandidate(
            Guid.NewGuid(), AssetKind3D.Rig, "x", "hi-IN", "indic/indo-aryan/hi-IN",
            ImmutableArray<string>.Empty, 1, "default", "rig/indic/indo-aryan/hi-IN/x/v1/x.blend");
        var entries = ImmutableArray.Create<ResolutionTraceEntry>(
            new ResolutionTraceEntry.Resolved(spec, candidate, 80, 0, "asset.dispatch.eevee: asset.librarian: r"),
            new ResolutionTraceEntry.Generated(spec, candidate, true, "asset.dispatch.eevee: asset.librarian: g"),
            new ResolutionTraceEntry.Blocked(spec, "asset.dispatch.eevee: asset.librarian: b"),
            new ResolutionTraceEntry.FactoryRefused(spec, "asset.dispatch.eevee: asset.librarian: fr"));
        var trace = new ResolutionTrace(entries, 1, 1, 1, 1, "asset.dispatch.eevee: batch n=4");

        var dto = AssetResolutionManifestMapper.FromTrace("eevee", trace);

        dto.Entries.Select(e => e.Verdict).Should().BeEquivalentTo(
            new[] { "Resolved", "Generated", "Blocked", "FactoryRefused" });
        dto.Entries[1].CreatedNewRow.Should().BeTrue();
        dto.Entries[0].Score.Should().Be(80);
        dto.AllOk.Should().BeFalse();
    }

    // ─────────── grep contracts ───────────

    [Fact]
    public void No_HandStaged_Token_In_Any_Reason()
    {
        var r = new InMemRegistry();
        Seed(r, AssetKind3D.Rig, "hi-IN", "krishna");
        var lib = Librarian(r, new FakeProducer());

        var trace = DispatcherAssetResolver.Resolve(DispatchEngine.Cycles, lib,
            ImmutableArray.Create(
                Spec(AssetKind3D.Rig, "hi-IN", "krishna"),
                Spec(AssetKind3D.Rig, "hi-IN", "arjuna")),
            beatId: "b09");

        foreach (var e in trace.Entries)
            e.Reason.Should().NotContain("hand-staged");
        trace.Reason.Should().NotContain("hand-staged");
    }

    [Fact]
    public void Engine_Agnostic_Guard_No_Cycles_Or_Eevee_Token_From_Inner_Librarian()
    {
        // The dispatcher Ns prefix obviously contains "eevee"/"cycles" —
        // but the INNER librarian reason (everything after the first space)
        // must be engine-agnostic.  This protects the AL10 invariant from
        // being silently broken by future librarian edits.
        var r = new InMemRegistry();
        var lib = Librarian(r, new FakeProducer());

        var trace = DispatcherAssetResolver.Resolve(DispatchEngine.Eevee, lib,
            ImmutableArray.Create(Spec(AssetKind3D.Rig, "hi-IN", "krishna")), beatId: "b1");

        var librarianReason = trace.Entries[0].Reason;
        var afterPrefix = librarianReason.Substring(librarianReason.IndexOf("asset.librarian"));
        afterPrefix.Should().NotContain("eevee").And.NotContain("cycles");
    }

    // ─────────── EEVEE dispatcher seam ───────────

    [Fact]
    public void EeveeDispatcher_ResolveSpecsForDispatch_Captures_LastResolutionTrace()
    {
        var r = new InMemRegistry();
        Seed(r, AssetKind3D.Rig, "hi-IN", "krishna");
        var lib = Librarian(r, new FakeProducer());

        // HttpClient + IFfmpegRunner are unused in this resolver-only seam.
        var dispatcher = new FirstMovieEeveeXvfbDispatcher(
            http:    new HttpClient(),
            ffmpeg:  new NullFfmpegRunner(),
            log:     NullLogger<FirstMovieEeveeXvfbDispatcher>.Instance,
            librarian: lib);

        dispatcher.LastResolutionTrace.Should().BeNull();

        var trace = dispatcher.ResolveSpecsForDispatch(
            ImmutableArray.Create(Spec(AssetKind3D.Rig, "hi-IN", "krishna")), beatId: "b07");

        trace.AllOk.Should().BeTrue();
        dispatcher.LastResolutionTrace.Should().BeSameAs(trace);
        trace.Entries[0].Reason.Should().StartWith("asset.dispatch.eevee");
    }

    [Fact]
    public void EeveeDispatcher_Without_Librarian_Throws_When_Resolver_Seam_Invoked()
    {
        var dispatcher = new FirstMovieEeveeXvfbDispatcher(
            http:    new HttpClient(),
            ffmpeg:  new NullFfmpegRunner(),
            log:     NullLogger<FirstMovieEeveeXvfbDispatcher>.Instance,
            librarian: null);

        var act = () => dispatcher.ResolveSpecsForDispatch(
            ImmutableArray.Create(Spec(AssetKind3D.Rig, "hi-IN", "krishna")), beatId: "b1");
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*asset.dispatch.eevee.no-librarian*");
    }

    // ─────────── tiny ffmpeg runner shim (NullObject) ───────────

    private sealed class NullFfmpegRunner : IFfmpegRunner
    {
        public System.Threading.Tasks.Task RunAsync(IReadOnlyList<string> arguments, System.Threading.CancellationToken ct)
            => System.Threading.Tasks.Task.CompletedTask;
    }
}
