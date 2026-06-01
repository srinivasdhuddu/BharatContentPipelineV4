// Bharat Master P0h — Pillar CCG tests · Gravity Tensor + Attention Camera.
//
// Pure-static. Ns "cinema.ccg.attention". Fixed UTC fixture (charter #10).
// Sign/verify uses fixture triple (D=2753, E=17, N=3233).

using System.Collections.Immutable;
using System.Numerics;
using CinemaOS.Ccg;
using CinemaOS.Field;
using CinemaOS.Symbol;
using CinemaOS.World;

namespace IntegrationTests.CinemaOS;

[Trait("Tier", "C")]
[Trait("Phase", "Master-P0h")]
public sealed class AttentionTensorTests
{
    private static readonly DateTimeOffset FixedUtc =
        new(2026, 5, 4, 12, 0, 0, TimeSpan.Zero);

    private const int D = 2753;
    private const int E = 17;
    private const int N = 3233;

    private static EmotionalField BlankField(int cells = 4) =>
        EmotionalFieldSolver.Empty(FixedUtc, cells, decay: 0.0, propagation: 0.0);

    private static EmotionalField Seed(EmotionalField f, string cellId, FieldAxis axis, double v)
    {
        var (next, _) = EmotionalFieldSolver.ApplyImpulses(
            f,
            ImmutableArray.Create(
                new FieldImpulse(cellId, axis, v, "cinema.field.test")));
        return next;
    }

    private static GravityTensorInput Inputs(
        EmotionalField field,
        ImmutableArray<SymbolTag>? tags = null,
        ImmutableArray<(string, string)>? bindings = null,
        MemoryGravityField? gravity = null,
        double we = 1.0, double ws = 1.0, double wsp = 1.0, double wm = 1.0)
    {
        return new GravityTensorInput(
            Timestamp: FixedUtc,
            Field: field,
            SymbolTags: tags ?? ImmutableArray<SymbolTag>.Empty,
            GravityBindings: bindings ?? ImmutableArray<(string, string)>.Empty,
            Gravity: gravity ?? MemoryGravityMap.Empty(),
            WeightEmotional: we,
            WeightSymbolic: ws,
            WeightSpatial: wsp,
            WeightMemory: wm);
    }

    // -------------------- GravityTensorBuilder --------------------

    [Fact]
    public void Build_Produces_One_Cell_Per_Field_Cell()
    {
        var t = GravityTensorBuilder.Build(Inputs(BlankField(5)));
        Assert.Equal(5, t.Cells.Length);
        for (var i = 0; i < t.Cells.Length; i++)
        {
            Assert.InRange(t.Cells[i].Gamma, 0.0, 1.0);
        }
    }

    [Fact]
    public void Weights_Are_Renormalised_To_Sum_To_One()
    {
        var t = GravityTensorBuilder.Build(
            Inputs(BlankField(), we: 2, ws: 2, wsp: 2, wm: 2));
        var s = t.WeightEmotional + t.WeightSymbolic +
                t.WeightSpatial + t.WeightMemory;
        Assert.Equal(1.0, s, 10);
        Assert.Equal(0.25, t.WeightEmotional, 10);
    }

    [Fact]
    public void All_Zero_Weights_Default_To_Uniform_Quarter()
    {
        var t = GravityTensorBuilder.Build(
            Inputs(BlankField(), we: 0, ws: 0, wsp: 0, wm: 0));
        Assert.Equal(0.25, t.WeightEmotional, 10);
        Assert.Equal(0.25, t.WeightSymbolic, 10);
        Assert.Equal(0.25, t.WeightSpatial, 10);
        Assert.Equal(0.25, t.WeightMemory, 10);
    }

    [Fact]
    public void Convergence_Zero_For_Empty_Channels()
    {
        var c = ImmutableArray.Create<double>(0, 0, 0, 0, 0, 0, 0, 0);
        Assert.Equal(0.0, GravityTensorBuilder.EmotionalConvergence(c));
    }

    [Fact]
    public void Convergence_One_For_Single_Saturated_Channel()
    {
        var c = ImmutableArray.Create<double>(0, 0, 0, 1, 0, 0, 0, 0);
        Assert.Equal(1.0, GravityTensorBuilder.EmotionalConvergence(c), 10);
    }

    [Fact]
    public void Convergence_Below_One_When_Spread_Across_Channels()
    {
        var c = ImmutableArray.Create<double>(0.5, 0.5, 0, 0, 0, 0, 0, 0);
        var v = GravityTensorBuilder.EmotionalConvergence(c);
        Assert.True(v > 0 && v < 1, $"expected (0,1), got {v}");
    }

    [Fact]
    public void Spatial_Harmony_One_When_Uniform()
    {
        var f = BlankField(3);
        Assert.Equal(1.0, GravityTensorBuilder.SpatialHarmony(f, 0), 10);
    }

    [Fact]
    public void Spatial_Harmony_Drops_When_Neighbour_Is_Loud()
    {
        var f = Seed(BlankField(3), "0001", FieldAxis.Fear, 1.0);
        // Cell 0001 stands alone — harmony at 0001 should be < 1.
        var h = GravityTensorBuilder.SpatialHarmony(f, 1);
        Assert.True(h < 1.0, $"expected < 1, got {h}");
    }

    [Fact]
    public void Symbolic_Component_Lifts_Gamma_On_Tagged_Cell()
    {
        var f = BlankField(3);
        var tags = ImmutableArray.Create(
            new SymbolTag("0001", SymbolToken.Rain, 1.0, "cinema.symbol.test"));
        // Weights: only symbolic, kill everything else.
        var t = GravityTensorBuilder.Build(
            Inputs(f, tags: tags, we: 0, ws: 1, wsp: 0, wm: 0));
        Assert.True(
            t.Cells[1].Gamma > t.Cells[0].Gamma,
            $"tagged cell Gamma {t.Cells[1].Gamma} should beat untagged {t.Cells[0].Gamma}");
    }

    [Fact]
    public void Memory_Component_Lifts_Gamma_On_Bound_Cell()
    {
        var f = Seed(BlankField(3), "0002", FieldAxis.Grief, 0.8);
        var (g, _) = MemoryGravityMap.Deposit(
            MemoryGravityMap.Empty(), "props/empty_chair",
            f, "0002", contribution: 1.0, sceneId: "S01");
        var bindings = ImmutableArray.Create(("props/empty_chair", "0002"));
        // Weights: only memory.
        var t = GravityTensorBuilder.Build(
            Inputs(f, bindings: bindings, gravity: g,
                we: 0, ws: 0, wsp: 0, wm: 1));
        Assert.True(t.Cells[2].Gamma > 0);
        Assert.True(t.Cells[2].MemoryDensity > 0);
    }

    [Fact]
    public void Build_Is_Deterministic_Byte_Equal_Across_Calls()
    {
        var f = Seed(BlankField(4), "0001", FieldAxis.Wonder, 0.7);
        var a = GravityTensorBuilder.Build(Inputs(f));
        var b = GravityTensorBuilder.Build(Inputs(f));
        Assert.Equal(GravityTensorBuilder.CanonicalJson(a),
                     GravityTensorBuilder.CanonicalJson(b));
        Assert.Equal(GravityTensorBuilder.Blake2bHex(a),
                     GravityTensorBuilder.Blake2bHex(b));
    }

    [Fact]
    public void Tensor_Sign_Verify_Roundtrip()
    {
        var t = GravityTensorBuilder.Build(
            Inputs(Seed(BlankField(), "0001", FieldAxis.Fear, 0.6)));
        var sig = GravityTensorBuilder.SignHex(t, new BigInteger(D), new BigInteger(N));
        Assert.True(GravityTensorBuilder.VerifyHex(
            t, sig, new BigInteger(E), new BigInteger(N)));
    }

    [Fact]
    public void Tensor_Verify_Rejects_Tampered_Tensor()
    {
        var t = GravityTensorBuilder.Build(
            Inputs(Seed(BlankField(), "0001", FieldAxis.Fear, 0.6)));
        var sig = GravityTensorBuilder.SignHex(t, new BigInteger(D), new BigInteger(N));
        var tampered = t with { WeightEmotional = t.WeightEmotional + 0.01 };
        Assert.False(GravityTensorBuilder.VerifyHex(
            tampered, sig, new BigInteger(E), new BigInteger(N)));
    }

    // -------------------- AttentionCamera --------------------

    [Fact]
    public void Resolve_Empty_Tensor_Returns_Empty_Directive()
    {
        var empty = new CinematicGravityTensor(
            FixedUtc, ImmutableArray<GravityCell>.Empty, 0.25, 0.25, 0.25, 0.25);
        var d = AttentionCamera.Resolve(
            empty, ImmutableArray<(string, string)>.Empty);
        Assert.Equal(string.Empty, d.FocusCellId);
        Assert.Null(d.FocusTargetPath);
        Assert.Equal(0.0, d.FocusGamma);
        Assert.Equal(AttentionCamera.MinDwellSeconds, d.DwellSeconds);
        Assert.StartsWith("cinema.ccg.attention", d.Reason);
    }

    [Fact]
    public void Resolve_Picks_Argmax_Gamma_Cell()
    {
        // Build a tensor where cell 0002 has the dominant emotion.
        var f = Seed(BlankField(4), "0002", FieldAxis.Wonder, 1.0);
        var t = GravityTensorBuilder.Build(Inputs(f));
        var d = AttentionCamera.Resolve(t, ImmutableArray<(string, string)>.Empty);
        Assert.Equal("0002", d.FocusCellId);
        Assert.True(d.FocusGamma > 0);
    }

    [Fact]
    public void Resolve_Tie_Breaks_On_Lowest_CellId()
    {
        // All cells identical → argmax is "0000".
        var t = GravityTensorBuilder.Build(Inputs(BlankField(3)));
        var d = AttentionCamera.Resolve(t, ImmutableArray<(string, string)>.Empty);
        Assert.Equal("0000", d.FocusCellId);
    }

    [Fact]
    public void Resolve_Resolves_Target_Path_When_Bound()
    {
        var f = Seed(BlankField(3), "0001", FieldAxis.Grief, 1.0);
        var t = GravityTensorBuilder.Build(Inputs(f));
        var bindings = ImmutableArray.Create(
            ("props/empty_chair", "0001"),
            ("room/corridor", "0002"));
        var d = AttentionCamera.Resolve(t, bindings);
        Assert.Equal("0001", d.FocusCellId);
        Assert.Equal("props/empty_chair", d.FocusTargetPath);
    }

    [Fact]
    public void Resolve_Dwell_Scales_With_Gamma()
    {
        var lowF = BlankField(2);
        var highF = Seed(BlankField(2), "0000", FieldAxis.Wonder, 1.0);
        var lowD = AttentionCamera.Resolve(
            GravityTensorBuilder.Build(Inputs(lowF)),
            ImmutableArray<(string, string)>.Empty);
        var highD = AttentionCamera.Resolve(
            GravityTensorBuilder.Build(Inputs(highF)),
            ImmutableArray<(string, string)>.Empty);
        Assert.True(highD.DwellSeconds >= lowD.DwellSeconds);
        Assert.InRange(highD.DwellSeconds,
            AttentionCamera.MinDwellSeconds, AttentionCamera.MaxDwellSeconds);
    }

    [Fact]
    public void Resolve_Reason_Echoes_Ns()
    {
        var t = GravityTensorBuilder.Build(Inputs(BlankField(2)));
        var d = AttentionCamera.Resolve(t, ImmutableArray<(string, string)>.Empty);
        Assert.StartsWith("cinema.ccg.attention.resolve.", d.Reason);
        Assert.Contains("gamma=", d.Reason);
        Assert.Contains("dwell=", d.Reason);
    }

    [Fact]
    public void Resolve_Is_Deterministic_Across_Runs()
    {
        var f = Seed(BlankField(4), "0002", FieldAxis.Tension, 0.7);
        var t = GravityTensorBuilder.Build(Inputs(f));
        var a = AttentionCamera.Resolve(t, ImmutableArray<(string, string)>.Empty);
        var b = AttentionCamera.Resolve(t, ImmutableArray<(string, string)>.Empty);
        Assert.Equal(a, b);
    }
}
