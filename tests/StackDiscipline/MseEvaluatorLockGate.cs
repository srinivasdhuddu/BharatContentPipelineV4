// Bharat Cinema OS · Tier 3.3 (BE-13) · MSE lock gate. 14 facts.

namespace StackDiscipline.Be13MseLock;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Mse.V1;
using Xunit;

public sealed class MseEvaluatorLockGate
{
    public const string Ns      = "cinema.metaphysics.mse.lock";
    public const string EnvFlag = "RUN_BE13_MSE_LOCK";

    private static readonly BigInteger D = new(2753);
    private static readonly BigInteger E = new(17);
    private static readonly BigInteger N = new(3233);

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}/{detail}";

    private static SymbolOperator Op(SymbolId id, params SymbolEffect[] effs) =>
        new(id, (int)id, effs.ToList());

    private static SymbolManifest BuildManifest()
    {
        var ops = new List<SymbolOperator>
        {
            Op(SymbolId.Lotus,
                new SymbolEffect("LightingMotif",  0.40, -1.0, 1.0),
                new SymbolEffect("PaletteSkew",    0.30, -1.0, 1.0)),
            Op(SymbolId.RiverCrossing,
                new SymbolEffect("FrameRhythmBias", 0.20, -1.0, 1.0)),
            Op(SymbolId.BrokenWheel,
                new SymbolEffect("LightingMotif", -0.50, -1.0, 1.0),
                new SymbolEffect("PaletteSkew",   -0.40, -1.0, 1.0)),
        };
        return SymbolManifestSigner.Mint(ops, D, E, N);
    }

    // ── Ungated structural pins ─────────────────

    [Fact]
    public void G_MSE_1_schema_tags_pinned()
    {
        SymbolEffect       .SchemaTag.Should().Be("cinema.metaphysics.mse.effect.v1",       Reason("effect-schema-drift"));
        SymbolOperator     .SchemaTag.Should().Be("cinema.metaphysics.mse.operator.v1",     Reason("op-schema-drift"));
        SymbolManifest     .SchemaTag.Should().Be("cinema.metaphysics.mse.manifest.v1",     Reason("manifest-schema-drift"));
        SymbolActivation   .SchemaTag.Should().Be("cinema.metaphysics.mse.activation.v1",   Reason("act-schema-drift"));
        SymbolContext      .SchemaTag.Should().Be("cinema.metaphysics.mse.context.v1",      Reason("ctx-schema-drift"));
        MseBiasReceipt     .SchemaTag.Should().Be("cinema.metaphysics.mse.bias-receipt.v1", Reason("rcpt-schema-drift"));
    }

    [Fact]
    public void G_MSE_2_canon_invariants_pinned()
    {
        SymbolManifest.LockedSymbolCount.Should().Be(16, Reason("symbol-count-drift"));
        SymbolActivation.IntensityMin   .Should().Be(0.0, Reason("intensity-min-drift"));
        SymbolActivation.IntensityMax   .Should().Be(1.0, Reason("intensity-max-drift"));
        ((int)SymbolId.Lotus)          .Should().Be(1,  Reason("lotus-ordinal"));
        ((int)SymbolId.CrossroadsTree) .Should().Be(16, Reason("crossroads-ordinal"));
    }

    [Fact]
    public void G_MSE_3_namespaces_pinned()
    {
        MseEvaluator        .Ns.Should().Be("cinema.metaphysics.mse.evaluator",    Reason("evaluator-ns-drift"));
        SymbolManifestSigner.Ns.Should().Be("cinema.metaphysics.mse.manifest",     Reason("manifest-ns-drift"));
        MseBiasReceiptSigner.Ns.Should().Be("cinema.metaphysics.mse.bias-receipt", Reason("rcpt-ns-drift"));
    }

    // ── Env-gated facts ─────────────────────────

    [Fact]
    public void G_MSE_4_manifest_mint_verify_round_trip()
    {
        if (!Active) return;
        var m = BuildManifest();
        SymbolManifestSigner.Verify(m, E, N).Should().BeTrue(Reason("manifest-verify-rejected"));
        m.ContentIdBlake2b.Length.Should().Be(64, Reason("cid-length"));
    }

    [Fact]
    public void G_MSE_5_lotus_vs_broken_wheel_distinct_bias()
    {
        if (!Active) return;
        var m   = BuildManifest();
        var ctxLotus = new SymbolContext("f0", new[] { new SymbolActivation(SymbolId.Lotus,       1, 1.0) });
        var ctxBwl   = new SymbolContext("f0", new[] { new SymbolActivation(SymbolId.BrokenWheel, 5, 1.0) });
        var a = MseEvaluator.ResolveBias(ctxLotus, m);
        var b = MseEvaluator.ResolveBias(ctxBwl,   m);
        a["LightingMotif"].Should().NotBe(b["LightingMotif"], Reason("symbol-divergence-broken"));
        a["LightingMotif"].Should().BeGreaterThan(0, Reason("lotus-bias-not-positive"));
        b["LightingMotif"].Should().BeLessThan(0,    Reason("broken-wheel-bias-not-negative"));
    }

    [Fact]
    public void G_MSE_6_bias_determinism_byte_identical()
    {
        if (!Active) return;
        var m   = BuildManifest();
        var ctx = new SymbolContext("f0", new[] { new SymbolActivation(SymbolId.Lotus, 1, 0.7) });
        var r1 = MseEvaluator.ResolveBias(ctx, m);
        var r2 = MseEvaluator.ResolveBias(ctx, m);
        r1.Should().Equal(r2, Reason("nondeterministic-bias"));
    }

    [Fact]
    public void G_MSE_7_intensity_zero_yields_zero_bias()
    {
        if (!Active) return;
        var m   = BuildManifest();
        var ctx = new SymbolContext("f0", new[] { new SymbolActivation(SymbolId.Lotus, 1, 0.0) });
        var r   = MseEvaluator.ResolveBias(ctx, m);
        r["LightingMotif"].Should().Be(0.0, Reason("zero-intensity-not-zero"));
        r["PaletteSkew"]  .Should().Be(0.0, Reason("zero-intensity-not-zero"));
    }

    [Fact]
    public void G_MSE_8_unknown_symbol_throws()
    {
        if (!Active) return;
        var m   = BuildManifest();  // does NOT contain Eclipse
        var ctx = new SymbolContext("f0", new[] { new SymbolActivation(SymbolId.Eclipse, 3, 0.5) });
        Action act = () => MseEvaluator.ResolveBias(ctx, m);
        act.Should().Throw<InvalidOperationException>(Reason("unknown-symbol-accepted"));
    }

    [Fact]
    public void G_MSE_9_intensity_out_of_range_throws()
    {
        if (!Active) return;
        var m   = BuildManifest();
        var ctx = new SymbolContext("f0", new[] { new SymbolActivation(SymbolId.Lotus, 1, 1.5) });
        Action act = () => MseEvaluator.ResolveBias(ctx, m);
        act.Should().Throw<InvalidOperationException>(Reason("intensity-over-one-accepted"));
    }

    [Fact]
    public void G_MSE_10_duplicate_activation_throws()
    {
        if (!Active) return;
        var m   = BuildManifest();
        var ctx = new SymbolContext("f0", new[]
        {
            new SymbolActivation(SymbolId.Lotus, 1, 0.5),
            new SymbolActivation(SymbolId.Lotus, 1, 0.3),
        });
        Action act = () => MseEvaluator.ResolveBias(ctx, m);
        act.Should().Throw<InvalidOperationException>(Reason("duplicate-activation-accepted"));
    }

    [Fact]
    public void G_MSE_11_tampered_manifest_fails_verify()
    {
        if (!Active) return;
        var m   = BuildManifest();
        var bad = m with
        {
            Operators = m.Operators.Select(o =>
                o.Id == SymbolId.Lotus
                    ? new SymbolOperator(o.Id, o.Ordinal, new[] { new SymbolEffect("LightingMotif", 0.99, -1.0, 1.0) })
                    : o).ToList(),
        };
        SymbolManifestSigner.Verify(bad, E, N).Should().BeFalse(Reason("tampered-manifest-accepted"));
    }

    [Fact]
    public void G_MSE_12_bias_receipt_mint_verify()
    {
        if (!Active) return;
        var m   = BuildManifest();
        var ctx = new SymbolContext("scene-1/f5", new[]
        {
            new SymbolActivation(SymbolId.Lotus,         1, 0.6),
            new SymbolActivation(SymbolId.RiverCrossing, 2, 0.4),
        });
        var r = MseBiasReceiptSigner.Mint(ctx, m, D, E, N);
        MseBiasReceiptSigner.Verify(r, m, E, N).Should().BeTrue(Reason("receipt-verify-rejected"));
        r.ResolvedBias.Should().ContainKey("LightingMotif", Reason("missing-target"));
        r.ResolvedBias.Should().ContainKey("FrameRhythmBias", Reason("missing-target"));
    }

    [Fact]
    public void G_MSE_13_receipt_bias_forgery_breaks_verify()
    {
        if (!Active) return;
        var m   = BuildManifest();
        var ctx = new SymbolContext("scene-1/f5", new[] { new SymbolActivation(SymbolId.Lotus, 1, 0.6) });
        var r   = MseBiasReceiptSigner.Mint(ctx, m, D, E, N);
        var forged = new Dictionary<string, double>(r.ResolvedBias)
        {
            ["LightingMotif"] = -0.99,
        };
        var bad = r with { ResolvedBias = forged };
        MseBiasReceiptSigner.Verify(bad, m, E, N).Should().BeFalse(Reason("bias-forgery-accepted"));
    }

    [Fact]
    public void G_MSE_14_operator_with_no_effects_rejected_at_mint()
    {
        if (!Active) return;
        var ops = new List<SymbolOperator>
        {
            new(SymbolId.Lotus, 1, Array.Empty<SymbolEffect>()),
        };
        Action act = () => SymbolManifestSigner.Mint(ops, D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("no-effects-accepted"));
    }
}
