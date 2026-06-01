// Bharat Cinema OS · Tier 2.23 · StackSsot rules 6–9 lock gate.
//
// Pins the HardExclusion substrate for rules 6–9 (deferred from
// StackSsotGate which owns 1–5,10). Verifies category ordinal range
// (6..9 only), fallback-marker constant, fixed-UTC constant, mint of
// empty + populated manifests, tamper rejection, refusal of invalid
// ordinal / null violation / empty path / non-positive line / empty
// snippet, list-hash determinism.
//
// 13 facts. 3 ungated + 10 env-gated under RUN_STACK_HEX_LOCK=1.

namespace StackDiscipline.HardExclusionLock;

using System;
using System.Collections.Generic;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.StackSsot.V1.HardExclusion;
using Xunit;

public sealed class StackHardExclusionLockGate
{
    public const string Ns      = "cinema.stack.law6.hex.lock";
    public const string EnvFlag = "RUN_STACK_HEX_LOCK";

    private static readonly BigInteger D = new(2753);
    private static readonly BigInteger E = new(17);
    private static readonly BigInteger N = new(3233);

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}/{detail}";

    private static HardExclusionViolation Vio(HardExclusionCategory cat, string path = "src/x.cs", int line = 1, string snip = "x")
        => new(cat, (int)cat, path, line, snip);

    // ── Ungated structural pins ─────────────────

    [Fact]
    public void G_HEX_1_schema_tag_and_fixed_utc_pinned()
    {
        HardExclusionManifest.SchemaTag      .Should().Be("cinema.stack.law6.hex.manifest.v1", Reason("schema-drift"));
        HardExclusionManifest.FixedUtcIsoLock.Should().Be("2026-05-04T12:00:00Z", Reason("fixed-utc-drift"));
        HardExclusionManifest.FallbackMarker .Should().Be("// LAW-6-FALLBACK-OK", Reason("fallback-marker-drift"));
    }

    [Fact]
    public void G_HEX_2_locked_rule_ordinals_pinned()
    {
        HardExclusionManifest.LockedRuleOrdinals.Should().BeEquivalentTo(new[] { 6, 7, 8, 9 }, Reason("rule-ordinals-drift"));
        HardExclusionSigner.RuleOrdinalMin.Should().Be(6, Reason("ordinal-min-drift"));
        HardExclusionSigner.RuleOrdinalMax.Should().Be(9, Reason("ordinal-max-drift"));

        ((int)HardExclusionCategory.Rule6_AiMusicGen).Should().Be(6, Reason("rule6-enum-drift"));
        ((int)HardExclusionCategory.Rule7_CloudTtsPrimary).Should().Be(7, Reason("rule7-enum-drift"));
        ((int)HardExclusionCategory.Rule8_LlmDeciderOutsideNarrator).Should().Be(8, Reason("rule8-enum-drift"));
        ((int)HardExclusionCategory.Rule9_RetiredUpscalerTopaz).Should().Be(9, Reason("rule9-enum-drift"));
    }

    [Fact]
    public void G_HEX_3_signer_ns_pinned()
    {
        HardExclusionSigner.Ns.Should().Be("cinema.stack.law6.hex", Reason("ns-drift"));
    }

    // ── Env-gated facts ─────────────────────────

    [Fact]
    public void G_HEX_4_empty_violations_mint_and_verify()
    {
        if (!Active) return;
        var m = HardExclusionSigner.Mint("src/", Array.Empty<HardExclusionViolation>(), D, E, N);
        HardExclusionSigner.Verify(m, E, N).Should().BeTrue(Reason("empty-manifest-verify-rejected"));
        m.ViolationCount.Should().Be(0, Reason("empty-count-drift"));
    }

    [Fact]
    public void G_HEX_5_populated_mint_and_verify()
    {
        if (!Active) return;
        var vios = new[]
        {
            Vio(HardExclusionCategory.Rule6_AiMusicGen,   "src/A.cs",  10, "Suno"),
            Vio(HardExclusionCategory.Rule7_CloudTtsPrimary, "src/B.cs", 22, "ElevenLabs"),
            Vio(HardExclusionCategory.Rule8_LlmDeciderOutsideNarrator, "src/C.cs", 33, "OpenAI"),
            Vio(HardExclusionCategory.Rule9_RetiredUpscalerTopaz, "src/D.cs", 44, "Topaz"),
        };
        var m = HardExclusionSigner.Mint("src/", vios, D, E, N);
        HardExclusionSigner.Verify(m, E, N).Should().BeTrue(Reason("populated-verify-rejected"));
        m.ViolationCount.Should().Be(4, Reason("populated-count-drift"));
    }

    [Fact]
    public void G_HEX_6_invalid_ordinal_throws()
    {
        if (!Active) return;
        // Forge a violation with ordinal=5 by reflecting on the enum cast — use ctor with explicit ordinal mismatch.
        var bad = new HardExclusionViolation((HardExclusionCategory)5, 5, "src/x.cs", 1, "x");
        Action act = () => HardExclusionSigner.Mint("src/", new[] { bad }, D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("ordinal-5-accepted"));

        var bad2 = new HardExclusionViolation((HardExclusionCategory)10, 10, "src/x.cs", 1, "x");
        Action act2 = () => HardExclusionSigner.Mint("src/", new[] { bad2 }, D, E, N);
        act2.Should().Throw<InvalidOperationException>(Reason("ordinal-10-accepted"));
    }

    [Fact]
    public void G_HEX_7_ordinal_enum_mismatch_throws()
    {
        if (!Active) return;
        var bad = new HardExclusionViolation(HardExclusionCategory.Rule6_AiMusicGen, 7, "src/x.cs", 1, "x");
        Action act = () => HardExclusionSigner.Mint("src/", new[] { bad }, D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("category-vs-ordinal-mismatch-accepted"));
    }

    [Fact]
    public void G_HEX_8_empty_path_throws()
    {
        if (!Active) return;
        var bad = Vio(HardExclusionCategory.Rule6_AiMusicGen, path: "  ");
        Action act = () => HardExclusionSigner.Mint("src/", new[] { bad }, D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("empty-path-accepted"));
    }

    [Fact]
    public void G_HEX_9_non_positive_line_throws()
    {
        if (!Active) return;
        var bad = Vio(HardExclusionCategory.Rule6_AiMusicGen, line: 0);
        Action act = () => HardExclusionSigner.Mint("src/", new[] { bad }, D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("line-0-accepted"));
    }

    [Fact]
    public void G_HEX_10_empty_snippet_throws()
    {
        if (!Active) return;
        var bad = Vio(HardExclusionCategory.Rule6_AiMusicGen, snip: "");
        Action act = () => HardExclusionSigner.Mint("src/", new[] { bad }, D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("empty-snippet-accepted"));
    }

    [Fact]
    public void G_HEX_11_empty_scan_root_throws()
    {
        if (!Active) return;
        Action act = () => HardExclusionSigner.Mint("", Array.Empty<HardExclusionViolation>(), D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("empty-scan-root-accepted"));
    }

    [Fact]
    public void G_HEX_12_violation_list_hash_tamper_breaks_verify()
    {
        if (!Active) return;
        var vios = new[] { Vio(HardExclusionCategory.Rule6_AiMusicGen) };
        var m    = HardExclusionSigner.Mint("src/", vios, D, E, N);
        var bad  = m with { ViolationListHashBlake2b = new string('0', m.ViolationListHashBlake2b.Length) };
        HardExclusionSigner.Verify(bad, E, N).Should().BeFalse(Reason("list-hash-tamper-accepted"));
    }

    [Fact]
    public void G_HEX_13_fixed_utc_tamper_breaks_verify()
    {
        if (!Active) return;
        var m   = HardExclusionSigner.Mint("src/", Array.Empty<HardExclusionViolation>(), D, E, N);
        var bad = m with { FixedUtcIso = "2027-01-01T00:00:00Z" };
        HardExclusionSigner.Verify(bad, E, N).Should().BeFalse(Reason("fixed-utc-tamper-accepted"));
    }
}
