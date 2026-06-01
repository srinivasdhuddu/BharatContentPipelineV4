// Bharat Cinema OS · Tier 2.17 · Stream07 narrative lock gate.
//
// Pins: schema tags, charge range [-1,1], pressure-field mean folding,
// beat prev-hash chain, world-state pressure-map ordinal sort,
// mint→verify, tamper detection.
//
// 14 facts. 3 ungated pins + 11 env-gated under RUN_STREAM07_NARRATIVE_LOCK=1.

namespace StackDiscipline.Stream07NarrativeLock;

using System;
using System.Collections.Generic;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Stream07.V1;
using Xunit;

public sealed class Stream07NarrativeLockGate
{
    public const string Ns      = "cinema.stream07.narrative.lock";
    public const string EnvFlag = "RUN_STREAM07_NARRATIVE_LOCK";

    private static readonly BigInteger D = new(2753);
    private static readonly BigInteger E = new(17);
    private static readonly BigInteger N = new(3233);

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}/{detail}";

    private static StoryNode Node(int idx) =>
        new($"story-{idx:D2}", idx, $"path-hash-{idx:D2}");

    private static List<NarrativeBeat> Chain()
    {
        var beats = new List<NarrativeBeat>();
        var prev  = "";
        for (var i = 0; i < 3; i++)
        {
            var chars  = i == 0 ? new[] { "arjuna", "krishna" } : new[] { "krishna", "duryodhana" };
            var charge = i == 0 ? 0.5 : (i == 1 ? -0.6 : 0.2);
            var b = Stream07NarrativeSigner.MintBeat($"beat-{i:D2}", Node(i), chars, charge, prev, D, E, N);
            beats.Add(b);
            prev = b.BeatHashBlake2b;
        }
        return beats;
    }

    // ── Ungated structural pins ─────────────────

    [Fact]
    public void G_S07_1_schema_tags_pinned()
    {
        StoryNode.SchemaTag             .Should().Be("cinema.stream07.story-node.v1",  Reason("story-schema-drift"));
        NarrativeBeat.SchemaTag         .Should().Be("cinema.stream07.beat.v1",        Reason("beat-schema-drift"));
        CharacterPressureEntry.SchemaTag.Should().Be("cinema.stream07.pressure.v1",    Reason("pressure-schema-drift"));
        WorldState.SchemaTag            .Should().Be("cinema.stream07.world-state.v1", Reason("world-schema-drift"));
    }

    [Fact]
    public void G_S07_2_ranges_pinned()
    {
        NarrativeBeat.ChargeMin.Should().Be(-1.0, Reason("charge-min-drift"));
        NarrativeBeat.ChargeMax.Should().Be( 1.0, Reason("charge-max-drift"));
        CharacterPressureEntry.PressureMin.Should().Be(-1.0, Reason("pressure-min-drift"));
        CharacterPressureEntry.PressureMax.Should().Be( 1.0, Reason("pressure-max-drift"));
    }

    [Fact]
    public void G_S07_3_ns_pinned()
    {
        Stream07NarrativeSigner.Ns.Should().Be("cinema.stream07.narrative", Reason("signer-ns-drift"));
        CharacterPressureField.Ns .Should().Be("cinema.stream07.pressure-field", Reason("field-ns-drift"));
    }

    // ── Env-gated facts ─────────────────────────

    [Fact]
    public void G_S07_4_pressure_field_mean_correct()
    {
        if (!Active) return;
        var beats = Chain();
        // krishna appears in all 3 beats with charges 0.5, -0.6, 0.2 → mean = 0.0333..
        var p = CharacterPressureField.Compute(beats, "krishna");
        p.Should().BeApproximately(0.0333, 0.001, Reason("krishna-pressure-drift"));
    }

    [Fact]
    public void G_S07_5_pressure_field_zero_for_absent_character()
    {
        if (!Active) return;
        var beats = Chain();
        CharacterPressureField.Compute(beats, "no-such-char").Should().Be(0.0, Reason("absent-char-pressure-nonzero"));
    }

    [Fact]
    public void G_S07_6_mint_beat_then_verify()
    {
        if (!Active) return;
        var b = Stream07NarrativeSigner.MintBeat("beat-0", Node(0), new[] { "arjuna" }, 0.3, "", D, E, N);
        Stream07NarrativeSigner.VerifyBeat(b, E, N).Should().BeTrue(Reason("beat-verify-rejected"));
    }

    [Fact]
    public void G_S07_7_genesis_with_prev_throws()
    {
        if (!Active) return;
        Action act = () => Stream07NarrativeSigner.MintBeat("beat-0", Node(0), new[] { "arjuna" }, 0.0, "deadbeef", D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("genesis-with-prev-accepted"));
    }

    [Fact]
    public void G_S07_8_non_genesis_empty_prev_throws()
    {
        if (!Active) return;
        Action act = () => Stream07NarrativeSigner.MintBeat("beat-1", Node(1), new[] { "arjuna" }, 0.0, "", D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("non-genesis-empty-prev-accepted"));
    }

    [Fact]
    public void G_S07_9_emotional_charge_out_of_range_throws()
    {
        if (!Active) return;
        Action act = () => Stream07NarrativeSigner.MintBeat("beat-0", Node(0), new[] { "x" }, 1.5, "", D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("over-range-charge-accepted"));
    }

    [Fact]
    public void G_S07_10_mint_world_state_then_verify()
    {
        if (!Active) return;
        var beats = Chain();
        var w = Stream07NarrativeSigner.MintWorldState("world-0", beats, D, E, N);
        Stream07NarrativeSigner.VerifyWorldState(w, E, N).Should().BeTrue(Reason("world-verify-rejected"));
        w.BeatCount.Should().Be(3, Reason("beat-count-drift"));
        w.CharacterCount.Should().Be(3, Reason("character-count-drift"));   // arjuna, krishna, duryodhana
    }

    [Fact]
    public void G_S07_11_pressure_map_is_ordinal_sorted()
    {
        if (!Active) return;
        var beats = Chain();
        var w = Stream07NarrativeSigner.MintWorldState("world-1", beats, D, E, N);
        for (var i = 1; i < w.CharacterPressures.Count; i++)
            string.Compare(w.CharacterPressures[i - 1].CharacterId, w.CharacterPressures[i].CharacterId, StringComparison.Ordinal)
                .Should().BeLessThan(0, Reason($"pressure-sort-drift|pos-{i}"));
    }

    [Fact]
    public void G_S07_12_world_state_is_deterministic()
    {
        if (!Active) return;
        var b1 = Chain();
        var b2 = Chain();
        var w1 = Stream07NarrativeSigner.MintWorldState("world-X", b1, D, E, N);
        var w2 = Stream07NarrativeSigner.MintWorldState("world-X", b2, D, E, N);
        w1.WorldHashBlake2b.Should().Be(w2.WorldHashBlake2b, Reason("world-hash-nondeterministic"));
        w1.SignatureHex    .Should().Be(w2.SignatureHex,     Reason("world-sig-nondeterministic"));
    }

    [Fact]
    public void G_S07_13_pressure_map_tamper_breaks_verify()
    {
        if (!Active) return;
        var beats = Chain();
        var w     = Stream07NarrativeSigner.MintWorldState("world-2", beats, D, E, N);
        var bad   = w with { PressureMapHashBlake2b = new string('0', w.PressureMapHashBlake2b.Length) };
        Stream07NarrativeSigner.VerifyWorldState(bad, E, N).Should().BeFalse(Reason("pressure-tamper-accepted"));
    }

    [Fact]
    public void G_S07_14_beat_chain_break_blocks_world_mint()
    {
        if (!Active) return;
        var beats = Chain();
        var broken = new List<NarrativeBeat>(beats);
        broken[1] = broken[1] with { PrevBeatHashBlake2b = new string('0', broken[1].PrevBeatHashBlake2b.Length) };
        Action act = () => Stream07NarrativeSigner.MintWorldState("world-3", broken, D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("broken-chain-accepted"));
    }
}
