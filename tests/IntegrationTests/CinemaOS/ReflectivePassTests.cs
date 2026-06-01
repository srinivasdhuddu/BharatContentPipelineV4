// Bharat Master P0k — Pillar Reflect tests · ReflectivePass + AudienceTwin.
//
// Pure-static. Ns "cinema.reflect.pass" + "cinema.reflect.twin".
// Fixed UTC fixture (charter #10). Sign/verify uses fixture triple
// (D=2753, E=17, N=3233). Five CIL constraints exercised explicitly.

using System.Collections.Immutable;
using CinemaOS.Ccg;
using CinemaOS.Field;
using CinemaOS.Reflect;
using CinemaOS.Symbol;
using CinemaOS.World;

namespace IntegrationTests.CinemaOS;

[Trait("Tier", "C")]
[Trait("Phase", "Master-P0k")]
public sealed class ReflectivePassTests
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

    private static CinematicGravityTensor TensorFor(EmotionalField f) =>
        GravityTensorBuilder.Build(new GravityTensorInput(
            Timestamp: FixedUtc,
            Field: f,
            SymbolTags: ImmutableArray<SymbolTag>.Empty,
            GravityBindings: ImmutableArray<(string, string)>.Empty,
            Gravity: MemoryGravityMap.Empty(),
            WeightEmotional: 1.0,
            WeightSymbolic: 1.0,
            WeightSpatial: 1.0,
            WeightMemory: 1.0));

    private static ReflectInput InputFor(
        EmotionalField prev,
        EmotionalField curr,
        string prevBeat = "tension",
        string currBeat = "confrontation",
        ImmutableArray<string> prevTokens = default,
        ImmutableArray<string> currTokens = default,
        double epsilon = 1.0,
        string seed = "seed-001",
        string weights = "weights-v1")
    {
        return new ReflectInput(
            TimestampUtc: FixedUtc,
            PreviousField: prev,
            CurrentField: curr,
            PreviousTensor: TensorFor(prev),
            CurrentTensor: TensorFor(curr),
            PreviousBeatKind: prevBeat,
            CurrentBeatKind: currBeat,
            PreviousSymbolTokens: prevTokens.IsDefault
                ? ImmutableArray<string>.Empty : prevTokens,
            CurrentSymbolTokens: currTokens.IsDefault
                ? ImmutableArray<string>.Empty : currTokens,
            Seed: seed,
            ModelVersionWeightsHash: weights,
            PrivacyBudgetEpsilon: epsilon);
    }

    // -------------------- AudienceTwin --------------------

    [Fact]
    public void Twin_Empty_Field_Is_All_Zero()
    {
        var f = EmotionalFieldSolver.Empty(
            FixedUtc, 0, decay: 0.0, propagation: 0.0);
        var p = AudienceTwin.Project(f);
        Assert.Equal(0.0, p.Valence);
        Assert.Equal(0.0, p.Arousal);
        Assert.Equal(0.0, p.PredictedResonance);
        Assert.Contains("cinema.reflect.twin", p.Reason);
    }

    [Fact]
    public void Twin_Positive_Field_Has_Positive_Valence()
    {
        var f = Seed(Seed(BlankField(), "0000", FieldAxis.Joy, 1.0),
                          "0001", FieldAxis.Hope, 1.0);
        var p = AudienceTwin.Project(f);
        Assert.True(p.Valence > 0.0, $"valence={p.Valence}");
        Assert.InRange(p.Valence, -1.0, 1.0);
    }

    [Fact]
    public void Twin_Negative_Field_Has_Negative_Valence()
    {
        var f = Seed(Seed(BlankField(), "0000", FieldAxis.Grief, 1.0),
                          "0001", FieldAxis.Fear, 1.0);
        var p = AudienceTwin.Project(f);
        Assert.True(p.Valence < 0.0, $"valence={p.Valence}");
        Assert.InRange(p.Valence, -1.0, 1.0);
    }

    [Fact]
    public void Twin_Arousal_Is_In_Unit_Interval()
    {
        var f = Seed(Seed(Seed(Seed(
            BlankField(),
            "0000", FieldAxis.Anger, 1.0),
            "0001", FieldAxis.Anger, 1.0),
            "0002", FieldAxis.Anger, 1.0),
            "0003", FieldAxis.Anger, 1.0);
        var p = AudienceTwin.Project(f);
        Assert.InRange(p.Arousal, 0.0, 1.0);
        Assert.InRange(p.PredictedResonance, 0.0, 1.0);
    }

    [Fact]
    public void Twin_Resonance_Equals_Abs_Valence_Times_Arousal()
    {
        var f = Seed(BlankField(), "0000", FieldAxis.Joy, 0.8);
        var p = AudienceTwin.Project(f);
        var expected = Math.Min(1.0, Math.Abs(p.Valence) * p.Arousal);
        Assert.Equal(expected, p.PredictedResonance, precision: 9);
    }

    // -------------------- Continuity --------------------

    [Fact]
    public void Continuity_Identical_Fields_Is_One()
    {
        var f = Seed(BlankField(), "0000", FieldAxis.Hope, 0.5);
        Assert.Equal(1.0, ReflectivePass.ContinuityScore(f, f));
    }

    [Fact]
    public void Continuity_Drops_When_Field_Jumps()
    {
        var prev = BlankField();
        var curr = Seed(Seed(Seed(Seed(BlankField(),
            "0000", FieldAxis.Anger, 1.0),
            "0001", FieldAxis.Anger, 1.0),
            "0002", FieldAxis.Anger, 1.0),
            "0003", FieldAxis.Anger, 1.0);
        var s = ReflectivePass.ContinuityScore(prev, curr);
        Assert.InRange(s, 0.0, 1.0);
        Assert.True(s < ReflectivePass.ContinuityScore(prev, prev),
            $"jump score {s} must be lower than identity");
    }

    [Fact]
    public void Continuity_Empty_Returns_One()
    {
        var empty = EmotionalFieldSolver.Empty(
            FixedUtc, 0, decay: 0.0, propagation: 0.0);
        Assert.Equal(1.0, ReflectivePass.ContinuityScore(empty, empty));
    }

    // -------------------- Coherence --------------------

    [Fact]
    public void Coherence_Both_Empty_Is_One()
    {
        Assert.Equal(1.0, ReflectivePass.CoherenceScore(
            ImmutableArray<string>.Empty, ImmutableArray<string>.Empty));
    }

    [Fact]
    public void Coherence_Identical_Sets_Is_One()
    {
        var a = ImmutableArray.Create("river", "dawn");
        Assert.Equal(1.0, ReflectivePass.CoherenceScore(a, a));
    }

    [Fact]
    public void Coherence_Disjoint_Sets_Is_Zero()
    {
        var a = ImmutableArray.Create("river");
        var b = ImmutableArray.Create("brass");
        Assert.Equal(0.0, ReflectivePass.CoherenceScore(a, b));
    }

    [Fact]
    public void Coherence_Half_Overlap_Is_Half_Of_Three()
    {
        var a = ImmutableArray.Create("river", "dawn");
        var b = ImmutableArray.Create("river", "brass");
        // |∩|=1, |∪|=3 → 1/3
        Assert.Equal(1.0 / 3.0, ReflectivePass.CoherenceScore(a, b), precision: 9);
    }

    // -------------------- Pacing --------------------

    [Fact]
    public void Pacing_Identical_Tensors_Is_One()
    {
        var t = TensorFor(BlankField());
        Assert.Equal(1.0, ReflectivePass.PacingScore(t, t));
    }

    [Fact]
    public void Pacing_Drops_When_Gamma_Jumps()
    {
        var calm = TensorFor(BlankField());
        var loud = TensorFor(Seed(Seed(Seed(Seed(BlankField(),
            "0000", FieldAxis.Anger, 1.0),
            "0001", FieldAxis.Anger, 1.0),
            "0002", FieldAxis.Anger, 1.0),
            "0003", FieldAxis.Anger, 1.0));
        var s = ReflectivePass.PacingScore(calm, loud);
        Assert.InRange(s, 0.0, 1.0);
        Assert.True(s < 1.0, $"score should drop; got {s}");
    }

    // -------------------- TensionPayoff --------------------

    [Fact]
    public void Payoff_Confrontation_To_Stillness_Is_Top()
    {
        Assert.Equal(1.0,
            ReflectivePass.TensionPayoffScore("confrontation", "stillness"));
    }

    [Fact]
    public void Payoff_Tension_To_Confrontation_Is_High()
    {
        Assert.Equal(0.9,
            ReflectivePass.TensionPayoffScore("tension", "confrontation"));
    }

    [Fact]
    public void Payoff_Confrontation_To_Tension_Is_Low()
    {
        Assert.Equal(0.3,
            ReflectivePass.TensionPayoffScore("confrontation", "tension"));
    }

    [Fact]
    public void Payoff_Same_Kind_Is_Neutral()
    {
        Assert.Equal(0.5,
            ReflectivePass.TensionPayoffScore("tension", "tension"));
    }

    [Fact]
    public void Payoff_Unknown_Or_Empty_Is_Neutral()
    {
        Assert.Equal(0.5, ReflectivePass.TensionPayoffScore("", "tension"));
        Assert.Equal(0.5, ReflectivePass.TensionPayoffScore("tension", ""));
        Assert.Equal(0.5,
            ReflectivePass.TensionPayoffScore("nonsense", "tension"));
    }

    // -------------------- Evaluate (privacy frozen path) --------------------

    [Fact]
    public void Evaluate_Frozen_Budget_Returns_NaN_Scores()
    {
        var f = Seed(BlankField(), "0000", FieldAxis.Joy, 0.5);
        var v = ReflectivePass.Evaluate(
            InputFor(f, f, epsilon: 0.0));
        Assert.True(v.PrivacyFrozen);
        Assert.True(double.IsNaN(v.OverallResonance));
        Assert.Equal(4, v.Scores.Length);
        for (var i = 0; i < v.Scores.Length; i++)
        {
            Assert.True(double.IsNaN(v.Scores[i].Score));
            Assert.True(double.IsNaN(v.Scores[i].Counterfactual));
            Assert.Contains("frozen", v.Scores[i].Reason);
        }
        Assert.Contains("cinema.reflect.pass.evaluate.frozen", v.Reason);
    }

    [Fact]
    public void Evaluate_Frozen_Still_Computes_Twin_And_BundleHash()
    {
        var f = Seed(BlankField(), "0000", FieldAxis.Joy, 0.5);
        var v = ReflectivePass.Evaluate(InputFor(f, f, epsilon: -1.0));
        Assert.True(v.PrivacyFrozen);
        Assert.NotEmpty(v.CognitiveBundleHashHex);
        Assert.NotEmpty(v.CacheKeyHex);
        Assert.False(double.IsNaN(v.AudienceTwin.Valence));
    }

    [Fact]
    public void Evaluate_NaN_Budget_Is_Frozen()
    {
        var f = BlankField();
        var v = ReflectivePass.Evaluate(InputFor(f, f, epsilon: double.NaN));
        Assert.True(v.PrivacyFrozen);
    }

    // -------------------- Evaluate (normal path) --------------------

    [Fact]
    public void Evaluate_Returns_Four_Scores_In_Stable_Order()
    {
        var f = Seed(BlankField(), "0000", FieldAxis.Joy, 0.5);
        var v = ReflectivePass.Evaluate(InputFor(f, f));
        Assert.False(v.PrivacyFrozen);
        Assert.Equal(4, v.Scores.Length);
        Assert.Equal(ReflectAxis.EmotionalContinuity, v.Scores[0].Axis);
        Assert.Equal(ReflectAxis.SymbolicCoherence, v.Scores[1].Axis);
        Assert.Equal(ReflectAxis.PacingFlow, v.Scores[2].Axis);
        Assert.Equal(ReflectAxis.TensionPayoff, v.Scores[3].Axis);
    }

    [Fact]
    public void Evaluate_Every_Score_Has_Counterfactual_Of_One()
    {
        var f = Seed(BlankField(), "0000", FieldAxis.Joy, 0.5);
        var v = ReflectivePass.Evaluate(InputFor(f, f));
        for (var i = 0; i < v.Scores.Length; i++)
        {
            Assert.Equal(1.0, v.Scores[i].Counterfactual);
            Assert.InRange(v.Scores[i].Score, 0.0, 1.0);
            Assert.Contains("cinema.reflect.pass", v.Scores[i].Reason);
        }
    }

    [Fact]
    public void Evaluate_OverallResonance_Is_In_Unit_Interval()
    {
        var prev = Seed(BlankField(), "0000", FieldAxis.Hope, 0.5);
        var curr = Seed(BlankField(), "0000", FieldAxis.Joy, 0.5);
        var v = ReflectivePass.Evaluate(InputFor(prev, curr));
        Assert.InRange(v.OverallResonance, 0.0, 1.0);
    }

    [Fact]
    public void Evaluate_Is_Deterministic()
    {
        var prev = Seed(BlankField(), "0000", FieldAxis.Hope, 0.4);
        var curr = Seed(BlankField(), "0000", FieldAxis.Joy, 0.5);
        var v1 = ReflectivePass.Evaluate(InputFor(prev, curr));
        var v2 = ReflectivePass.Evaluate(InputFor(prev, curr));
        // Records with ImmutableArray fields don't structurally equal via
        // Equals — compare canonical-JSON hashes instead (charter #4).
        Assert.Equal(
            ReflectivePass.Blake2bHex(v1),
            ReflectivePass.Blake2bHex(v2));
    }

    // -------------------- CIL #2 cache key --------------------

    [Fact]
    public void CacheKey_Changes_With_Seed()
    {
        var f = BlankField();
        var a = ReflectivePass.ComputeCacheKey(InputFor(f, f, seed: "A"));
        var b = ReflectivePass.ComputeCacheKey(InputFor(f, f, seed: "B"));
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void CacheKey_Changes_With_WeightsHash()
    {
        var f = BlankField();
        var a = ReflectivePass.ComputeCacheKey(InputFor(f, f, weights: "v1"));
        var b = ReflectivePass.ComputeCacheKey(InputFor(f, f, weights: "v2"));
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void CacheKey_Changes_With_Input()
    {
        var f1 = BlankField();
        var f2 = Seed(BlankField(), "0000", FieldAxis.Joy, 0.5);
        var a = ReflectivePass.ComputeCacheKey(InputFor(f1, f1));
        var b = ReflectivePass.ComputeCacheKey(InputFor(f1, f2));
        Assert.NotEqual(a, b);
    }

    // -------------------- CIL #5 bundle hash --------------------

    [Fact]
    public void BundleHash_Changes_When_Scores_Change()
    {
        var prev = Seed(BlankField(), "0000", FieldAxis.Hope, 0.4);
        var same = ReflectivePass.Evaluate(InputFor(prev, prev));
        var diff = ReflectivePass.Evaluate(
            InputFor(prev,
                Seed(BlankField(), "0000", FieldAxis.Joy, 0.9)));
        Assert.NotEqual(
            same.CognitiveBundleHashHex,
            diff.CognitiveBundleHashHex);
    }

    [Fact]
    public void BundleHash_Is_Stable_Across_Runs()
    {
        var f = Seed(BlankField(), "0000", FieldAxis.Hope, 0.5);
        var v1 = ReflectivePass.Evaluate(InputFor(f, f));
        var v2 = ReflectivePass.Evaluate(InputFor(f, f));
        Assert.Equal(v1.CognitiveBundleHashHex, v2.CognitiveBundleHashHex);
    }

    // -------------------- Sign / verify --------------------

    [Fact]
    public void Sign_And_Verify_Roundtrips_With_Fixture_Triple()
    {
        var prev = Seed(BlankField(), "0000", FieldAxis.Hope, 0.4);
        var curr = Seed(BlankField(), "0000", FieldAxis.Joy, 0.5);
        var v = ReflectivePass.Evaluate(InputFor(prev, curr));
        var sig = ReflectivePass.SignHex(v, d: D, n: N);
        Assert.True(ReflectivePass.VerifyHex(v, sig, eExp: E, n: N));
    }

    [Fact]
    public void Verify_Fails_If_Signature_Empty_Or_Tampered()
    {
        var prev = Seed(BlankField(), "0000", FieldAxis.Hope, 0.4);
        var curr = Seed(BlankField(), "0000", FieldAxis.Joy, 0.5);
        var v = ReflectivePass.Evaluate(InputFor(prev, curr));
        Assert.False(ReflectivePass.VerifyHex(v, "", eExp: E, n: N));
        var sig = ReflectivePass.SignHex(v, d: D, n: N);
        // Flip a hex char.
        var tampered = (sig[0] == '0' ? '1' : '0') + sig[1..];
        Assert.False(
            ReflectivePass.VerifyHex(v, tampered, eExp: E, n: N));
    }
}
