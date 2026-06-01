// Bharat Master P0i — Pillar CPF tests · Character Pressure + Emergent Beat.
//
// Pure-static. Ns "cinema.cpf.pressure" + "cinema.cpf.beat".
// Fixed UTC fixture (charter #10). Sign/verify uses fixture triple
// (D=2753, E=17, N=3233).

using System.Collections.Immutable;
using System.Numerics;
using CinemaOS.Cpf;

namespace IntegrationTests.CinemaOS;

[Trait("Tier", "C")]
[Trait("Phase", "Master-P0i")]
public sealed class CharacterPressureTests
{
    private static readonly DateTimeOffset FixedUtc =
        new(2026, 5, 4, 12, 0, 0, TimeSpan.Zero);

    private const int D = 2753;
    private const int E = 17;
    private const int N = 3233;

    private static ImmutableArray<double> P(params double[] vs) =>
        ImmutableArray.Create(vs);

    private static CharacterPressure Char(
        string id,
        ImmutableArray<double> pressures,
        double mem = 0.0,
        double inf = 0.0) =>
        new(id, pressures, mem, inf);

    private static ScenePressureField AddAndSolve(
        ScenePressureField field, params CharacterPressure[] chars)
    {
        var f = field;
        foreach (var c in chars)
        {
            var (next, _) = CharacterPressureSolver.WithCharacter(f, c);
            f = next;
        }
        return CharacterPressureSolver.Solve(f).Field;
    }

    // -------------------- Solver --------------------

    [Fact]
    public void Empty_Field_Has_Zero_Imbalance_And_Default_Axis()
    {
        var f = CharacterPressureSolver.Empty(FixedUtc);
        var (solved, reason) = CharacterPressureSolver.Solve(f);
        Assert.Equal(0.0, solved.Imbalance);
        Assert.Equal(0.0, solved.Polarisation);
        Assert.Equal(CharacterPressureAxis.Desire, solved.DominantAxis);
        Assert.StartsWith("cinema.cpf.pressure.solve.empty", reason);
    }

    [Fact]
    public void Single_Character_Has_Zero_Polarisation()
    {
        var f = AddAndSolve(
            CharacterPressureSolver.Empty(FixedUtc),
            Char("arjuna", P(0, 0, 0, 0.9, 0, 0, 0, 0)));
        Assert.Equal(0.0, f.Polarisation);
        Assert.Equal(0.0, f.Imbalance);
        Assert.Equal(CharacterPressureAxis.Grief, f.DominantAxis);
    }

    [Fact]
    public void DominantAxis_Matches_Highest_Summed_Axis()
    {
        var f = AddAndSolve(
            CharacterPressureSolver.Empty(FixedUtc),
            Char("a", P(0.2, 0, 0, 0, 0, 0.8, 0, 0)),
            Char("b", P(0.1, 0, 0, 0, 0, 0.7, 0, 0)));
        Assert.Equal(CharacterPressureAxis.Resolve, f.DominantAxis);
    }

    [Fact]
    public void DominantAxis_Ties_Break_To_Lowest_Index()
    {
        var f = AddAndSolve(
            CharacterPressureSolver.Empty(FixedUtc),
            Char("a", P(0.5, 0.5, 0, 0, 0, 0, 0, 0)));
        Assert.Equal(CharacterPressureAxis.Desire, f.DominantAxis);
    }

    [Fact]
    public void Polarisation_Grows_With_Pressure_Spread()
    {
        // Same dominant axis (Anger), small spread vs large spread.
        var small = AddAndSolve(
            CharacterPressureSolver.Empty(FixedUtc),
            Char("a", P(0, 0, 0.4, 0, 0, 0, 0, 0)),
            Char("b", P(0, 0, 0.5, 0, 0, 0, 0, 0)));
        var large = AddAndSolve(
            CharacterPressureSolver.Empty(FixedUtc),
            Char("a", P(0, 0, 0.0, 0, 0, 0, 0, 0)),
            Char("b", P(0, 0, 1.0, 0, 0, 0, 0, 0)));
        Assert.True(large.Polarisation > small.Polarisation);
        Assert.Equal(1.0, large.Polarisation, 10);
    }

    [Fact]
    public void No_Relations_Means_Imbalance_Equals_Polarisation()
    {
        var f = AddAndSolve(
            CharacterPressureSolver.Empty(FixedUtc),
            Char("a", P(0, 0.0, 0, 0, 0, 0, 0, 0)),
            Char("b", P(0, 1.0, 0, 0, 0, 0, 0, 0)));
        Assert.Equal(f.Polarisation, f.Imbalance, 10);
    }

    [Fact]
    public void High_Tension_Lifts_Imbalance_Above_Polarisation()
    {
        var empty = CharacterPressureSolver.Empty(FixedUtc);
        var (s1, _) = CharacterPressureSolver.WithCharacter(empty,
            Char("a", P(0, 0.0, 0, 0, 0, 0, 0, 0)));
        var (s2, _) = CharacterPressureSolver.WithCharacter(s1,
            Char("b", P(0, 0.6, 0, 0, 0, 0, 0, 0)));
        var (s3, _) = CharacterPressureSolver.WithRelation(s2,
            new CharacterRelation("a", "b", Tension: 1.0, Affinity: 0.0));
        var solved = CharacterPressureSolver.Solve(s3).Field;
        Assert.True(solved.Imbalance > solved.Polarisation);
    }

    [Fact]
    public void High_Affinity_Drags_Imbalance_Below_Polarisation()
    {
        var empty = CharacterPressureSolver.Empty(FixedUtc);
        var (s1, _) = CharacterPressureSolver.WithCharacter(empty,
            Char("a", P(0, 0.0, 0, 0, 0, 0, 0, 0)));
        var (s2, _) = CharacterPressureSolver.WithCharacter(s1,
            Char("b", P(0, 0.6, 0, 0, 0, 0, 0, 0)));
        var (s3, _) = CharacterPressureSolver.WithRelation(s2,
            new CharacterRelation("a", "b", Tension: 0.0, Affinity: 1.0));
        var solved = CharacterPressureSolver.Solve(s3).Field;
        Assert.True(solved.Imbalance < solved.Polarisation);
    }

    [Fact]
    public void Solver_Pressures_Are_Clamped_To_Unit_Interval()
    {
        var (f, _) = CharacterPressureSolver.WithCharacter(
            CharacterPressureSolver.Empty(FixedUtc),
            Char("a", P(2.0, -1.0, 0.5, 9.9, 0, 0, 0, 0)));
        var c = f.Characters[0];
        Assert.Equal(1.0, c.Pressures[0]);
        Assert.Equal(0.0, c.Pressures[1]);
        Assert.Equal(0.5, c.Pressures[2]);
        Assert.Equal(1.0, c.Pressures[3]);
    }

    [Fact]
    public void Reason_Echoes_Pressure_Namespace()
    {
        var empty = CharacterPressureSolver.Empty(FixedUtc);
        var (s1, addReason) = CharacterPressureSolver.WithCharacter(empty,
            Char("a", P(0, 0, 0.5, 0, 0, 0, 0, 0)));
        var (_, solveReason) = CharacterPressureSolver.Solve(s1);
        Assert.Contains("cinema.cpf.pressure", addReason);
        Assert.Contains("cinema.cpf.pressure", solveReason);
    }

    [Fact]
    public void Solver_Canonical_Json_Is_Deterministic_And_Sign_Verifies()
    {
        var f = AddAndSolve(
            CharacterPressureSolver.Empty(FixedUtc),
            Char("a", P(0, 0, 0.8, 0, 0, 0, 0, 0)),
            Char("b", P(0, 0, 0.1, 0, 0, 0, 0, 0)));
        var j1 = CharacterPressureSolver.CanonicalJson(f);
        var j2 = CharacterPressureSolver.CanonicalJson(f);
        Assert.Equal(j1, j2);
        var sig = CharacterPressureSolver.SignHex(f, D, N);
        Assert.True(CharacterPressureSolver.VerifyHex(f, sig, E, N));
    }

    [Fact]
    public void Solver_Tampered_Field_Fails_Verify()
    {
        var f = AddAndSolve(
            CharacterPressureSolver.Empty(FixedUtc),
            Char("a", P(0, 0, 0.8, 0, 0, 0, 0, 0)));
        var sig = CharacterPressureSolver.SignHex(f, D, N);
        var tampered = f with { Polarisation = f.Polarisation + 0.5 };
        Assert.False(CharacterPressureSolver.VerifyHex(tampered, sig, E, N));
    }

    // -------------------- EmergentBeatProposer --------------------

    [Fact]
    public void Empty_Scene_Proposes_Stillness_With_No_Focus()
    {
        var f = CharacterPressureSolver.Empty(FixedUtc);
        var p = EmergentBeatProposer.Propose(
            CharacterPressureSolver.Solve(f).Field);
        Assert.Equal("stillness", p.BeatKind);
        Assert.Equal(string.Empty, p.FocusCharacterId);
        Assert.Null(p.CounterCharacterId);
        Assert.Equal(0.0, p.Intensity);
        Assert.Equal(0.0, p.Confidence);
    }

    [Fact]
    public void High_Tension_Pair_Proposes_Confrontation()
    {
        var empty = CharacterPressureSolver.Empty(FixedUtc);
        var (s1, _) = CharacterPressureSolver.WithCharacter(empty,
            Char("krishna", P(0, 0, 0.0, 0, 0, 0, 0, 0)));
        var (s2, _) = CharacterPressureSolver.WithCharacter(s1,
            Char("arjuna",  P(0, 0, 1.0, 0, 0, 0, 0, 0)));
        var (s3, _) = CharacterPressureSolver.WithRelation(s2,
            new CharacterRelation("krishna", "arjuna", 1.0, 0.0));
        var solved = CharacterPressureSolver.Solve(s3).Field;
        var p = EmergentBeatProposer.Propose(solved);
        Assert.Equal("confrontation", p.BeatKind);
        Assert.Equal(CharacterPressureAxis.Anger, p.DominantAxis);
        Assert.Equal("arjuna", p.FocusCharacterId);
        Assert.Equal("krishna", p.CounterCharacterId);
    }

    [Fact]
    public void Low_Spread_With_No_Tension_Proposes_Stillness_Or_Drift()
    {
        var f = AddAndSolve(
            CharacterPressureSolver.Empty(FixedUtc),
            Char("a", P(0, 0, 0, 0, 0.05, 0, 0, 0)),
            Char("b", P(0, 0, 0, 0, 0.06, 0, 0, 0)));
        var p = EmergentBeatProposer.Propose(f);
        Assert.True(p.BeatKind == "stillness" || p.BeatKind == "drift");
    }

    [Fact]
    public void Focus_Ties_Break_To_Lowest_CharacterId()
    {
        var f = AddAndSolve(
            CharacterPressureSolver.Empty(FixedUtc),
            Char("zebra", P(0, 0, 0, 0, 0.8, 0, 0, 0)),
            Char("alpha", P(0, 0, 0, 0, 0.8, 0, 0, 0)));
        var p = EmergentBeatProposer.Propose(f);
        Assert.Equal("alpha", p.FocusCharacterId);
    }

    [Fact]
    public void Counter_Is_Null_When_Delta_Below_Threshold()
    {
        var f = AddAndSolve(
            CharacterPressureSolver.Empty(FixedUtc),
            Char("a", P(0, 0, 0, 0, 0.5, 0, 0, 0)),
            Char("b", P(0, 0, 0, 0, 0.55, 0, 0, 0)));
        var p = EmergentBeatProposer.Propose(f);
        Assert.Null(p.CounterCharacterId);
    }

    [Fact]
    public void Confidence_Is_Top_Gap_On_Dominant_Axis()
    {
        var f = AddAndSolve(
            CharacterPressureSolver.Empty(FixedUtc),
            Char("a", P(0, 0, 0, 0, 0.9, 0, 0, 0)),
            Char("b", P(0, 0, 0, 0, 0.1, 0, 0, 0)));
        var p = EmergentBeatProposer.Propose(f);
        Assert.Equal(0.8, p.Confidence, 10);
    }

    [Fact]
    public void Beat_Reason_Echoes_Beat_Namespace()
    {
        var f = AddAndSolve(
            CharacterPressureSolver.Empty(FixedUtc),
            Char("a", P(0, 0, 0, 0, 0.9, 0, 0, 0)));
        var p = EmergentBeatProposer.Propose(f);
        Assert.Contains("cinema.cpf.beat", p.Reason);
    }

    [Fact]
    public void Beat_Canonical_Json_Is_Deterministic_And_Sign_Verifies()
    {
        var f = AddAndSolve(
            CharacterPressureSolver.Empty(FixedUtc),
            Char("a", P(0, 0, 1.0, 0, 0, 0, 0, 0)),
            Char("b", P(0, 0, 0.0, 0, 0, 0, 0, 0)));
        var p = EmergentBeatProposer.Propose(f);
        var j1 = EmergentBeatProposer.CanonicalJson(p);
        var j2 = EmergentBeatProposer.CanonicalJson(p);
        Assert.Equal(j1, j2);
        var sig = EmergentBeatProposer.SignHex(p, D, N);
        Assert.True(EmergentBeatProposer.VerifyHex(p, sig, E, N));
    }

    [Fact]
    public void Beat_Tampered_Proposal_Fails_Verify()
    {
        var f = AddAndSolve(
            CharacterPressureSolver.Empty(FixedUtc),
            Char("a", P(0, 0, 1.0, 0, 0, 0, 0, 0)),
            Char("b", P(0, 0, 0.0, 0, 0, 0, 0, 0)));
        var p = EmergentBeatProposer.Propose(f);
        var sig = EmergentBeatProposer.SignHex(p, D, N);
        var tampered = p with { Intensity = p.Intensity + 0.5 };
        Assert.False(EmergentBeatProposer.VerifyHex(tampered, sig, E, N));
    }

    [Fact]
    public void Determinism_Same_Inputs_Yield_Equal_Proposals()
    {
        var f1 = AddAndSolve(
            CharacterPressureSolver.Empty(FixedUtc),
            Char("a", P(0.1, 0.2, 0.3, 0.4, 0.5, 0.6, 0.7, 0.8)),
            Char("b", P(0.8, 0.7, 0.6, 0.5, 0.4, 0.3, 0.2, 0.1)));
        var f2 = AddAndSolve(
            CharacterPressureSolver.Empty(FixedUtc),
            Char("a", P(0.1, 0.2, 0.3, 0.4, 0.5, 0.6, 0.7, 0.8)),
            Char("b", P(0.8, 0.7, 0.6, 0.5, 0.4, 0.3, 0.2, 0.1)));
        var p1 = EmergentBeatProposer.Propose(f1);
        var p2 = EmergentBeatProposer.Propose(f2);
        Assert.Equal(
            EmergentBeatProposer.Blake2bHex(p1),
            EmergentBeatProposer.Blake2bHex(p2));
    }

    [Fact]
    public void Read_Returns_Zero_For_Unknown_Character()
    {
        var f = AddAndSolve(
            CharacterPressureSolver.Empty(FixedUtc),
            Char("a", P(0, 0, 0, 0, 0.9, 0, 0, 0)));
        Assert.Equal(
            0.0,
            CharacterPressureSolver.Read(f, "missing", CharacterPressureAxis.Hope));
        Assert.Equal(
            0.9,
            CharacterPressureSolver.Read(f, "a", CharacterPressureAxis.Hope));
    }
}
