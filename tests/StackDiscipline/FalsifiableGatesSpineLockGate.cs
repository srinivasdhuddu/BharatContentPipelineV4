// Bharat Cinema OS · Tier 2.12 · FalsifiableGatesSpineLockGate.
//
// Pins AIM §18 G6/G7/G8 spine: 16+8+12 = 36 falsifying descriptors,
// canonical ordering, family counts, signer Ns, mint→verify roundtrip
// and tamper detection.
//
// 13 facts. 3 ungated pins + 10 env-gated under RUN_FALSIFIABLE_SPINE_LOCK=1.

namespace StackDiscipline.FalsifiableSpineLock;

using System;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.FalsifiableGates.V1;
using Xunit;

public sealed class FalsifiableGatesSpineLockGate
{
    public const string Ns      = "cinema.falsifiable.spine.lock";
    public const string EnvFlag = "RUN_FALSIFIABLE_SPINE_LOCK";

    private static readonly BigInteger D = new(2753);
    private static readonly BigInteger E = new(17);
    private static readonly BigInteger N = new(3233);

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}/{detail}";

    // ── Ungated structural pins ─────────────────

    [Fact]
    public void G_FGS_1_schema_tags_pinned()
    {
        FalsifiableGateDescriptor.SchemaTag.Should().Be("cinema.falsifiable.gate-descriptor.v1", Reason("descriptor-schema-drift"));
        FalsifiableGatesSpine.SchemaTag.Should().Be("cinema.falsifiable.spine.v1", Reason("spine-schema-drift"));
    }

    [Fact]
    public void G_FGS_2_family_counts_pinned()
    {
        FalsifiableGatesSpine.LockedG6Count.Should().Be(16, Reason("g6-locked-count-drift"));
        FalsifiableGatesSpine.LockedG7Count.Should().Be(8,  Reason("g7-locked-count-drift"));
        FalsifiableGatesSpine.LockedG8Count.Should().Be(12, Reason("g8-locked-count-drift"));
        FalsifiableGatesSpine.LockedTotal  .Should().Be(36, Reason("total-locked-drift"));
    }

    [Fact]
    public void G_FGS_3_signer_ns_pinned()
    {
        FalsifiableGatesSpineSigner.Ns.Should().Be("cinema.falsifiable.spine", Reason("ns-drift"));
    }

    // ── Env-gated facts ─────────────────────────

    [Fact]
    public void G_FGS_4_canonical_descriptor_count_matches_locked_total()
    {
        if (!Active) return;
        FalsifiableGatesSpineSigner.Canonical().Count.Should().Be(FalsifiableGatesSpine.LockedTotal,
            Reason("canonical-count-drift"));
    }

    [Fact]
    public void G_FGS_5_canonical_family_counts_match()
    {
        if (!Active) return;
        var c = FalsifiableGatesSpineSigner.Canonical();
        c.Count(x => x.Family == FalsifiableGateDescriptor.FamilyG6).Should().Be(16, Reason("g6-canonical-drift"));
        c.Count(x => x.Family == FalsifiableGateDescriptor.FamilyG7).Should().Be(8,  Reason("g7-canonical-drift"));
        c.Count(x => x.Family == FalsifiableGateDescriptor.FamilyG8).Should().Be(12, Reason("g8-canonical-drift"));
    }

    [Fact]
    public void G_FGS_6_g6_contains_upc_and_acs_keystones()
    {
        if (!Active) return;
        var c = FalsifiableGatesSpineSigner.Canonical();
        c.Any(x => x.Family == "G6" && x.Code == "E47").Should().BeTrue(Reason("g6-upc-missing"));
        c.Any(x => x.Family == "G6" && x.Code == "E50").Should().BeTrue(Reason("g6-acs-cpbr-missing"));
    }

    [Fact]
    public void G_FGS_7_g7_contains_eight_sil_engines_in_order()
    {
        if (!Active) return;
        var g7 = FalsifiableGatesSpineSigner.Canonical()
            .Where(x => x.Family == "G7")
            .Select(x => x.Code)
            .ToArray();
        g7.Should().Equal(new[] { "ET", "AP", "SVL", "SR", "DI", "CD", "I7", "I8" },
            Reason("g7-order-drift"));
    }

    [Fact]
    public void G_FGS_8_g8_contains_twelve_claims_in_order()
    {
        if (!Active) return;
        var g8 = FalsifiableGatesSpineSigner.Canonical()
            .Where(x => x.Family == "G8")
            .Select(x => x.Code)
            .ToArray();
        g8.Length.Should().Be(12, Reason("g8-count-drift"));
        for (var i = 0; i < 12; i++)
            g8[i].Should().Be($"CLAIM-{(i + 1):D2}", Reason($"g8-pos-{i}-drift"));
    }

    [Fact]
    public void G_FGS_9_descriptor_codes_unique_within_family_family_pair()
    {
        if (!Active) return;
        var c = FalsifiableGatesSpineSigner.Canonical();
        var pairs = c.Select(x => x.Family + ":" + x.Code).ToArray();
        pairs.Distinct(StringComparer.Ordinal).Count().Should().Be(pairs.Length, Reason("duplicate-pair-detected"));
    }

    [Fact]
    public void G_FGS_10_mint_locked_succeeds_and_total_36()
    {
        if (!Active) return;
        var spine = FalsifiableGatesSpineSigner.MintLocked(D, E, N);
        spine.TotalCount.Should().Be(36, Reason("mint-total-drift"));
        spine.Descriptors.Count.Should().Be(36, Reason("mint-descriptors-drift"));
    }

    [Fact]
    public void G_FGS_11_mint_then_verify_succeeds()
    {
        if (!Active) return;
        var spine = FalsifiableGatesSpineSigner.MintLocked(D, E, N);
        FalsifiableGatesSpineSigner.Verify(spine, E, N).Should().BeTrue(Reason("verify-rejected-fresh-mint"));
    }

    [Fact]
    public void G_FGS_12_descriptor_list_hash_tamper_breaks_verify()
    {
        if (!Active) return;
        var spine    = FalsifiableGatesSpineSigner.MintLocked(D, E, N);
        var tampered = spine with { DescriptorListHashBlake2b = new string('0', spine.DescriptorListHashBlake2b.Length) };
        FalsifiableGatesSpineSigner.Verify(tampered, E, N).Should().BeFalse(Reason("list-hash-tamper-accepted"));
    }

    [Fact]
    public void G_FGS_13_g6_count_drift_in_field_breaks_verify()
    {
        if (!Active) return;
        var spine    = FalsifiableGatesSpineSigner.MintLocked(D, E, N);
        var tampered = spine with { G6Count = 15 };
        FalsifiableGatesSpineSigner.Verify(tampered, E, N).Should().BeFalse(Reason("g6-field-drift-accepted"));
    }
}
