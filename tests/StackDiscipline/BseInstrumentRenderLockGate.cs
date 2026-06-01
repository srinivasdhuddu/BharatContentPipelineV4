// Bharat Cinema OS · Tier 2.6 · Per-instrument render lock gate.
//
// 11 facts. 3 ungated structural pins (G-BSE-IR-1/2/3). Rest gated
// on RUN_BSE_INSTRUMENT_RENDER_LOCK=1.
//
// Reason-trace Ns = "cinema.bse.instrument.render.lock".

namespace StackDiscipline.BseInstrumentRender;

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Bse.V1.Bank;
using SharedLibrary.Intelligence.Bse.V1.Bank.Instruments;
using SharedLibrary.Intelligence.Bse.V1.Waveguide;
using Xunit;

public sealed class BseInstrumentRenderLockGate
{
    public const string Ns      = "cinema.bse.instrument.render.lock";
    public const string EnvFlag = "RUN_BSE_INSTRUMENT_RENDER_LOCK";

    private static readonly BigInteger D = new(2753);
    private static readonly BigInteger E = new(17);
    private static readonly BigInteger N = new(3233);

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}/{detail}";

    // ── Ungated structural pins ─────────────────────────

    [Fact]
    public void G_BSE_IR_1_six_instrument_tags_pinned()
    {
        SitarRender.InstrumentTag    .Should().Be(WaveguideInstrumentTag.Sitar,     Reason("sitar-tag-drift"));
        VeenaRender.InstrumentTag    .Should().Be(WaveguideInstrumentTag.Veena,     Reason("veena-tag-drift"));
        TanpuraRender.InstrumentTag  .Should().Be(WaveguideInstrumentTag.Tanpura,   Reason("tanpura-tag-drift"));
        TablaRender.InstrumentTag    .Should().Be(WaveguideInstrumentTag.Tabla,     Reason("tabla-tag-drift"));
        MridangamRender.InstrumentTag.Should().Be(WaveguideInstrumentTag.Mridangam, Reason("mridangam-tag-drift"));
        BansuriRender.InstrumentTag  .Should().Be(WaveguideInstrumentTag.Bansuri,   Reason("bansuri-tag-drift"));
    }

    [Fact]
    public void G_BSE_IR_2_ns_family_pinned()
    {
        SitarRender.Ns    .Should().Be("cinema.bse.instrument.sitar",     Reason("sitar-ns-drift"));
        VeenaRender.Ns    .Should().Be("cinema.bse.instrument.veena",     Reason("veena-ns-drift"));
        TanpuraRender.Ns  .Should().Be("cinema.bse.instrument.tanpura",   Reason("tanpura-ns-drift"));
        TablaRender.Ns    .Should().Be("cinema.bse.instrument.tabla",     Reason("tabla-ns-drift"));
        MridangamRender.Ns.Should().Be("cinema.bse.instrument.mridangam", Reason("mridangam-ns-drift"));
        BansuriRender.Ns  .Should().Be("cinema.bse.instrument.bansuri",   Reason("bansuri-ns-drift"));
    }

    [Fact]
    public void G_BSE_IR_3_physics_class_assignment_pinned()
    {
        SitarRender.PhysicsClass    .Should().Be(BseInstrumentEntry.PhysicsPluckedString, Reason("sitar-physics-drift"));
        VeenaRender.PhysicsClass    .Should().Be(BseInstrumentEntry.PhysicsPluckedString, Reason("veena-physics-drift"));
        TanpuraRender.PhysicsClass  .Should().Be(BseInstrumentEntry.PhysicsDroneString,   Reason("tanpura-physics-drift"));
        TablaRender.PhysicsClass    .Should().Be(BseInstrumentEntry.PhysicsBandedBar,     Reason("tabla-physics-drift"));
        MridangamRender.PhysicsClass.Should().Be(BseInstrumentEntry.PhysicsBandedBar,     Reason("mridangam-physics-drift"));
        BansuriRender.PhysicsClass  .Should().Be(BseInstrumentEntry.PhysicsWoodwindPipe,  Reason("bansuri-physics-drift"));
    }

    // ── Env-gated facts ─────────────────────────────────

    [Fact]
    public void G_BSE_IR_4_sitar_render_produces_signed_receipt()
    {
        if (!Active) return;
        var (r, pcm) = SitarRender.Render(220.0, 0.5, D, E, N, seed: 7L);
        r.SignatureHex.Should().NotBeNullOrEmpty(Reason("sitar-sig-empty"));
        pcm.Length.Should().BeGreaterThan(0, Reason("sitar-pcm-empty"));
    }

    [Fact]
    public void G_BSE_IR_5_veena_render_produces_signed_receipt()
    {
        if (!Active) return;
        var (r, pcm) = VeenaRender.Render(196.0, 0.5, D, E, N, seed: 7L);
        r.SignatureHex.Should().NotBeNullOrEmpty(Reason("veena-sig-empty"));
        pcm.Length.Should().BeGreaterThan(0, Reason("veena-pcm-empty"));
    }

    [Fact]
    public void G_BSE_IR_6_tanpura_render_uses_drone_decay_default()
    {
        if (!Active) return;
        TanpuraRender.DroneDecay.Should().BeGreaterThan(0.999, Reason("drone-decay-too-low"));
        var (r, pcm) = TanpuraRender.Render(146.83, 1.0, D, E, N, seed: 7L);
        r.DecayPerSample.Should().Be(TanpuraRender.DroneDecay, Reason("decay-not-applied"));
        r.SignatureHex.Should().NotBeNullOrEmpty(Reason("tanpura-sig-empty"));
        pcm.Length.Should().BeGreaterThan(0, Reason("tanpura-pcm-empty"));
    }

    [Fact]
    public void G_BSE_IR_7_tabla_render_produces_banded_bar_receipt()
    {
        if (!Active) return;
        var (r, pcm) = TablaRender.Render(220.0, 0.4, D, E, N, seed: 7L);
        r.SignatureHex.Should().NotBeNullOrEmpty(Reason("tabla-sig-empty"));
        r.InstrumentTag.Should().Be(TablaRender.KernelPreset, Reason("tabla-tag-mismatch-in-receipt"));
        pcm.Length.Should().BeGreaterThan(0, Reason("tabla-pcm-empty"));
    }

    [Fact]
    public void G_BSE_IR_8_mridangam_render_produces_banded_bar_receipt()
    {
        if (!Active) return;
        var (r, pcm) = MridangamRender.Render(200.0, 0.4, D, E, N, seed: 7L);
        r.SignatureHex.Should().NotBeNullOrEmpty(Reason("mridangam-sig-empty"));
        r.InstrumentTag.Should().Be(MridangamRender.KernelPreset, Reason("mridangam-tag-mismatch-in-receipt"));
        pcm.Length.Should().BeGreaterThan(0, Reason("mridangam-pcm-empty"));
    }

    [Fact]
    public void G_BSE_IR_9_bansuri_render_throws_deferred_reason()
    {
        if (!Active) return;
        Action act = () => BansuriRender.Render(440.0, 0.5, D, E, N);
        act.Should().Throw<NotSupportedException>()
           .WithMessage($"*{BansuriRender.DeferReason}*",
               Reason("bansuri-render-not-deferred"));
    }

    [Fact]
    public void G_BSE_IR_10_deterministic_two_calls_same_pcm()
    {
        if (!Active) return;
        var (_, pcm1) = SitarRender.Render(220.0, 0.25, D, E, N, seed: 13L);
        var (_, pcm2) = SitarRender.Render(220.0, 0.25, D, E, N, seed: 13L);
        pcm1.Should().Equal(pcm2, Reason("sitar-non-deterministic-pcm"));
    }

    [Fact]
    public void G_BSE_IR_11_different_seeds_diverge()
    {
        if (!Active) return;
        var (_, pcmA) = SitarRender.Render(220.0, 0.25, D, E, N, seed: 1L);
        var (_, pcmB) = SitarRender.Render(220.0, 0.25, D, E, N, seed: 2L);
        pcmA.Should().NotEqual(pcmB, Reason("sitar-seed-collision"));
    }
}
