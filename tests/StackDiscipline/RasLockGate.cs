// Bharat Cinema OS · N12 sub-step N12.8 · RasLockGate.
//
// 12 facts G-N12-1..G-N12-12. Env RUN_N12_LOCK=1.
// RSA D=2753, E=17, N=3233. Family audit cinema.ras|dispatch-violation.

using System;
using System.Globalization;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Ras.V1.Sampler;
using Xunit;

namespace StackDiscipline.N12;

public sealed class RasLockGate
{
    private const string EnvFlag = "RUN_N12_LOCK";
    private const string Ns      = "n12.ras.dispatch.lock";

    private static readonly BigInteger D = new(2753);
    private static readonly BigInteger E = new(17);
    private static readonly BigInteger N = new(3233);

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    // ---- helpers ---------------------------------------------------------

    private static AttentionImportanceMap SignedSmoothMap(int w = 8, int h = 8)
    {
        // Smooth bump: peak at centre (4,4) with falloff.
        var weights = new int[w * h];
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var dx = x - w / 2;
                var dy = y - h / 2;
                var d2 = dx * dx + dy * dy;
                var bp = Math.Max(0, 60000 - d2 * 4000);
                weights[y * w + x] = bp;
            }
        var csv = string.Join(",", weights.Select(v => v.ToString(CultureInfo.InvariantCulture)));
        var raw = AttentionImportanceMapSigner.Assemble(w, h, csv);
        return AttentionImportanceMapSigner.Sign(raw, D, E, N);
    }

    private static AttentionImportanceMap SignedHotCellMap(int w = 8, int h = 8, int hotX = 5, int hotY = 3)
    {
        var weights = new int[w * h];
        weights[hotY * w + hotX] = 65535;
        var csv = string.Join(",", weights.Select(v => v.ToString(CultureInfo.InvariantCulture)));
        var raw = AttentionImportanceMapSigner.Assemble(w, h, csv);
        return AttentionImportanceMapSigner.Sign(raw, D, E, N);
    }

    private static RasDispatchManifest Planned(AttentionImportanceMap map,
                                               long seed = 4242L,
                                               int budget = 32,
                                               int baseline = 64,
                                               string shotRef = "shot-ras-fixture-001")
    {
        var raw = RasSamplePlanner.Plan(map, seed, budget, baseline, shotRef);
        return RasDispatchManifestSigner.Sign(raw, D, E, N);
    }

    // ---- G-N12-1 (ungated) pins -----------------------------------------

    [Fact]
    public void G_N12_1_pins_are_stable()
    {
        EnvFlag.Should().Be("RUN_N12_LOCK");
        Ns.Should().Be("n12.ras.dispatch.lock");
        AttentionImportanceMap.SchemaTag.Should().Be("cinema.ras.attention.v1");
        RasDispatchManifest.SchemaTag.Should().Be("cinema.ras.dispatch.v1");
        RasRefusalRecord.SchemaTag.Should().Be("cinema.ras.refusal.v1");
        AttentionImportanceMapSigner.Ns.Should().Be("cinema.ras.attention");
        RasDispatchManifestSigner.Ns.Should().Be("cinema.ras.dispatch");
        RasRefusalRecordSigner.Ns.Should().Be("cinema.ras.refusal");
        RasSamplePlanner.Ns.Should().Be("cinema.ras.planner");
        RasGate.Ns.Should().Be("cinema.ras.gate");
        RasGate.FamilyNs.Should().Be("cinema.ras");
        RasGate.AuditDetail.Should().Be("dispatch-violation");
    }

    // ---- G-N12-2 AttentionImportanceMap roundtrip -----------------------

    [Fact]
    public void G_N12_2_attention_map_roundtrip()
    {
        if (!Active) return;
        var m = SignedSmoothMap();
        AttentionImportanceMapSigner.Verify(m, E, N).Should().BeTrue();
        m.MapHashBlake2b.Length.Should().Be(64);
    }

    // ---- G-N12-3 RasDispatchManifest hand-built roundtrip ---------------

    [Fact]
    public void G_N12_3_dispatch_manifest_roundtrip()
    {
        if (!Active) return;
        var raw = RasDispatchManifestSigner.Assemble(
            shotRef:             "shot-ras-test",
            mapHashBlake2b:      new string('A', 64),
            seed:                7L,
            width:               4,
            height:              4,
            totalBudgetSamples:  16,
            attentionPeakX:      2,
            attentionPeakY:      1,
            reasonTraceCsv:      "ras-weight-map-hash=AAAA;ras-budget-pct=50;ras-attention-peak-xy=2,1",
            dispatchHashBlake2b: new string('B', 64));
        var signed = RasDispatchManifestSigner.Sign(raw, D, E, N);
        RasDispatchManifestSigner.Verify(signed, E, N).Should().BeTrue();
        signed.BundleHashBlake2b.Length.Should().Be(64);
    }

    // ---- G-N12-4 RasRefusalRecord roundtrip -----------------------------

    [Fact]
    public void G_N12_4_refusal_record_roundtrip()
    {
        if (!Active) return;
        var raw    = RasRefusalRecordSigner.Assemble("shot-ras-test", "map-unsigned");
        var signed = RasRefusalRecordSigner.Sign(raw, D, E, N);
        RasRefusalRecordSigner.Verify(signed, E, N).Should().BeTrue();
    }

    // ---- G-N12-5 G-RAS1 planner determinism -----------------------------

    [Fact]
    public void G_N12_5_planner_determinism()
    {
        if (!Active) return;
        var m  = SignedSmoothMap();
        var d1 = Planned(m);
        var d2 = Planned(m);
        d1.DispatchHashBlake2b.Should().Be(d2.DispatchHashBlake2b);
        d1.ReasonTraceCsv     .Should().Be(d2.ReasonTraceCsv);
        d1.BundleHashBlake2b  .Should().Be(d2.BundleHashBlake2b);
        d1.SignatureHex       .Should().Be(d2.SignatureHex);
    }

    // ---- G-N12-6 Bias witness: hot cell soaks up all samples -----------

    [Fact]
    public void G_N12_6_bias_witness_hot_cell()
    {
        if (!Active) return;
        const int W = 8, H = 8;
        var m = SignedHotCellMap(W, H, hotX: 5, hotY: 3);
        var d = Planned(m, budget: 64, baseline: 64);
        d.AttentionPeakX.Should().Be(5);
        d.AttentionPeakY.Should().Be(3);
        // Replay planner internals via Gate (round-trip via Validate).
        RasGate.Validate(m, d, uniformBaselineSamples: 64, E, N);
    }

    // ---- G-N12-7 Refuses unsigned map -----------------------------------

    [Fact]
    public void G_N12_7_planner_refuses_unsigned_map()
    {
        if (!Active) return;
        var raw = AttentionImportanceMapSigner.Assemble(2, 2, "1,2,3,4");
        Action act = () => RasSamplePlanner.Plan(raw, 1L, 8, 16, "shot-x");
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.ras.planner|map-unsigned");
    }

    // ---- G-N12-8 Refuses bad budget / baseline / shotRef ----------------

    [Fact]
    public void G_N12_8_planner_refuses_bad_args()
    {
        if (!Active) return;
        var m = SignedSmoothMap();
        Action a1 = () => RasSamplePlanner.Plan(m, 1L,  0, 16, "shot-x");
        Action a2 = () => RasSamplePlanner.Plan(m, 1L, 16,  0, "shot-x");
        Action a3 = () => RasSamplePlanner.Plan(m, 1L, 16, 16, "");
        a1.Should().Throw<InvalidOperationException>().WithMessage("cinema.ras.planner|total-budget-non-positive");
        a2.Should().Throw<InvalidOperationException>().WithMessage("cinema.ras.planner|uniform-baseline-non-positive");
        a3.Should().Throw<InvalidOperationException>().WithMessage("cinema.ras.planner|shot-ref-empty");
    }

    // ---- G-N12-9 Map refuses all-zero weights ---------------------------

    [Fact]
    public void G_N12_9_map_refuses_all_zero()
    {
        if (!Active) return;
        Action act = () => AttentionImportanceMapSigner.Assemble(2, 2, "0,0,0,0");
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.ras.attention|weights-all-zero");
    }

    // ---- G-N12-10 Gate refuses tampered map → re-sign → re-Plan diverges

    [Fact]
    public void G_N12_10_gate_refuses_tampered_map()
    {
        if (!Active) return;
        var m = SignedSmoothMap();
        var d = Planned(m);

        // Tamper a non-zero cell. Centre is (4,4) ⇒ index 4*8+4=36 carries the
        // peak weight; corners are 0 so swapping endpoints would be a no-op.
        var parts = m.WeightsBp16Csv.Split(',');
        parts[36] = "10000";
        var mutated = m with
        {
            WeightsBp16Csv = string.Join(",", parts),
            MapHashBlake2b = "",
            SignatureHex   = "",
        };
        var resigned = AttentionImportanceMapSigner.Sign(mutated, D, E, N);
        AttentionImportanceMapSigner.Verify(resigned, E, N).Should().BeTrue();

        Action act = () => RasGate.Validate(resigned, d, uniformBaselineSamples: 64, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("cinema.ras|dispatch-violation");
    }

    // ---- G-N12-11 G-RAS3 reason-trace carries all three keys -----------

    [Fact]
    public void G_N12_11_reason_trace_csv_has_three_keys()
    {
        if (!Active) return;
        var m = SignedSmoothMap();
        var d = Planned(m, budget: 32, baseline: 64);
        d.ReasonTraceCsv.Should().Contain("ras-weight-map-hash=");
        d.ReasonTraceCsv.Should().Contain("ras-budget-pct=50");
        d.ReasonTraceCsv.Should().Contain("ras-attention-peak-xy=4,4");
    }

    // ---- G-N12-12 (ungated) Charter Rule 13 -----------------------------

    [Fact]
    public void G_N12_12_charter_rule_13_no_forbidden_substrings()
    {
        var types = new[]
        {
            typeof(AttentionImportanceMap),
            typeof(RasDispatchManifest),
            typeof(RasRefusalRecord),
        };
        foreach (var t in types)
        foreach (var prop in t.GetProperties())
        {
            var name = prop.Name.ToLowerInvariant();
            name.Should().NotContain("pixel", $"on {t.Name}.{prop.Name}");
            name.Should().NotContain("video", $"on {t.Name}.{prop.Name}");
            name.Should().NotContain("frame", $"on {t.Name}.{prop.Name}");
        }
    }
}
