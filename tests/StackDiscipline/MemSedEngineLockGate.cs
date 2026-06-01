// Bharat Cinema OS · Tier 3.4 (BE-16) · MemSed lock gate. 14 facts.

namespace StackDiscipline.Be16MemSedLock;

using System;
using System.Collections.Generic;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.MemSed.V1;
using Xunit;

public sealed class MemSedEngineLockGate
{
    public const string Ns      = "cinema.metaphysics.memsed.lock";
    public const string EnvFlag = "RUN_BE16_MEMSED_LOCK";

    private static readonly BigInteger D = new(2753);
    private static readonly BigInteger E = new(17);
    private static readonly BigInteger N = new(3233);

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}/{detail}";

    private static IReadOnlyList<MemSedStratum> AppendOne(
        IReadOnlyList<MemSedStratum> chain, string anchor, long ts, StratumKind kind,
        double dep, double dec, double amp)
    {
        var perAnchor = chain.Count == 0 ? Array.Empty<MemSedStratum>()
            : System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Where(chain, x => x.AnchorId == anchor));
        var next      = MemSedSedimenter.Append(perAnchor, anchor, ts, kind, dep, dec, amp, D, E, N);
        var list      = new List<MemSedStratum>(chain) { next };
        return list;
    }

    // ── Ungated structural pins ─────────────────

    [Fact]
    public void G_MS_1_schema_tags_pinned()
    {
        MemSedStratum.SchemaTag.Should().Be("cinema.metaphysics.memsed.stratum.v1", Reason("stratum-schema-drift"));
        MemSedSummary.SchemaTag.Should().Be("cinema.metaphysics.memsed.summary.v1", Reason("summary-schema-drift"));
    }

    [Fact]
    public void G_MS_2_canon_invariants_pinned()
    {
        MemSedStratum.DepositMin .Should().Be(0.0,  Reason("deposit-min-drift"));
        MemSedStratum.DepositMax .Should().Be(1.0,  Reason("deposit-max-drift"));
        MemSedStratum.DecayMin   .Should().Be(0.0,  Reason("decay-min-drift"));
        MemSedStratum.DecayMax   .Should().Be(1.0,  Reason("decay-max-drift"));
        MemSedStratum.AmplifyMin .Should().Be(0.0,  Reason("amplify-min-drift"));
        MemSedStratum.AmplifyMax .Should().Be(1.0,  Reason("amplify-max-drift"));
        MemSedStratum.TraumaFloor.Should().Be(0.05, Reason("trauma-floor-drift"));
        ((int)StratumKind.Memory).Should().Be(1, Reason("memory-ordinal"));
        ((int)StratumKind.Trauma).Should().Be(2, Reason("trauma-ordinal"));
        ((int)StratumKind.Mythic).Should().Be(3, Reason("mythic-ordinal"));
    }

    [Fact]
    public void G_MS_3_namespaces_pinned()
    {
        MemSedSedimenter.Ns.Should().Be("cinema.metaphysics.memsed.sedimenter", Reason("sedimenter-ns"));
        MemSedAccessor  .Ns.Should().Be("cinema.metaphysics.memsed.accessor",   Reason("accessor-ns"));
    }

    // ── Env-gated facts ─────────────────────────

    [Fact]
    public void G_MS_4_append_genesis_prev_marker()
    {
        if (!Active) return;
        var s = MemSedSedimenter.Append(Array.Empty<MemSedStratum>(),
            "temple-a", 1, StratumKind.Memory, 0.5, 0.1, 0.0, D, E, N);
        s.PrevHashBlake2b.Should().Be(MemSedStratum.GenesisPrevMarker, Reason("genesis-prev-not-empty"));
        s.StratumHashBlake2b.Length.Should().Be(64, Reason("hash-length-drift"));
    }

    [Fact]
    public void G_MS_5_chain_links_via_prev_hash()
    {
        if (!Active) return;
        var chain = (IReadOnlyList<MemSedStratum>)Array.Empty<MemSedStratum>();
        chain = AppendOne(chain, "temple-a", 1, StratumKind.Memory, 0.5, 0.1, 0.0);
        chain = AppendOne(chain, "temple-a", 5, StratumKind.Trauma, 0.7, 0.05, 0.0);
        chain[1].PrevHashBlake2b.Should().Be(chain[0].StratumHashBlake2b, Reason("chain-broken"));
    }

    [Fact]
    public void G_MS_6_verify_chain_clean()
    {
        if (!Active) return;
        var chain = (IReadOnlyList<MemSedStratum>)Array.Empty<MemSedStratum>();
        chain = AppendOne(chain, "temple-a", 1, StratumKind.Memory, 0.5, 0.1, 0.0);
        chain = AppendOne(chain, "temple-a", 5, StratumKind.Trauma, 0.7, 0.05, 0.0);
        chain = AppendOne(chain, "temple-a", 9, StratumKind.Mythic, 0.4, 0.02, 0.3);
        MemSedSedimenter.VerifyChain(chain, E, N).Should().BeTrue(Reason("clean-chain-rejected"));
    }

    [Fact]
    public void G_MS_7_tampered_middle_stratum_breaks_chain()
    {
        if (!Active) return;
        var chain = (IReadOnlyList<MemSedStratum>)Array.Empty<MemSedStratum>();
        chain = AppendOne(chain, "temple-a", 1, StratumKind.Memory, 0.5, 0.1, 0.0);
        chain = AppendOne(chain, "temple-a", 5, StratumKind.Trauma, 0.7, 0.05, 0.0);
        chain = AppendOne(chain, "temple-a", 9, StratumKind.Mythic, 0.4, 0.02, 0.3);
        var tampered = new List<MemSedStratum>(chain);
        tampered[1] = tampered[1] with { Deposit = 0.99 };
        MemSedSedimenter.VerifyChain(tampered, E, N).Should().BeFalse(Reason("tampered-chain-accepted"));
    }

    [Fact]
    public void G_MS_8_non_monotonic_timestamp_throws()
    {
        if (!Active) return;
        var chain = (IReadOnlyList<MemSedStratum>)Array.Empty<MemSedStratum>();
        chain = AppendOne(chain, "temple-a", 5, StratumKind.Memory, 0.5, 0.1, 0.0);
        Action act = () => AppendOne(chain, "temple-a", 3, StratumKind.Memory, 0.5, 0.1, 0.0);
        act.Should().Throw<InvalidOperationException>(Reason("non-monotonic-accepted"));
    }

    [Fact]
    public void G_MS_9_deposit_out_of_range_throws()
    {
        if (!Active) return;
        Action act = () => MemSedSedimenter.Append(Array.Empty<MemSedStratum>(),
            "temple-a", 1, StratumKind.Memory, 1.5, 0.1, 0.0, D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("deposit-out-of-range-accepted"));
    }

    [Fact]
    public void G_MS_10_trauma_never_decays_below_floor()
    {
        if (!Active) return;
        var chain = (IReadOnlyList<MemSedStratum>)Array.Empty<MemSedStratum>();
        chain = AppendOne(chain, "temple-a", 1, StratumKind.Trauma, 0.5, 1.0, 0.0);  // max decay
        var sum = MemSedAccessor.Summarize("temple-a", 1_000_000, chain);
        sum.TraumaInfluence.Should().BeGreaterThanOrEqualTo(MemSedStratum.TraumaFloor, Reason("trauma-fell-below-floor"));
    }

    [Fact]
    public void G_MS_11_memory_decays_toward_zero()
    {
        if (!Active) return;
        var chain = (IReadOnlyList<MemSedStratum>)Array.Empty<MemSedStratum>();
        chain = AppendOne(chain, "temple-a", 1, StratumKind.Memory, 0.5, 0.5, 0.0);
        var near = MemSedAccessor.Summarize("temple-a", 2, chain).MemoryInfluence;
        var far  = MemSedAccessor.Summarize("temple-a", 100, chain).MemoryInfluence;
        far.Should().BeLessThan(near, Reason("memory-not-monotone-decay"));
        far.Should().BeLessThan(0.01, Reason("memory-decay-too-slow"));
    }

    [Fact]
    public void G_MS_12_mythic_amplifies_with_recurrence()
    {
        if (!Active) return;
        // Anchor A with 1 mythic stratum vs Anchor B with 3 mythic strata at same per-stratum deposit.
        var chain = (IReadOnlyList<MemSedStratum>)Array.Empty<MemSedStratum>();
        chain = AppendOne(chain, "A", 1, StratumKind.Mythic, 0.3, 0.0, 0.5);

        chain = AppendOne(chain, "B", 1, StratumKind.Mythic, 0.3, 0.0, 0.5);
        chain = AppendOne(chain, "B", 2, StratumKind.Mythic, 0.3, 0.0, 0.5);
        chain = AppendOne(chain, "B", 3, StratumKind.Mythic, 0.3, 0.0, 0.5);

        var a = MemSedAccessor.Summarize("A", 10, chain).MythicInfluence;
        var b = MemSedAccessor.Summarize("B", 10, chain).MythicInfluence;
        b.Should().BeGreaterThan(a, Reason("mythic-recurrence-not-amplified"));
    }

    [Fact]
    public void G_MS_13_anchor_isolation()
    {
        if (!Active) return;
        var chain = (IReadOnlyList<MemSedStratum>)Array.Empty<MemSedStratum>();
        chain = AppendOne(chain, "A", 1, StratumKind.Memory, 0.5, 0.0, 0.0);
        chain = AppendOne(chain, "B", 2, StratumKind.Memory, 0.5, 0.0, 0.0);
        var sumA = MemSedAccessor.Summarize("A", 5, chain);
        var sumB = MemSedAccessor.Summarize("B", 5, chain);
        sumA.StratumCount.Should().Be(1, Reason("anchor-bleed-A"));
        sumB.StratumCount.Should().Be(1, Reason("anchor-bleed-B"));
    }

    [Fact]
    public void G_MS_14_summary_determinism_byte_identical()
    {
        if (!Active) return;
        var chain = (IReadOnlyList<MemSedStratum>)Array.Empty<MemSedStratum>();
        chain = AppendOne(chain, "A", 1, StratumKind.Memory, 0.5, 0.1, 0.0);
        chain = AppendOne(chain, "A", 5, StratumKind.Trauma, 0.7, 0.05, 0.0);
        chain = AppendOne(chain, "A", 9, StratumKind.Mythic, 0.4, 0.02, 0.3);
        var a = MemSedAccessor.Summarize("A", 50, chain);
        var b = MemSedAccessor.Summarize("A", 50, chain);
        a.Should().Be(b, Reason("nondeterministic-summary"));
    }
}
