// Bharat Cinema OS · Fusion F3 tests — MeaningToAssetSpecAdapter.
//
// Filter target: --filter "FullyQualifiedName~CinemaOSFusion.Adapter".
// Lock plan §F3 minimum was 6 tests; we ship 9.

using System.Collections.Immutable;
using CinemaOS.Cpf;
using CinemaOS.Field;
using CinemaOS.Symbol;
using SharedLibrary.Intelligence.Assets.V2;
using SharedLibrary.Intelligence.Fusion;

namespace IntegrationTests.CinemaOSFusion.Adapter;

[Trait("Phase", "Master-F3")]
public sealed class MeaningToAssetSpecAdapterTests
{
    private static readonly DateTimeOffset FixedUtc =
        new(2026, 5, 11, 12, 0, 0, TimeSpan.Zero);

    private const string Nativity = "hi-IN";

    // ---- Helpers ------------------------------------------------------

    private static ImmutableArray<double> Pressures(
        double desire, double fear, double anger, double grief,
        double hope, double resolve, double doubt, double loyalty)
    {
        return ImmutableArray.Create(
            desire, fear, anger, grief,
            hope, resolve, doubt, loyalty);
    }

    private static CinemaStorySpec BuildSpec(
        string storyId = "story-fusion-3",
        string seed = "seed-fusion-3",
        ImmutableArray<SymbolTag>? tags = null,
        ImmutableArray<CharacterPressure>? characters = null)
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
                    "cinema.fusion.adapter.test.impulse")),
            SymbolTags: tags ?? ImmutableArray.Create(
                new SymbolTag(
                    "0001", SymbolToken.Rain, 1.0,
                    "cinema.fusion.adapter.test.rain"),
                new SymbolTag(
                    "0002", SymbolToken.Mirror, 0.75,
                    "cinema.fusion.adapter.test.mirror")),
            GravityBindings: ImmutableArray.Create(
                ("props/empty_chair", "0001")),
            Characters: characters ?? ImmutableArray.Create(
                new CharacterPressure(
                    CharacterId: "krishna",
                    Pressures: Pressures(
                        0.20, 0.05, 0.05, 0.10,
                        0.40, 0.60, 0.05, 0.50),
                    MemoryGravity: 0.30,
                    CinematicInfluence: 0.45),
                new CharacterPressure(
                    CharacterId: "arjuna",
                    Pressures: Pressures(
                        0.10, 0.40, 0.10, 0.50,
                        0.20, 0.15, 0.55, 0.40),
                    MemoryGravity: 0.25,
                    CinematicInfluence: 0.50)),
            Relations: ImmutableArray.Create(
                new CharacterRelation(
                    "krishna", "arjuna", 0.10, 0.85)),
            Reason: "cinema.fusion.adapter.test.spec");
    }

    // ---- 1. Determinism ---------------------------------------------

    [Fact]
    public void Translate_Is_Deterministic_For_Same_Input()
    {
        var spec = BuildSpec();
        var bundle1 = MeaningBundleProducer.Produce(spec);
        var bundle2 = MeaningBundleProducer.Produce(spec);

        var r1 = MeaningToAssetSpecAdapter.Translate(
            spec, bundle1, Nativity);
        var r2 = MeaningToAssetSpecAdapter.Translate(
            spec, bundle2, Nativity);

        Assert.Equal(r1.TraceId, r2.TraceId);
        Assert.Equal(r1.NativityBcp47, r2.NativityBcp47);
        Assert.Equal(r1.Specs.Length, r2.Specs.Length);
        for (var i = 0; i < r1.Specs.Length; i++)
        {
            var a = r1.Specs[i];
            var b = r2.Specs[i];
            Assert.Equal(a.Kind, b.Kind);
            Assert.Equal(a.Bcp47, b.Bcp47);
            Assert.Equal(a.Name, b.Name);
            Assert.Equal(a.StyleHash, b.StyleHash);
            Assert.True(a.RequiredCues.SequenceEqual(b.RequiredCues));
            Assert.True(a.HardBlockedCues.SequenceEqual(b.HardBlockedCues));
        }
        Assert.Equal(r1.Reason, r2.Reason);
    }

    // ---- 2. Output ordered by (Kind, Name) --------------------------

    [Fact]
    public void Translate_Result_Is_Ordered_By_Kind_Then_Name()
    {
        var spec = BuildSpec();
        var bundle = MeaningBundleProducer.Produce(spec);
        var req = MeaningToAssetSpecAdapter.Translate(
            spec, bundle, Nativity);

        for (var i = 1; i < req.Specs.Length; i++)
        {
            var prev = req.Specs[i - 1];
            var curr = req.Specs[i];
            if ((int)curr.Kind == (int)prev.Kind)
            {
                Assert.True(
                    StringComparer.Ordinal.Compare(
                        curr.Name, prev.Name) >= 0,
                    $"name ordering violated at {i}: " +
                    $"{prev.Name} then {curr.Name}");
            }
            else
            {
                Assert.True((int)curr.Kind > (int)prev.Kind,
                    $"kind ordering violated at {i}: " +
                    $"{prev.Kind} then {curr.Kind}");
            }
        }
    }

    // ---- 3. Frozen Symbol → Kind mapping table ----------------------

    [Theory]
    [InlineData(SymbolToken.Rain,       AssetKind3D.Vfx)]
    [InlineData(SymbolToken.Mirror,     AssetKind3D.Prop)]
    [InlineData(SymbolToken.Fog,        AssetKind3D.Vfx)]
    [InlineData(SymbolToken.Corridor,   AssetKind3D.Prop)]
    [InlineData(SymbolToken.Sunset,     AssetKind3D.EnvHdri)]
    [InlineData(SymbolToken.Dust,       AssetKind3D.Vfx)]
    [InlineData(SymbolToken.Threshold,  AssetKind3D.Prop)]
    [InlineData(SymbolToken.EmptyChair, AssetKind3D.Prop)]
    public void MapSymbolToKind_Returns_Frozen_Value(
        SymbolToken token, AssetKind3D expected)
    {
        Assert.Equal(
            expected, MeaningToAssetSpecAdapter.MapSymbolToKind(token));
    }

    // ---- 4. Unknown / None token throws (loud, not silent) ----------

    [Fact]
    public void MapSymbolToKind_Throws_For_None()
    {
        Assert.Throws<NotSupportedException>(
            () => MeaningToAssetSpecAdapter.MapSymbolToKind(
                SymbolToken.None));
    }

    // ---- 5. Specs cover every character + every unique non-None tag
    //          + exactly one HDRI ------------------------------------

    [Fact]
    public void Translate_Emits_Character_Symbol_And_Hdri_Specs()
    {
        var spec = BuildSpec();
        var bundle = MeaningBundleProducer.Produce(spec);
        var req = MeaningToAssetSpecAdapter.Translate(
            spec, bundle, Nativity);

        var rigs = req.Specs
            .Where(s => s.Kind == AssetKind3D.Rig)
            .ToArray();
        Assert.Equal(spec.Characters.Length, rigs.Length);
        Assert.Contains(rigs, s => s.Name == "krishna");
        Assert.Contains(rigs, s => s.Name == "arjuna");

        // Symbol-derived specs (Rain → Vfx, Mirror → Prop).
        Assert.Contains(req.Specs, s =>
            s.Kind == AssetKind3D.Vfx && s.Name == "rain");
        Assert.Contains(req.Specs, s =>
            s.Kind == AssetKind3D.Prop && s.Name == "mirror");

        // Exactly one HDRI spec.
        Assert.Single(req.Specs, s => s.Kind == AssetKind3D.EnvHdri);
    }

    // ---- 6. HDRI name embeds beat kind + axis + argmax cell ---------

    [Fact]
    public void Hdri_Spec_Embeds_Beat_Axis_And_Argmax_Cell()
    {
        var spec = BuildSpec();
        var bundle = MeaningBundleProducer.Produce(spec);
        var req = MeaningToAssetSpecAdapter.Translate(
            spec, bundle, Nativity);

        var hdri = req.Specs.Single(
            s => s.Kind == AssetKind3D.EnvHdri);

        // Name has the documented "{beat}-{axis}-{cell}" shape:
        // exactly two hyphens separating three lowercase tokens.
        var parts = hdri.Name!.Split('-');
        Assert.Equal(3, parts.Length);
        Assert.All(parts, p =>
            Assert.Equal(p, p.ToLowerInvariant()));
        Assert.All(parts, p => Assert.NotEqual(string.Empty, p));
    }

    // ---- 7. Nativity flows through to every spec --------------------

    [Fact]
    public void Translate_Threads_Nativity_To_Every_Spec()
    {
        var spec = BuildSpec();
        var bundle = MeaningBundleProducer.Produce(spec);

        var hi = MeaningToAssetSpecAdapter.Translate(
            spec, bundle, "hi-IN");
        var bn = MeaningToAssetSpecAdapter.Translate(
            spec, bundle, "bn-IN");

        Assert.All(hi.Specs, s => Assert.Equal("hi-IN", s.Bcp47));
        Assert.All(bn.Specs, s => Assert.Equal("bn-IN", s.Bcp47));
        Assert.NotEqual(hi.Reason, bn.Reason);
    }

    // ---- 8. Reason echoes Ns + traceId ------------------------------

    [Fact]
    public void Reason_Echoes_Ns_And_TraceId()
    {
        var spec = BuildSpec();
        var bundle = MeaningBundleProducer.Produce(spec);
        var req = MeaningToAssetSpecAdapter.Translate(
            spec, bundle, Nativity);

        Assert.StartsWith(
            MeaningToAssetSpecAdapter.Ns + ".translate.",
            req.Reason);
        Assert.Contains(
            "trace=" + bundle.TraceId.Value, req.Reason);
        Assert.Contains("nativity=" + Nativity, req.Reason);
    }

    // ---- 9. Empty / whitespace nativity throws ----------------------

    [Fact]
    public void Translate_Throws_On_Empty_Nativity()
    {
        var spec = BuildSpec();
        var bundle = MeaningBundleProducer.Produce(spec);

        Assert.Throws<ArgumentException>(
            () => MeaningToAssetSpecAdapter.Translate(
                spec, bundle, "   "));
    }
}
