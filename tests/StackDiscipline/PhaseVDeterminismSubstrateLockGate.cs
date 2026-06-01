// Bharat Cinema OS · Phase V.1 · Determinism substrate lock gate.
//
// Pins the contract of SharedLibrary.Intelligence.Determinism.V1:
//   IDeterministicClock, SystemClock, FixedClock,
//   IIdAllocator, SequentialIdAllocator, RandomIdAllocator.
//
// Phase V.1 ships ONLY the substrate. The actual call-site migration
// sweep (Phase V.2) is intentionally NOT in this commit so the audit
// surface stays minimal and each future migration step lands in its
// own auditable commit.
//
// Falsifying tests (G-PHV2-1..10):
//   1. Env flag + Ns pinned.
//   2. FixedClock default == charter fixture UTC (2026-05-04T12:00:00Z).
//   3. FixedClock with custom instant returns that instant exactly.
//   4. SystemClock UtcNow is within 5s of DateTimeOffset.UtcNow
//      (reference impl must wrap the real wall clock).
//   5. SequentialIdAllocator with same seed -> same N-id sequence
//      across instances (replay-deterministic).
//   6. SequentialIdAllocator with different seeds -> different ids.
//   7. SequentialIdAllocator empty seed -> ArgumentException with
//      Ns-prefixed Reason.
//   8. SequentialIdAllocator is monotonic-unique across 1000 calls
//      (no collisions).
//   9. RandomIdAllocator returns distinct ids across 100 calls
//      (proof it actually wraps Guid.NewGuid()).
//  10. DeterminismSubstrate.Reason() produces Ns-prefixed messages.
//
// Env flag = "RUN_PHASE_V_DETERMINISM_SUBSTRATE_LOCK".
// Reason-trace Ns = "phase-v.determinism.substrate.lock".

namespace StackDiscipline.PhaseV;

using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Intelligence.Determinism.V1;
using Xunit;

public sealed class PhaseVDeterminismSubstrateLockGate
{
    public const string Ns      = "phase-v.determinism.substrate.lock";
    public const string EnvFlag = "RUN_PHASE_V_DETERMINISM_SUBSTRATE_LOCK";

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    // ─── G-PHV2-1 : env flag + Ns pinned ──────────────────────────────
    [Fact]
    public void G_PHV2_1_env_flag_and_ns_pinned()
    {
        EnvFlag.Should().Be("RUN_PHASE_V_DETERMINISM_SUBSTRATE_LOCK");
        Ns.Should().Be("phase-v.determinism.substrate.lock");
        DeterminismSubstrate.Ns.Should().Be("cinema.determinism.substrate");
        SequentialIdAllocator.Ns.Should().Be("cinema.determinism.id.sequential");
    }

    // ─── G-PHV2-2 : FixedClock default == charter fixture UTC ─────────
    [Fact]
    public void G_PHV2_2_fixed_clock_default_is_charter_fixture()
    {
        if (!Active) return;
        var clock = new FixedClock();
        clock.UtcNow.Should().Be(new DateTimeOffset(2026, 5, 4, 12, 0, 0, TimeSpan.Zero),
            DeterminismSubstrate.Reason("fixed-clock-default-must-be-charter-fixture"));
    }

    // ─── G-PHV2-3 : FixedClock custom instant returns exactly ─────────
    [Fact]
    public void G_PHV2_3_fixed_clock_custom_instant_returned_exactly()
    {
        if (!Active) return;
        var instant = new DateTimeOffset(2030, 1, 2, 3, 4, 5, TimeSpan.FromHours(5.5));
        var clock = new FixedClock(instant);
        clock.UtcNow.Should().Be(instant,
            DeterminismSubstrate.Reason("fixed-clock-must-return-pinned-instant"));
    }

    // ─── G-PHV2-4 : SystemClock wraps real wall clock ─────────────────
    [Fact]
    public void G_PHV2_4_system_clock_wraps_real_wall_clock()
    {
        if (!Active) return;
        var clock  = new SystemClock();
        var before = DateTimeOffset.UtcNow.AddSeconds(-5);
        var seen   = clock.UtcNow;
        var after  = DateTimeOffset.UtcNow.AddSeconds(5);
        (seen >= before && seen <= after).Should().BeTrue(
            DeterminismSubstrate.Reason($"system-clock-out-of-band|seen={seen:O}"));
    }

    // ─── G-PHV2-5 : same-seed replay produces identical sequence ──────
    [Fact]
    public void G_PHV2_5_same_seed_produces_identical_sequence()
    {
        if (!Active) return;
        var a = new SequentialIdAllocator("phase-v-2-fixture");
        var b = new SequentialIdAllocator("phase-v-2-fixture");
        for (int i = 0; i < 100; i++)
        {
            a.NewId().Should().Be(b.NewId(),
                DeterminismSubstrate.Reason($"replay-divergence-at-iter={i}"));
        }
    }

    // ─── G-PHV2-6 : different seeds produce different sequences ───────
    [Fact]
    public void G_PHV2_6_different_seeds_produce_different_sequences()
    {
        if (!Active) return;
        var a = new SequentialIdAllocator("seed-A").NewId();
        var b = new SequentialIdAllocator("seed-B").NewId();
        a.Should().NotBe(b,
            DeterminismSubstrate.Reason("distinct-seeds-must-distinguish-streams"));
    }

    // ─── G-PHV2-7 : empty seed -> Ns-prefixed ArgumentException ───────
    [Fact]
    public void G_PHV2_7_empty_seed_throws()
    {
        if (!Active) return;
        Action act = () => new SequentialIdAllocator("");
        act.Should().Throw<ArgumentException>()
            .WithMessage("*cinema.determinism.id.sequential*empty-seed*");
    }

    // ─── G-PHV2-8 : monotonic-unique across 1000 calls ────────────────
    [Fact]
    public void G_PHV2_8_no_collisions_across_1000_calls()
    {
        if (!Active) return;
        var alloc = new SequentialIdAllocator("collision-fixture");
        var ids   = new HashSet<Guid>(1000);
        for (int i = 0; i < 1000; i++)
        {
            ids.Add(alloc.NewId()).Should().BeTrue(
                DeterminismSubstrate.Reason($"collision-at-iter={i}"));
        }
    }

    // ─── G-PHV2-9 : RandomIdAllocator wraps Guid.NewGuid (distinct) ───
    [Fact]
    public void G_PHV2_9_random_allocator_emits_distinct_ids()
    {
        if (!Active) return;
        var alloc = new RandomIdAllocator();
        var ids   = Enumerable.Range(0, 100).Select(_ => alloc.NewId()).ToArray();
        ids.Distinct().Count().Should().Be(100,
            DeterminismSubstrate.Reason("random-allocator-must-emit-distinct-ids"));
    }

    // ─── G-PHV2-10 : Reason helper produces Ns-prefixed messages ──────
    [Fact]
    public void G_PHV2_10_reason_helper_ns_prefix()
    {
        DeterminismSubstrate.Reason("x").Should().Be("cinema.determinism.substrate|x");
    }
}
