// Bharat Cinema OS · Tier 6.20 — Lane-Grammar 17-lane registry gate.
// Env: RUN_TIER6_20_LANE_GRAMMAR_17_LOCK=1
// Ns:  cinema.ple.lane-grammar.registry
//
// Closes the D11 substitution debt at the *contract* level.

using System;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Ple.V2.LaneGrammar;
using Xunit;

namespace StackDiscipline.Tier620LaneGrammar17LockGate;

public sealed class Tier620LaneGrammar17LockGate
{
    private const string Ns = "cinema.ple.lane-grammar.registry";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active =>
        Environment.GetEnvironmentVariable("RUN_TIER6_20_LANE_GRAMMAR_17_LOCK") == "1";

    // ── ungated structural pins ──────────────────────────────────────
    [Fact] public void Ns_Pinned() => LaneGrammar17RegistrySigner.Ns.Should().Be(Ns);
    [Fact] public void Schema_Tags_Pinned()
    {
        LaneGrammarEntry.SchemaTag.Should().Be("cinema.ple.lane-grammar.entry.v1");
        LaneGrammar17Registry.SchemaTag.Should().Be("cinema.ple.lane-grammar.registry.v1");
    }
    [Fact] public void Axis_Bounds_Pinned()
    {
        LaneGrammarEntry.AxisMin.Should().Be(0.0);
        LaneGrammarEntry.AxisMax.Should().Be(1.0);
        LaneGrammar17Registry.ExpectedRows.Should().Be(17);
    }

    // ── happy path ──────────────────────────────────────────────────
    [Fact] public void Locked_Mint_Has_All_17_Lanes_In_Order()
    {
        if (!Active) return;
        var reg = LaneGrammar17RegistrySigner.MintLocked(D, E, N);
        reg.EntryCount.Should().Be(17);
        reg.Entries.Length.Should().Be(17);
        for (int i = 0; i < 17; i++)
            reg.Entries[i].LaneOrdinal.Should().Be(i + 1);
        reg.Entries.Select(e => e.Lane).Should().Equal(
            Enum.GetValues<NativityLane>().OrderBy(l => (int)l));
    }

    [Fact] public void Locked_Mint_Verifies()
    {
        if (!Active) return;
        var reg = LaneGrammar17RegistrySigner.MintLocked(D, E, N);
        LaneGrammar17RegistrySigner.Verify(reg, E, N).Should().BeTrue();
    }

    [Fact] public void Replay_Byte_Identical_Determinism()
    {
        if (!Active) return;
        var a = LaneGrammar17RegistrySigner.MintLocked(D, E, N);
        var b = LaneGrammar17RegistrySigner.MintLocked(D, E, N);
        a.RegistryHashBlake2b .Should().Be(b.RegistryHashBlake2b);
        a.SignatureHex        .Should().Be(b.SignatureHex);
        a.EntriesMerkleBlake2b.Should().Be(b.EntriesMerkleBlake2b);
        for (int i = 0; i < a.Entries.Length; i++)
            a.Entries[i].EntryHashBlake2b.Should().Be(b.Entries[i].EntryHashBlake2b);
    }

    [Fact] public void Every_Row_Has_Five_Axes_In_Unit_Interval()
    {
        if (!Active) return;
        var reg = LaneGrammar17RegistrySigner.MintLocked(D, E, N);
        foreach (var e in reg.Entries)
        {
            e.GestureRhythm      .Should().BeInRange(0.0, 1.0);
            e.EyeContactNorm     .Should().BeInRange(0.0, 1.0);
            e.SilenceBehaviour   .Should().BeInRange(0.0, 1.0);
            e.DevotionalIntensity.Should().BeInRange(0.0, 1.0);
            e.CinematicTiming    .Should().BeInRange(0.0, 1.0);
            e.EntryHashBlake2b.Length.Should().Be(64);
            e.LaneTag.Should().NotBeNullOrWhiteSpace();
        }
    }

    [Fact] public void N1_Telugu_Anchor_Matches_D_D11_Reference()
    {
        if (!Active) return;
        var reg = LaneGrammar17RegistrySigner.MintLocked(D, E, N);
        var n1  = LaneGrammar17RegistrySigner.Lookup(reg, NativityLane.N01Telugu);
        n1.GestureRhythm      .Should().Be(0.40);
        n1.EyeContactNorm     .Should().Be(0.55);
        n1.SilenceBehaviour   .Should().Be(0.70);
        n1.DevotionalIntensity.Should().Be(0.85);
        n1.CinematicTiming    .Should().Be(0.30);
    }

    [Fact] public void N13_Sanskrit_Has_Highest_Devotion()
    {
        if (!Active) return;
        var reg = LaneGrammar17RegistrySigner.MintLocked(D, E, N);
        var maxDev = reg.Entries.OrderByDescending(e => e.DevotionalIntensity).First();
        maxDev.Lane.Should().Be(NativityLane.N13Sanskrit);
    }

    [Fact] public void N13_Sanskrit_Has_Slowest_Timing()
    {
        if (!Active) return;
        var reg = LaneGrammar17RegistrySigner.MintLocked(D, E, N);
        var slowest = reg.Entries.OrderBy(e => e.CinematicTiming).First();
        slowest.Lane.Should().Be(NativityLane.N13Sanskrit);
    }

    [Fact] public void Lookup_Returns_Correct_Row_For_All_17_Lanes()
    {
        if (!Active) return;
        var reg = LaneGrammar17RegistrySigner.MintLocked(D, E, N);
        foreach (var lane in Enum.GetValues<NativityLane>())
            LaneGrammar17RegistrySigner.Lookup(reg, lane).Lane.Should().Be(lane);
    }

    // ── fail-closed gates ───────────────────────────────────────────
    [Fact] public void BuildRow_Rejects_Axis_Out_Of_Range()
    {
        if (!Active) return;
        Action act = () => LaneGrammar17RegistrySigner.BuildRow(
            NativityLane.N01Telugu, "x", 1.5, 0.5, 0.5, 0.5, 0.5);
        act.Should().Throw<InvalidOperationException>().WithMessage("*gesture-rhythm-out-of-range*");
    }
    [Fact] public void BuildRow_Rejects_Negative_Axis()
    {
        if (!Active) return;
        Action act = () => LaneGrammar17RegistrySigner.BuildRow(
            NativityLane.N01Telugu, "x", 0.5, -0.01, 0.5, 0.5, 0.5);
        act.Should().Throw<InvalidOperationException>().WithMessage("*eye-contact-norm-out-of-range*");
    }
    [Fact] public void BuildRow_Rejects_Blank_LaneTag()
    {
        if (!Active) return;
        Action act = () => LaneGrammar17RegistrySigner.BuildRow(
            NativityLane.N01Telugu, "  ", 0.5, 0.5, 0.5, 0.5, 0.5);
        act.Should().Throw<InvalidOperationException>().WithMessage("*lane-tag-blank*");
    }
    [Fact] public void Lookup_Unknown_Lane_Refused()
    {
        if (!Active) return;
        var reg = LaneGrammar17RegistrySigner.MintLocked(D, E, N);
        Action act = () => LaneGrammar17RegistrySigner.Lookup(reg, (NativityLane)999);
        act.Should().Throw<InvalidOperationException>().WithMessage("*lookup-lane-undef*");
    }
    [Fact] public void Mint_With_Wrong_Row_Count_Refused()
    {
        if (!Active) return;
        var only5 = Enum.GetValues<NativityLane>().Take(5).Select(l =>
            LaneGrammar17RegistrySigner.BuildRow(l, $"lane-{(int)l}", 0.5, 0.5, 0.5, 0.5, 0.5)).ToList();
        Action act = () => LaneGrammar17RegistrySigner.Mint(only5, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*row-count*expected=17*");
    }

    // ── tamper detection ────────────────────────────────────────────
    [Fact] public void Tampered_RegistryHash_Breaks_Verify()
    {
        if (!Active) return;
        var reg = LaneGrammar17RegistrySigner.MintLocked(D, E, N);
        var forged = reg with { RegistryHashBlake2b = new string('0', 64) };
        LaneGrammar17RegistrySigner.Verify(forged, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_Signature_Breaks_Verify()
    {
        if (!Active) return;
        var reg = LaneGrammar17RegistrySigner.MintLocked(D, E, N);
        var forged = reg with { SignatureHex = "1" };
        LaneGrammar17RegistrySigner.Verify(forged, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_RowAxis_Breaks_Verify()
    {
        if (!Active) return;
        var reg = LaneGrammar17RegistrySigner.MintLocked(D, E, N);
        var muted = reg.Entries.SetItem(0, reg.Entries[0] with { GestureRhythm = 0.99 });
        var forged = reg with { Entries = muted };
        LaneGrammar17RegistrySigner.Verify(forged, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_Schema_Breaks_Verify()
    {
        if (!Active) return;
        var reg = LaneGrammar17RegistrySigner.MintLocked(D, E, N);
        var forged = reg with { Schema = "cinema.ple.lane-grammar.registry.v2" };
        LaneGrammar17RegistrySigner.Verify(forged, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_EntryHash_Breaks_Verify()
    {
        if (!Active) return;
        var reg = LaneGrammar17RegistrySigner.MintLocked(D, E, N);
        var muted = reg.Entries.SetItem(0, reg.Entries[0] with { EntryHashBlake2b = new string('A', 64) });
        var forged = reg with { Entries = muted };
        LaneGrammar17RegistrySigner.Verify(forged, E, N).Should().BeFalse();
    }
    [Fact] public void Tampered_Merkle_Breaks_Verify()
    {
        if (!Active) return;
        var reg = LaneGrammar17RegistrySigner.MintLocked(D, E, N);
        var forged = reg with { EntriesMerkleBlake2b = new string('B', 64) };
        LaneGrammar17RegistrySigner.Verify(forged, E, N).Should().BeFalse();
    }

    // ── invariants ──────────────────────────────────────────────────
    [Fact] public void All_17_Entry_Hashes_Distinct()
    {
        if (!Active) return;
        var reg = LaneGrammar17RegistrySigner.MintLocked(D, E, N);
        reg.Entries.Select(e => e.EntryHashBlake2b).Distinct().Count().Should().Be(17);
    }
    [Fact] public void All_17_Lane_Tags_Distinct()
    {
        if (!Active) return;
        var reg = LaneGrammar17RegistrySigner.MintLocked(D, E, N);
        reg.Entries.Select(e => e.LaneTag).Distinct().Count().Should().Be(17);
    }
}
