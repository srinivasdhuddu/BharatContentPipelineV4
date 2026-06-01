// Bharat Cinema OS · Fusion F6 — T07 end-to-end with fake render.
//
// One full deterministic fusion run for T07 inputs (Krishna ↔ Arjuna)
// using the FakeRenderSliceProducer. Proves the wiring with no GPU
// dependency.
//
// Filter: --filter "FullyQualifiedName~CinemaOSFusion.EndToEnd".
// Env flag: RUN_CINEMA_FUSION=1 (charter #8 per-phase gate flag).

using System.Collections.Immutable;
using CinemaOS.Cpf;
using CinemaOS.Field;
using CinemaOS.Symbol;
using SharedLibrary.Intelligence.Assets.V2;
using SharedLibrary.Intelligence.Assets.V2.FindOrGenerate;
using SharedLibrary.Intelligence.Assets.V2.Librarian;
using SharedLibrary.Intelligence.Assets.V2.Search;
using SharedLibrary.Intelligence.Fusion;

namespace IntegrationTests.CinemaOSFusion.EndToEnd;

[Trait("Phase", "Master-F6")]
public sealed class CinemaOSFusionT07EndToEndTests
{
    private static readonly DateTimeOffset FixedUtc =
        new(2026, 5, 11, 12, 0, 0, TimeSpan.Zero);

    private const int D = 2753;
    private const int E = 17;
    private const int N = 3233;

    private static bool ShouldRun() =>
        string.Equals(
            Environment.GetEnvironmentVariable("RUN_CINEMA_FUSION"),
            "1", StringComparison.Ordinal);

    // ---- Stub librarian (always Hit) ----------------------------------

    private sealed class StubLibrarian : IGlobalLibrarian
    {
        public ResolutionTrace ResolveBatch(
            ImmutableArray<AssetSearchSpec> specs)
        {
            var entries = ImmutableArray.CreateBuilder<ResolutionTraceEntry>(
                specs.Length);
            foreach (var spec in specs)
            {
                entries.Add(new ResolutionTraceEntry.Resolved(
                    Spec: spec,
                    Candidate: new AssetCandidate(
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
                            "/v1/asset.blend")),
                    Score: 100,
                    AscendDistance: 0,
                    Reason: "asset.librarian.t07.hit"));
            }
            return new ResolutionTrace(
                entries.ToImmutable(),
                ResolvedCount: specs.Length,
                GeneratedCount: 0,
                BlockedCount: 0,
                FactoryRefusedCount: 0,
                Reason: "asset.librarian.t07.batch.ok");
        }
    }

    private static ImmutableArray<double> P(
        double d, double f, double a, double g,
        double h, double r, double dt, double l) =>
        ImmutableArray.Create(d, f, a, g, h, r, dt, l);

    private static CinemaStorySpec T07_Spec() =>
        new(
            StoryId: "story-t07-krishna-arjuna",
            Seed: "seed-t07",
            TimestampUtc: FixedUtc,
            FieldCellCount: 6,
            FieldDecay: 0.05,
            FieldPropagation: 0.10,
            Impulses: ImmutableArray.Create(
                new FieldImpulse(
                    "0001", FieldAxis.Grief, 0.60,
                    "cinema.fusion.t07.impulse.arjuna-grief"),
                new FieldImpulse(
                    "0002", FieldAxis.Hope, 0.40,
                    "cinema.fusion.t07.impulse.krishna-hope")),
            SymbolTags: ImmutableArray.Create(
                new SymbolTag(
                    "0001", SymbolToken.Rain, 1.0,
                    "cinema.fusion.t07.tag.rain"),
                new SymbolTag(
                    "0003", SymbolToken.EmptyChair, 0.85,
                    "cinema.fusion.t07.tag.empty-chair"),
                new SymbolTag(
                    "0005", SymbolToken.Threshold, 0.70,
                    "cinema.fusion.t07.tag.threshold")),
            GravityBindings: ImmutableArray.Create(
                ("props/empty_chair", "0003"),
                ("props/threshold",   "0005")),
            Characters: ImmutableArray.Create(
                new CharacterPressure(
                    "krishna",
                    P(0.20, 0.05, 0.05, 0.10, 0.40, 0.60, 0.05, 0.50),
                    0.30, 0.45),
                new CharacterPressure(
                    "arjuna",
                    P(0.10, 0.40, 0.10, 0.50, 0.20, 0.15, 0.55, 0.40),
                    0.25, 0.50)),
            Relations: ImmutableArray.Create(
                new CharacterRelation("krishna", "arjuna", 0.10, 0.85)),
            Reason: "cinema.fusion.t07.spec");

    // ---- 1. Full run produces a signed verdict that verifies ---------

    [Fact]
    public void T07_FullRun_Signs_And_Verifies()
    {
        if (!ShouldRun()) return;
        var verdict = CinemaFusionOrchestrator.RunAndSeal(
            T07_Spec(), "seed-t07", "hi-IN",
            new StubLibrarian(), new FakeRenderSliceProducer(),
            privacyBudgetEpsilon: 1.0, d: D, n: N);

        Assert.True(CinemaFusionBundleOps.VerifyVerdict(
            verdict, eExp: E, n: N));
        Assert.False(verdict.Bundle.PrivacyFrozen);
        Assert.NotEmpty(verdict.Bundle.Assets.ResolvedAssetPaths);
    }

    // ---- 2. Bundle hash deterministic across two runs ----------------

    [Fact]
    public void T07_BundleHash_Is_Deterministic_Across_Two_Runs()
    {
        if (!ShouldRun()) return;
        var b1 = CinemaFusionOrchestrator.Run(
            T07_Spec(), "seed-t07", "hi-IN",
            new StubLibrarian(), new FakeRenderSliceProducer(),
            privacyBudgetEpsilon: 1.0);
        var b2 = CinemaFusionOrchestrator.Run(
            T07_Spec(), "seed-t07", "hi-IN",
            new StubLibrarian(), new FakeRenderSliceProducer(),
            privacyBudgetEpsilon: 1.0);

        Assert.Equal(
            CinemaFusionBundleOps.Blake2bHex(b1),
            CinemaFusionBundleOps.Blake2bHex(b2));
    }

    // ---- 3. Frozen path freezes ALL slices ---------------------------

    [Fact]
    public void T07_Frozen_Path_Freezes_All_Downstream_Slices()
    {
        if (!ShouldRun()) return;
        var b = CinemaFusionOrchestrator.Run(
            T07_Spec(), "seed-t07", "hi-IN",
            new StubLibrarian(), new FakeRenderSliceProducer(),
            privacyBudgetEpsilon: 0.0);

        Assert.True(b.PrivacyFrozen);
        Assert.Empty(b.Assets.ResolvedAssetPaths);
        Assert.Empty(b.Render.CharacterBlends);
        Assert.Equal(
            CinemaFusionOrchestrator.FrozenSentinelHex,
            b.Render.ManifestJsonHex);
        Assert.True(b.Reflect.PrivacyFrozen);
        Assert.True(double.IsNaN(b.Reflect.OverallResonance));
    }

    // ---- 4. KernelTraceId appears in every Reason --------------------

    [Fact]
    public void T07_KernelTraceId_Threads_Every_Reason()
    {
        if (!ShouldRun()) return;
        var b = CinemaFusionOrchestrator.Run(
            T07_Spec(), "seed-t07", "hi-IN",
            new StubLibrarian(), new FakeRenderSliceProducer(),
            privacyBudgetEpsilon: 1.0);

        var trace = b.TraceId.Value;
        Assert.Contains(trace, b.Reason);
        Assert.Contains(trace, b.Meaning.Reason);
        Assert.Contains(trace, b.Assets.Reason);
        Assert.Contains(trace, b.Render.Reason);
        Assert.Contains(trace, b.Reflect.Reason);
    }

    // ---- 5. Fake render manifest carries the shipped-fake sentinel --
    //         (so a real pHash gate will reject it loudly) ------------

    [Fact]
    public void T07_Manifest_Carries_Shipped_Fake_Sentinel()
    {
        if (!ShouldRun()) return;
        var b = CinemaFusionOrchestrator.Run(
            T07_Spec(), "seed-t07", "hi-IN",
            new StubLibrarian(), new FakeRenderSliceProducer(),
            privacyBudgetEpsilon: 1.0);

        Assert.StartsWith(
            FakeRenderSliceProducer.ShippedFakeSentinelHex,
            b.Render.ManifestJsonHex);
    }
}
