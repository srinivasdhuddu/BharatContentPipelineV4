// Bharat Cinema OS · Fusion F5 tests — CinemaFusionOrchestrator.
//
// Filter: --filter "FullyQualifiedName~CinemaOSFusion.Orchestrator".

using System.Collections.Immutable;
using System.Numerics;
using CinemaOS.Cpf;
using CinemaOS.Field;
using CinemaOS.Symbol;
using SharedLibrary.Intelligence.Assets.V2;
using SharedLibrary.Intelligence.Assets.V2.FindOrGenerate;
using SharedLibrary.Intelligence.Assets.V2.Librarian;
using SharedLibrary.Intelligence.Assets.V2.Search;
using SharedLibrary.Intelligence.Fusion;

namespace IntegrationTests.CinemaOSFusion.Orchestrator;

[Trait("Phase", "Master-F5")]
public sealed class CinemaFusionOrchestratorTests
{
    private static readonly DateTimeOffset FixedUtc =
        new(2026, 5, 11, 12, 0, 0, TimeSpan.Zero);

    private const int D = 2753;
    private const int E = 17;
    private const int N = 3233;

    // ---- Stub librarian + counting fake render -----------------------

    private sealed class StubLibrarian : IGlobalLibrarian
    {
        public int CallCount { get; private set; }
        public ResolutionTrace ResolveBatch(
            ImmutableArray<AssetSearchSpec> specs)
        {
            CallCount++;
            var entries = ImmutableArray.CreateBuilder<ResolutionTraceEntry>(
                specs.Length);
            foreach (var spec in specs)
            {
                var cand = new AssetCandidate(
                    AssetId: Guid.Parse(
                        "00000000-0000-0000-0000-000000000001"),
                    Kind: spec.Kind,
                    Name: spec.Name ?? "unnamed",
                    Bcp47: spec.Bcp47,
                    NativityFamilyPath: spec.Bcp47,
                    CulturalCues: ImmutableArray<string>.Empty,
                    Revision: 1,
                    StyleHash: "default",
                    RelativePath: string.Concat(
                        spec.Kind.ToString().ToLowerInvariant(),
                        "/", spec.Name ?? "unnamed",
                        "/v1/asset.blend"));
                entries.Add(new ResolutionTraceEntry.Resolved(
                    Spec: spec,
                    Candidate: cand,
                    Score: 100,
                    AscendDistance: 0,
                    Reason: $"asset.librarian.stub.hit.kind={spec.Kind}"));
            }
            return new ResolutionTrace(
                Entries: entries.ToImmutable(),
                ResolvedCount: specs.Length,
                GeneratedCount: 0,
                BlockedCount: 0,
                FactoryRefusedCount: 0,
                Reason: $"asset.librarian.stub.batch.count={specs.Length}");
        }
    }

    private sealed class CountingFakeProducer : IRenderSliceProducer
    {
        public int CallCount { get; private set; }
        private readonly FakeRenderSliceProducer _inner = new();
        public RenderSlice Produce(
            MeaningBundle bundle, AssetSlice assetSlice, string seed)
        {
            CallCount++;
            return _inner.Produce(bundle, assetSlice, seed);
        }
    }

    private static ImmutableArray<double> Pressures(
        double desire, double fear, double anger, double grief,
        double hope, double resolve, double doubt, double loyalty) =>
        ImmutableArray.Create(
            desire, fear, anger, grief,
            hope, resolve, doubt, loyalty);

    private static CinemaStorySpec Krishna_Arjuna_Spec(
        string storyId = "story-fusion-5",
        string seed = "seed-fusion-5") =>
        new(
            StoryId: storyId,
            Seed: seed,
            TimestampUtc: FixedUtc,
            FieldCellCount: 4,
            FieldDecay: 0.05,
            FieldPropagation: 0.10,
            Impulses: ImmutableArray.Create(
                new FieldImpulse(
                    "0001", FieldAxis.Grief, 0.50,
                    "cinema.fusion.run.test.impulse")),
            SymbolTags: ImmutableArray.Create(
                new SymbolTag(
                    "0001", SymbolToken.Rain, 1.0,
                    "cinema.fusion.run.test.rain")),
            GravityBindings: ImmutableArray.Create(
                ("props/empty_chair", "0001")),
            Characters: ImmutableArray.Create(
                new CharacterPressure(
                    "krishna",
                    Pressures(0.20, 0.05, 0.05, 0.10,
                        0.40, 0.60, 0.05, 0.50),
                    0.30, 0.45),
                new CharacterPressure(
                    "arjuna",
                    Pressures(0.10, 0.40, 0.10, 0.50,
                        0.20, 0.15, 0.55, 0.40),
                    0.25, 0.50)),
            Relations: ImmutableArray.Create(
                new CharacterRelation("krishna", "arjuna", 0.10, 0.85)),
            Reason: "cinema.fusion.run.test.spec");

    // ---- 1. Happy path runs every pillar ------------------------------

    [Fact]
    public void Run_HappyPath_Calls_Librarian_And_Render()
    {
        var lib = new StubLibrarian();
        var ren = new CountingFakeProducer();
        var b = CinemaFusionOrchestrator.Run(
            Krishna_Arjuna_Spec(), "seed-A", "hi-IN",
            lib, ren, privacyBudgetEpsilon: 1.0);

        Assert.False(b.PrivacyFrozen);
        Assert.Equal(1, lib.CallCount);
        Assert.Equal(1, ren.CallCount);
        Assert.NotEmpty(b.Assets.ResolvedAssetPaths);
        Assert.Equal(
            RenderSliceContract.LegalEngine, b.Render.Engine);
    }

    // ---- 2. Frozen short-circuit BEFORE librarian + render -----------

    [Fact]
    public void Run_FrozenEpsilon_ShortCircuits_Before_Librarian()
    {
        var lib = new StubLibrarian();
        var ren = new CountingFakeProducer();
        var b = CinemaFusionOrchestrator.Run(
            Krishna_Arjuna_Spec(), "seed-A", "hi-IN",
            lib, ren, privacyBudgetEpsilon: 0.0);

        Assert.True(b.PrivacyFrozen);
        Assert.Equal(0, lib.CallCount);
        Assert.Equal(0, ren.CallCount);
        Assert.Empty(b.Assets.ResolvedAssetPaths);
        Assert.Equal(
            CinemaFusionOrchestrator.FrozenSentinelHex,
            b.Render.ManifestJsonHex);
    }

    // ---- 3. NaN epsilon also freezes ---------------------------------

    [Fact]
    public void Run_NaNEpsilon_ShortCircuits()
    {
        var lib = new StubLibrarian();
        var ren = new CountingFakeProducer();
        var b = CinemaFusionOrchestrator.Run(
            Krishna_Arjuna_Spec(), "seed-A", "hi-IN",
            lib, ren, privacyBudgetEpsilon: double.NaN);

        Assert.True(b.PrivacyFrozen);
        Assert.Equal(0, lib.CallCount);
        Assert.Equal(0, ren.CallCount);
    }

    // ---- 4. Determinism by seed --------------------------------------

    [Fact]
    public void Run_Is_Deterministic_For_Same_Inputs()
    {
        var b1 = CinemaFusionOrchestrator.Run(
            Krishna_Arjuna_Spec(), "seed-A", "hi-IN",
            new StubLibrarian(), new CountingFakeProducer(),
            privacyBudgetEpsilon: 1.0);
        var b2 = CinemaFusionOrchestrator.Run(
            Krishna_Arjuna_Spec(), "seed-A", "hi-IN",
            new StubLibrarian(), new CountingFakeProducer(),
            privacyBudgetEpsilon: 1.0);

        Assert.Equal(
            CinemaFusionBundleOps.Blake2bHex(b1),
            CinemaFusionBundleOps.Blake2bHex(b2));
    }

    // ---- 5. Different seed changes the bundle hash --------------------

    [Fact]
    public void Run_BundleHash_Changes_With_Seed()
    {
        var b1 = CinemaFusionOrchestrator.Run(
            Krishna_Arjuna_Spec(), "seed-A", "hi-IN",
            new StubLibrarian(), new CountingFakeProducer(),
            privacyBudgetEpsilon: 1.0);
        var b2 = CinemaFusionOrchestrator.Run(
            Krishna_Arjuna_Spec(), "seed-B", "hi-IN",
            new StubLibrarian(), new CountingFakeProducer(),
            privacyBudgetEpsilon: 1.0);

        Assert.NotEqual(
            CinemaFusionBundleOps.Blake2bHex(b1),
            CinemaFusionBundleOps.Blake2bHex(b2));
    }

    // ---- 6. Sign + verify round-trip ---------------------------------

    [Fact]
    public void RunAndSeal_RoundTrips_Through_Verify()
    {
        var verdict = CinemaFusionOrchestrator.RunAndSeal(
            Krishna_Arjuna_Spec(), "seed-A", "hi-IN",
            new StubLibrarian(), new CountingFakeProducer(),
            privacyBudgetEpsilon: 1.0,
            d: D, n: N);

        Assert.True(CinemaFusionBundleOps.VerifyVerdict(
            verdict, eExp: E, n: N));
    }

    // ---- 7. Tampering breaks Verify (CIL #5 provenance binding) ------

    [Fact]
    public void Tampered_Bundle_Fails_Verify()
    {
        var verdict = CinemaFusionOrchestrator.RunAndSeal(
            Krishna_Arjuna_Spec(), "seed-A", "hi-IN",
            new StubLibrarian(), new CountingFakeProducer(),
            privacyBudgetEpsilon: 1.0, d: D, n: N);

        var tampered = verdict with
        {
            Bundle = verdict.Bundle with
            {
                Reflect = verdict.Bundle.Reflect with
                {
                    CognitiveBundleHashHex = "TAMPERED",
                },
            },
        };

        Assert.False(CinemaFusionBundleOps.VerifyVerdict(
            tampered, eExp: E, n: N));
    }

    // ---- 8. CognitiveBundleHash is bound at slice creation -----------

    [Fact]
    public void Bundle_CognitiveBundleHash_Bound_From_Verdict()
    {
        var b = CinemaFusionOrchestrator.Run(
            Krishna_Arjuna_Spec(), "seed-A", "hi-IN",
            new StubLibrarian(), new CountingFakeProducer(),
            privacyBudgetEpsilon: 1.0);

        Assert.False(string.IsNullOrEmpty(
            b.Reflect.CognitiveBundleHashHex));
        Assert.False(string.IsNullOrEmpty(
            b.Reflect.VerdictHashHex));
        Assert.NotEqual(
            b.Reflect.CognitiveBundleHashHex,
            b.Reflect.VerdictHashHex);
    }

    // ---- 9. KernelTraceId threads every slice ------------------------

    [Fact]
    public void TraceId_Threads_Every_Slice()
    {
        var b = CinemaFusionOrchestrator.Run(
            Krishna_Arjuna_Spec(), "seed-A", "hi-IN",
            new StubLibrarian(), new CountingFakeProducer(),
            privacyBudgetEpsilon: 1.0);

        Assert.Equal(b.TraceId, b.Meaning.TraceId);
        Assert.Equal(b.TraceId, b.Assets.TraceId);
        Assert.Equal(b.TraceId, b.Render.TraceId);
        Assert.Equal(b.TraceId, b.Reflect.TraceId);
    }

    // ---- 10. Reason echoes Ns + frozen flag --------------------------

    [Fact]
    public void Reason_Echoes_Ns_And_Frozen_Flag()
    {
        var bHot = CinemaFusionOrchestrator.Run(
            Krishna_Arjuna_Spec(), "seed-A", "hi-IN",
            new StubLibrarian(), new CountingFakeProducer(),
            privacyBudgetEpsilon: 1.0);
        var bCold = CinemaFusionOrchestrator.Run(
            Krishna_Arjuna_Spec(), "seed-A", "hi-IN",
            new StubLibrarian(), new CountingFakeProducer(),
            privacyBudgetEpsilon: 0.0);

        Assert.StartsWith(
            CinemaFusionOrchestrator.Ns + ".run.", bHot.Reason);
        Assert.Contains("frozen=false", bHot.Reason);
        Assert.Contains("frozen=true", bCold.Reason);
    }

    // ---- 11. Render slice satisfies the F4 contract ------------------

    [Fact]
    public void Render_Slice_Satisfies_F4_Contract()
    {
        var b = CinemaFusionOrchestrator.Run(
            Krishna_Arjuna_Spec(), "seed-A", "hi-IN",
            new StubLibrarian(), new CountingFakeProducer(),
            privacyBudgetEpsilon: 1.0);

        // Should NOT throw.
        RenderSliceContract.Validate(b.Render);
    }
}
