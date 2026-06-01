// Bharat Master P0j — Pillar Music tests · MotifDNA + symbolic music brain.
//
// Pure-static. Ns "cinema.music.motif" + "cinema.music.brain".
// Fixed UTC fixture (charter #10). Sign/verify uses fixture triple
// (D=2753, E=17, N=3233).

using System.Collections.Immutable;
using CinemaOS.Ccg;
using CinemaOS.Field;
using CinemaOS.Music;
using CinemaOS.Symbol;
using CinemaOS.World;

namespace IntegrationTests.CinemaOS;

[Trait("Tier", "C")]
[Trait("Phase", "Master-P0j")]
public sealed class MotifBrainTests
{
    private static readonly DateTimeOffset FixedUtc =
        new(2026, 5, 4, 12, 0, 0, TimeSpan.Zero);

    private const int D = 2753;
    private const int E = 17;
    private const int N = 3233;

    private static EmotionalField BlankField(int cells = 4) =>
        EmotionalFieldSolver.Empty(FixedUtc, cells, decay: 0.0, propagation: 0.0);

    private static EmotionalField Seed(
        EmotionalField f, string cellId, FieldAxis axis, double v)
    {
        var (next, _) = EmotionalFieldSolver.ApplyImpulses(
            f,
            ImmutableArray.Create(
                new FieldImpulse(cellId, axis, v, "cinema.field.test")));
        return next;
    }

    private static CinematicGravityTensor TensorFor(
        EmotionalField f,
        double we = 1.0, double ws = 1.0, double wsp = 1.0, double wm = 1.0) =>
        GravityTensorBuilder.Build(new GravityTensorInput(
            Timestamp: FixedUtc,
            Field: f,
            SymbolTags: ImmutableArray<SymbolTag>.Empty,
            GravityBindings: ImmutableArray<(string, string)>.Empty,
            Gravity: MemoryGravityMap.Empty(),
            WeightEmotional: we,
            WeightSymbolic: ws,
            WeightSpatial: wsp,
            WeightMemory: wm));

    // -------------------- MotifLibrary --------------------

    [Fact]
    public void Default_Palette_Has_One_Motif_Per_FieldAxis()
    {
        var p = MotifLibrary.Default();
        Assert.Equal(8, p.Motifs.Length);
        for (var a = 0; a < 8; a++)
        {
            var axis = (FieldAxis)a;
            var found = false;
            for (var i = 0; i < p.Motifs.Length; i++)
            {
                if (p.Motifs[i].AxisAffinity == axis) { found = true; break; }
            }
            Assert.True(found, $"missing motif for {axis}");
        }
    }

    [Fact]
    public void WithMotif_Reduces_Intervals_Mod_12_And_Clamps_Tempo()
    {
        var (p, _) = MotifLibrary.WithMotif(
            MotifLibrary.Empty("t"),
            new MotifDna(
                "bad", "MAJOR", FieldAxis.Joy,
                ImmutableArray.Create(13, -1, 14),
                ImmutableArray.Create(0, 1),
                BaseTempoBpm: 999.0, BaseDynamics: 5.0));
        Assert.Equal(new[] { 1, 11, 2 }, p.Motifs[0].IntervalsSemitones.ToArray());
        Assert.Equal("major", p.Motifs[0].Tonality);
        Assert.Equal(240.0, p.Motifs[0].BaseTempoBpm);
        Assert.Equal(1.0, p.Motifs[0].BaseDynamics);
    }

    [Fact]
    public void PickForAxis_Returns_Null_For_Empty_Palette()
    {
        Assert.Null(MotifLibrary.PickForAxis(
            MotifLibrary.Empty("t"), FieldAxis.Calm));
    }

    [Fact]
    public void PickForAxis_Prefers_Matching_Axis()
    {
        var p = MotifLibrary.Default();
        var m = MotifLibrary.PickForAxis(p, FieldAxis.Anger);
        Assert.NotNull(m);
        Assert.Equal(FieldAxis.Anger, m!.AxisAffinity);
        Assert.Equal("anger.brass", m.MotifId);
    }

    [Fact]
    public void PickForAxis_Ties_Break_To_Lowest_MotifId()
    {
        var p = MotifLibrary.Empty("t");
        p = MotifLibrary.WithMotif(p, new MotifDna(
            "zeta", "modal", FieldAxis.Hope,
            ImmutableArray.Create(0, 4), ImmutableArray.Create(0),
            BaseTempoBpm: 80, BaseDynamics: 0.5)).Palette;
        p = MotifLibrary.WithMotif(p, new MotifDna(
            "alpha", "modal", FieldAxis.Hope,
            ImmutableArray.Create(0, 4), ImmutableArray.Create(0),
            BaseTempoBpm: 80, BaseDynamics: 0.5)).Palette;
        var m = MotifLibrary.PickForAxis(p, FieldAxis.Hope);
        Assert.Equal("alpha", m!.MotifId);
    }

    [Fact]
    public void PickForAxis_Falls_Back_To_Lowest_MotifId_When_No_Match()
    {
        var p = MotifLibrary.Empty("t");
        p = MotifLibrary.WithMotif(p, new MotifDna(
            "zeta", "modal", FieldAxis.Hope,
            ImmutableArray.Create(0, 4), ImmutableArray.Create(0),
            BaseTempoBpm: 80, BaseDynamics: 0.5)).Palette;
        p = MotifLibrary.WithMotif(p, new MotifDna(
            "alpha", "modal", FieldAxis.Hope,
            ImmutableArray.Create(0, 4), ImmutableArray.Create(0),
            BaseTempoBpm: 80, BaseDynamics: 0.5)).Palette;
        var m = MotifLibrary.PickForAxis(p, FieldAxis.Anger);
        Assert.Equal("alpha", m!.MotifId);
    }

    [Fact]
    public void Library_Canonical_Json_Is_Deterministic_And_Sign_Verifies()
    {
        var p = MotifLibrary.Default();
        var j1 = MotifLibrary.CanonicalJson(p);
        var j2 = MotifLibrary.CanonicalJson(p);
        Assert.Equal(j1, j2);
        var sig = MotifLibrary.SignHex(p, D, N);
        Assert.True(MotifLibrary.VerifyHex(p, sig, E, N));
    }

    [Fact]
    public void Library_Tampered_Palette_Fails_Verify()
    {
        var p = MotifLibrary.Default();
        var sig = MotifLibrary.SignHex(p, D, N);
        var tampered = p with { PaletteId = p.PaletteId + ".tampered" };
        Assert.False(MotifLibrary.VerifyHex(tampered, sig, E, N));
    }

    [Fact]
    public void Library_Reason_Echoes_Namespace()
    {
        var (_, reason) = MotifLibrary.WithMotif(
            MotifLibrary.Empty("t"),
            new MotifDna(
                "x", "minor", FieldAxis.Grief,
                ImmutableArray.Create(0, 3), ImmutableArray.Create(0),
                BaseTempoBpm: 60, BaseDynamics: 0.3));
        Assert.Contains("cinema.music.motif", reason);
    }

    // -------------------- MotifBrain --------------------

    [Fact]
    public void Empty_Palette_Produces_Rest_Proposal()
    {
        var f = BlankField();
        var t = TensorFor(f);
        var proposal = MotifBrain.Propose(
            FixedUtc, f, t, MotifLibrary.Empty("t"));
        Assert.Equal("rest", proposal.InstrumentRole);
        Assert.Equal(string.Empty, proposal.MotifId);
        Assert.Equal(0.0, proposal.TempoBpm);
        Assert.Equal(0.0, proposal.Dynamics);
        Assert.Equal(0.0, proposal.Confidence);
    }

    [Fact]
    public void DominantFieldAxis_Picks_Largest_Summed_Channel()
    {
        var f = Seed(BlankField(), "0000", FieldAxis.Anger, 1.0);
        Assert.Equal(FieldAxis.Anger, MotifBrain.DominantFieldAxis(f));
    }

    [Fact]
    public void DominantFieldAxis_Ties_Break_To_Lowest_Enum_Index()
    {
        // No impulses ⇒ all sums zero ⇒ tie ⇒ lowest enum index (Fear).
        Assert.Equal(FieldAxis.Fear, MotifBrain.DominantFieldAxis(BlankField()));
    }

    [Fact]
    public void Propose_Selects_Motif_Matching_Dominant_Axis()
    {
        var f = Seed(BlankField(), "0000", FieldAxis.Hope, 1.0);
        var t = TensorFor(f);
        var p = MotifBrain.Propose(FixedUtc, f, t, MotifLibrary.Default());
        Assert.Equal(FieldAxis.Hope, p.DominantAxis);
        Assert.Equal("hope.dawn", p.MotifId);
    }

    [Fact]
    public void Higher_Gamma_Raises_Tempo()
    {
        var calm = BlankField();
        var loud = Seed(Seed(Seed(Seed(
            BlankField(),
            "0000", FieldAxis.Joy, 1.0),
            "0001", FieldAxis.Joy, 1.0),
            "0002", FieldAxis.Joy, 1.0),
            "0003", FieldAxis.Joy, 1.0);
        var pCalm = MotifBrain.Propose(
            FixedUtc, calm, TensorFor(calm), MotifLibrary.Default());
        var pLoud = MotifBrain.Propose(
            FixedUtc, loud, TensorFor(loud), MotifLibrary.Default());
        Assert.True(pLoud.TempoBpm > pCalm.TempoBpm);
    }

    [Fact]
    public void Role_Climbs_With_Gmax()
    {
        // Zero spatial weight so a blank field really yields gmax=0.
        var calm = BlankField();
        var pCalm = MotifBrain.Propose(
            FixedUtc, calm, TensorFor(calm, wsp: 0.0), MotifLibrary.Default());
        Assert.Equal("rest", pCalm.InstrumentRole);

        var loud = Seed(Seed(Seed(Seed(
            BlankField(),
            "0000", FieldAxis.Joy, 1.0),
            "0001", FieldAxis.Joy, 1.0),
            "0002", FieldAxis.Joy, 1.0),
            "0003", FieldAxis.Joy, 1.0);
        var pLoud = MotifBrain.Propose(
            FixedUtc, loud, TensorFor(loud, ws: 0.0, wm: 0.0),
            MotifLibrary.Default());
        Assert.Equal("lead", pLoud.InstrumentRole);
    }

    [Fact]
    public void Tempo_Is_Clamped_To_Allowed_Range()
    {
        var f = Seed(Seed(Seed(Seed(
            BlankField(),
            "0000", FieldAxis.Joy, 1.0),
            "0001", FieldAxis.Joy, 1.0),
            "0002", FieldAxis.Joy, 1.0),
            "0003", FieldAxis.Joy, 1.0);
        var p = MotifBrain.Propose(
            FixedUtc, f, TensorFor(f), MotifLibrary.Default());
        Assert.InRange(p.TempoBpm, MotifBrain.MinTempoBpm, MotifBrain.MaxTempoBpm);
        Assert.InRange(p.Dynamics, 0.0, 1.0);
        Assert.InRange(p.Density, 0.0, 1.0);
        Assert.InRange(p.Confidence, 0.0, 1.0);
    }

    [Fact]
    public void Transposition_Is_DominantAxis_Mod_Seven()
    {
        var f = Seed(BlankField(), "0000", FieldAxis.Calm, 1.0); // index 7
        var p = MotifBrain.Propose(
            FixedUtc, f, TensorFor(f), MotifLibrary.Default());
        Assert.Equal(0, p.TranspositionSemitones); // 7 mod 7
    }

    [Fact]
    public void Reason_Echoes_Brain_Namespace()
    {
        var f = Seed(BlankField(), "0000", FieldAxis.Joy, 1.0);
        var p = MotifBrain.Propose(
            FixedUtc, f, TensorFor(f), MotifLibrary.Default());
        Assert.Contains("cinema.music.brain", p.Reason);
    }

    [Fact]
    public void Proposal_Canonical_Json_Is_Deterministic_And_Sign_Verifies()
    {
        var f = Seed(BlankField(), "0000", FieldAxis.Wonder, 0.8);
        var p = MotifBrain.Propose(
            FixedUtc, f, TensorFor(f), MotifLibrary.Default());
        var j1 = MotifBrain.CanonicalJson(p);
        var j2 = MotifBrain.CanonicalJson(p);
        Assert.Equal(j1, j2);
        var sig = MotifBrain.SignHex(p, D, N);
        Assert.True(MotifBrain.VerifyHex(p, sig, E, N));
    }

    [Fact]
    public void Proposal_Tampered_Fails_Verify()
    {
        var f = Seed(BlankField(), "0000", FieldAxis.Wonder, 0.8);
        var p = MotifBrain.Propose(
            FixedUtc, f, TensorFor(f), MotifLibrary.Default());
        var sig = MotifBrain.SignHex(p, D, N);
        var tampered = p with { TempoBpm = p.TempoBpm + 10.0 };
        Assert.False(MotifBrain.VerifyHex(tampered, sig, E, N));
    }

    [Fact]
    public void Determinism_Same_Inputs_Yield_Equal_Hashes()
    {
        var f1 = Seed(BlankField(), "0000", FieldAxis.Tension, 0.7);
        var f2 = Seed(BlankField(), "0000", FieldAxis.Tension, 0.7);
        var p1 = MotifBrain.Propose(
            FixedUtc, f1, TensorFor(f1), MotifLibrary.Default());
        var p2 = MotifBrain.Propose(
            FixedUtc, f2, TensorFor(f2), MotifLibrary.Default());
        Assert.Equal(
            MotifBrain.Blake2bHex(p1),
            MotifBrain.Blake2bHex(p2));
    }

    [Fact]
    public void GammaStats_Empty_Tensor_Returns_Zero()
    {
        var t = new CinematicGravityTensor(
            TimestampUtc: FixedUtc,
            Cells: ImmutableArray<GravityCell>.Empty,
            WeightEmotional: 0.25, WeightSymbolic: 0.25,
            WeightSpatial: 0.25, WeightMemory: 0.25);
        var (gmax, gmean) = MotifBrain.GammaStats(t);
        Assert.Equal(0.0, gmax);
        Assert.Equal(0.0, gmean);
    }
}
