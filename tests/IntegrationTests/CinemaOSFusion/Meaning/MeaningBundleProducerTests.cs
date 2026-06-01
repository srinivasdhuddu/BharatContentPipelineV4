// Bharat Cinema OS · Fusion F2 tests — MeaningBundleProducer chains
// P0e → P0f → P0g → P0h → P0i → P0j deterministically.
//
// Filter target: --filter "FullyQualifiedName~CinemaOSFusion.Meaning".
// Lock plan §F2 minimum was 6 tests; we ship 9.

using System.Collections.Immutable;
using CinemaOS.Cpf;
using CinemaOS.Field;
using CinemaOS.Symbol;
using SharedLibrary.Intelligence.Fusion;

namespace IntegrationTests.CinemaOSFusion.Meaning;

[Trait("Phase", "Master-F2")]
public sealed class MeaningBundleProducerTests
{
    private static readonly DateTimeOffset FixedUtc =
        new(2026, 5, 11, 12, 0, 0, TimeSpan.Zero);

    private const int D = 2753;
    private const int E = 17;
    private const int N = 3233;

    // ---- Helpers ------------------------------------------------------

    private static ImmutableArray<double> Pressures(
        double desire, double fear, double anger, double grief,
        double hope, double resolve, double doubt, double loyalty)
    {
        // Order locked to CharacterPressureAxis enum order.
        return ImmutableArray.Create(
            desire, fear, anger, grief,
            hope, resolve, doubt, loyalty);
    }

    private static CinemaStorySpec BuildSpec(
        string storyId = "story-fusion-1",
        string seed = "seed-fusion-1")
    {
        return new CinemaStorySpec(
            StoryId: storyId,
            Seed: seed,
            TimestampUtc: FixedUtc,
            FieldCellCount: 4,
            FieldDecay: 0.05,
            FieldPropagation: 0.10,
            Impulses: ImmutableArray.Create(
                new FieldImpulse(
                    "0001", FieldAxis.Grief, 0.50,
                    "cinema.fusion.meaning.test.impulse")),
            SymbolTags: ImmutableArray.Create(
                new SymbolTag(
                    "0001", SymbolToken.Rain, 1.0,
                    "cinema.fusion.meaning.test.tag")),
            GravityBindings: ImmutableArray.Create(
                ("props/empty_chair", "0001")),
            Characters: ImmutableArray.Create(
                new CharacterPressure(
                    CharacterId: "krishna",
                    Pressures: Pressures(
                        desire: 0.20, fear: 0.05, anger: 0.05,
                        grief: 0.10, hope: 0.40, resolve: 0.60,
                        doubt: 0.05, loyalty: 0.50),
                    MemoryGravity: 0.30,
                    CinematicInfluence: 0.45),
                new CharacterPressure(
                    CharacterId: "arjuna",
                    Pressures: Pressures(
                        desire: 0.10, fear: 0.40, anger: 0.10,
                        grief: 0.50, hope: 0.20, resolve: 0.15,
                        doubt: 0.55, loyalty: 0.40),
                    MemoryGravity: 0.25,
                    CinematicInfluence: 0.50)),
            Relations: ImmutableArray.Create(
                new CharacterRelation(
                    FromId: "krishna", ToId: "arjuna",
                    Tension: 0.10, Affinity: 0.85)),
            Reason: "cinema.fusion.meaning.test.spec");
    }

    // ---- 1. Same spec → identical bundle (byte-equal) ----------------

    [Fact]
    public void Produce_Is_Deterministic_For_Same_Spec()
    {
        var b1 = MeaningBundleProducer.Produce(BuildSpec());
        var b2 = MeaningBundleProducer.Produce(BuildSpec());

        Assert.Equal(b1.TraceId, b2.TraceId);
        Assert.Equal(b1.FieldHashHex, b2.FieldHashHex);
        Assert.Equal(b1.SymbolHashHex, b2.SymbolHashHex);
        Assert.Equal(b1.WorldTickHashHex, b2.WorldTickHashHex);
        Assert.Equal(b1.TensorHashHex, b2.TensorHashHex);
        Assert.Equal(b1.BeatHashHex, b2.BeatHashHex);
        Assert.Equal(b1.MusicHashHex, b2.MusicHashHex);
        Assert.Equal(b1.Reason, b2.Reason);
    }

    // ---- 2. Every hash field is a non-empty hex string ----------------

    [Fact]
    public void Produce_Emits_Six_NonEmpty_Hashes()
    {
        var b = MeaningBundleProducer.Produce(BuildSpec());

        Assert.False(string.IsNullOrEmpty(b.FieldHashHex));
        Assert.False(string.IsNullOrEmpty(b.SymbolHashHex));
        Assert.False(string.IsNullOrEmpty(b.WorldTickHashHex));
        Assert.False(string.IsNullOrEmpty(b.TensorHashHex));
        Assert.False(string.IsNullOrEmpty(b.BeatHashHex));
        Assert.False(string.IsNullOrEmpty(b.MusicHashHex));
    }

    // ---- 3. Trace id is sensitive to seed -----------------------------

    [Fact]
    public void TraceId_Changes_When_Seed_Changes()
    {
        var b1 = MeaningBundleProducer.Produce(BuildSpec(seed: "seed-A"));
        var b2 = MeaningBundleProducer.Produce(BuildSpec(seed: "seed-B"));

        Assert.NotEqual(b1.TraceId, b2.TraceId);
    }

    // ---- 4. Different impulses → different FieldHashHex ---------------

    [Fact]
    public void FieldHash_Changes_When_Impulses_Change()
    {
        var spec1 = BuildSpec();
        var spec2 = spec1 with
        {
            Impulses = ImmutableArray.Create(
                new FieldImpulse(
                    "0002", FieldAxis.Hope, 0.70,
                    "cinema.fusion.meaning.test.impulse-alt")),
        };

        var b1 = MeaningBundleProducer.Produce(spec1);
        var b2 = MeaningBundleProducer.Produce(spec2);

        Assert.NotEqual(b1.FieldHashHex, b2.FieldHashHex);
    }

    // ---- 5. Different symbol tags → different SymbolHashHex -----------

    [Fact]
    public void SymbolHash_Changes_When_Tags_Change()
    {
        var spec1 = BuildSpec();
        var spec2 = spec1 with
        {
            SymbolTags = ImmutableArray.Create(
                new SymbolTag(
                    "0001", SymbolToken.Mirror, 0.5,
                    "cinema.fusion.meaning.test.tag-alt")),
        };

        var b1 = MeaningBundleProducer.Produce(spec1);
        var b2 = MeaningBundleProducer.Produce(spec2);

        Assert.NotEqual(b1.SymbolHashHex, b2.SymbolHashHex);
    }

    // ---- 6. Different characters → different BeatHashHex --------------

    [Fact]
    public void BeatHash_Changes_When_Characters_Change()
    {
        var spec1 = BuildSpec();
        var spec2 = spec1 with
        {
            Characters = ImmutableArray.Create(
                new CharacterPressure(
                    CharacterId: "krishna",
                    Pressures: Pressures(
                        desire: 0.05, fear: 0.05, anger: 0.95,
                        grief: 0.05, hope: 0.05, resolve: 0.05,
                        doubt: 0.05, loyalty: 0.05),
                    MemoryGravity: 0.10,
                    CinematicInfluence: 0.10)),
            Relations = ImmutableArray<CharacterRelation>.Empty,
        };

        var b1 = MeaningBundleProducer.Produce(spec1);
        var b2 = MeaningBundleProducer.Produce(spec2);

        Assert.NotEqual(b1.BeatHashHex, b2.BeatHashHex);
    }

    // ---- 7. Reason echoes Ns and trace id -----------------------------

    [Fact]
    public void Reason_Echoes_Ns_And_Trace_Id()
    {
        Assert.Equal("cinema.fusion.meaning", MeaningBundleProducer.Ns);

        var b = MeaningBundleProducer.Produce(BuildSpec());
        Assert.Contains("cinema.fusion.meaning", b.Reason);
        Assert.Contains(b.TraceId.Value, b.Reason);
    }

    // ---- 8. Bundle round-trips through F1 Seal / VerifyVerdict --------

    [Fact]
    public void Meaning_Bundle_Round_Trips_Through_F1_Signing()
    {
        var meaning = MeaningBundleProducer.Produce(BuildSpec());

        // Build a minimal CinemaFusionBundle whose Meaning slice
        // carries this F2 output; the remaining slices are placeholders
        // (real producers land in F3..F5). Then prove F1 still seals
        // and verifies the composite — confirming F2 honours the F1
        // canonical-JSON contract.
        var bundle = new CinemaFusionBundle(
            TimestampUtc: FixedUtc,
            TraceId: meaning.TraceId,
            Seed: "seed-fusion-1",
            Meaning: meaning,
            Assets: new AssetSlice(
                meaning.TraceId,
                ImmutableArray<string>.Empty,
                ImmutableArray<string>.Empty,
                ResolutionTraceHashHex: "00",
                Reason: "cinema.fusion.bundle.assets.placeholder"),
            Render: new RenderSlice(
                meaning.TraceId,
                Engine: "PLACEHOLDER",
                ScriptSource: "PLACEHOLDER",
                CharacterBlends: ImmutableArray<string>.Empty,
                HdriEnv: "PLACEHOLDER",
                CyclesShotIndices: ImmutableArray<int>.Empty,
                ManifestJsonHex: "00",
                Reason: "cinema.fusion.bundle.render.placeholder"),
            Reflect: new ReflectSlice(
                meaning.TraceId,
                VerdictHashHex: "00",
                CognitiveBundleHashHex: "00",
                CacheKeyHex: "00",
                PrivacyFrozen: false,
                OverallResonance: 0.0,
                Reason: "cinema.fusion.bundle.reflect.placeholder"),
            PrivacyFrozen: false,
            Reason:
                $"cinema.fusion.bundle.run.trace={meaning.TraceId.Value}");

        var verdict = CinemaFusionBundleOps.Seal(bundle, D, N);
        Assert.True(
            CinemaFusionBundleOps.VerifyVerdict(verdict, E, N));
    }

    // ---- 9. Tampering with one upstream pillar invalidates verdict ----

    [Fact]
    public void Tampering_With_Meaning_Hashes_Breaks_Verdict()
    {
        var meaning = MeaningBundleProducer.Produce(BuildSpec());

        var bundle = new CinemaFusionBundle(
            TimestampUtc: FixedUtc,
            TraceId: meaning.TraceId,
            Seed: "seed-fusion-1",
            Meaning: meaning,
            Assets: new AssetSlice(
                meaning.TraceId,
                ImmutableArray<string>.Empty,
                ImmutableArray<string>.Empty,
                "00", "cinema.fusion.bundle.assets.placeholder"),
            Render: new RenderSlice(
                meaning.TraceId,
                "PLACEHOLDER", "PLACEHOLDER",
                ImmutableArray<string>.Empty, "PLACEHOLDER",
                ImmutableArray<int>.Empty, "00",
                "cinema.fusion.bundle.render.placeholder"),
            Reflect: new ReflectSlice(
                meaning.TraceId,
                "00", "00", "00", false, 0.0,
                "cinema.fusion.bundle.reflect.placeholder"),
            PrivacyFrozen: false,
            Reason: "cinema.fusion.bundle.run.placeholder");

        var verdict = CinemaFusionBundleOps.Seal(bundle, D, N);

        var tampered = verdict with
        {
            Bundle = bundle with
            {
                Meaning = meaning with { TensorHashHex = "DEADBEEF" },
            },
        };

        Assert.False(
            CinemaFusionBundleOps.VerifyVerdict(tampered, E, N));
    }
}
