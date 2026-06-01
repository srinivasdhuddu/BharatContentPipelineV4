// Bharat Cinema OS · Tier 2.6 · Per-instrument render classes.
//
// Six lock-frozen instrument facades, one static class each, mapping
// onto the kernel + signer that owns the physics. Each class exposes
// `InstrumentTag` + `PhysicsClass` + `Ns` constants and a `Render`
// method returning the kernel's signed receipt + raw PCM bytes.
//
// All randomness comes from caller-supplied `seed`. No DateTime, no
// platform RNG. Bansuri (woodwind-pipe) is locked-deferred: Render
// throws with reason `bansuri-woodwind-pipe-deferred-to-v1.1`.
//
// Reason-trace Ns family: `cinema.bse.instrument.<name>`.

namespace SharedLibrary.Intelligence.Bse.V1.Bank.Instruments;

using System;
using System.Numerics;
using SharedLibrary.Intelligence.Bse.V1;
using SharedLibrary.Intelligence.Bse.V1.Waveguide;

public static class SitarRender
{
    public const string Ns            = "cinema.bse.instrument.sitar";
    public const string InstrumentTag = WaveguideInstrumentTag.Sitar;
    public const string PhysicsClass  = BseInstrumentEntry.PhysicsPluckedString;

    public static (WaveguideStringSample Receipt, byte[] PcmBytes) Render(
        double fundamentalHz,
        double durationSeconds,
        BigInteger d, BigInteger eExp, BigInteger n,
        int sampleRateHz   = KarplusStrongStringKernel.DefaultSampleRateHz,
        double decay       = KarplusStrongStringKernel.DefaultDecay,
        long seed          = 4242L)
    {
        var (receipt, pcm) = KarplusStrongStringKernel.Bundle(
            InstrumentTag, fundamentalHz, durationSeconds, sampleRateHz, decay, seed);
        var signed = KarplusStrongStringKernel.Sign(receipt, d, eExp, n);
        return (signed, pcm);
    }
}

public static class VeenaRender
{
    public const string Ns            = "cinema.bse.instrument.veena";
    public const string InstrumentTag = WaveguideInstrumentTag.Veena;
    public const string PhysicsClass  = BseInstrumentEntry.PhysicsPluckedString;

    public static (WaveguideStringSample Receipt, byte[] PcmBytes) Render(
        double fundamentalHz,
        double durationSeconds,
        BigInteger d, BigInteger eExp, BigInteger n,
        int sampleRateHz   = KarplusStrongStringKernel.DefaultSampleRateHz,
        double decay       = KarplusStrongStringKernel.DefaultDecay,
        long seed          = 4242L)
    {
        var (receipt, pcm) = KarplusStrongStringKernel.Bundle(
            InstrumentTag, fundamentalHz, durationSeconds, sampleRateHz, decay, seed);
        var signed = KarplusStrongStringKernel.Sign(receipt, d, eExp, n);
        return (signed, pcm);
    }
}

public static class TanpuraRender
{
    public const string Ns            = "cinema.bse.instrument.tanpura";
    public const string InstrumentTag = WaveguideInstrumentTag.Tanpura;
    public const string PhysicsClass  = BseInstrumentEntry.PhysicsDroneString;

    // Tanpura: longer sustain → push decay closer to 1.0 but inside bounds.
    public const double DroneDecay = 0.9995;

    public static (WaveguideStringSample Receipt, byte[] PcmBytes) Render(
        double fundamentalHz,
        double durationSeconds,
        BigInteger d, BigInteger eExp, BigInteger n,
        int sampleRateHz   = KarplusStrongStringKernel.DefaultSampleRateHz,
        double decay       = DroneDecay,
        long seed          = 4242L)
    {
        var (receipt, pcm) = KarplusStrongStringKernel.Bundle(
            InstrumentTag, fundamentalHz, durationSeconds, sampleRateHz, decay, seed);
        var signed = KarplusStrongStringKernel.Sign(receipt, d, eExp, n);
        return (signed, pcm);
    }
}

public static class TablaRender
{
    public const string Ns            = "cinema.bse.instrument.tabla";
    public const string InstrumentTag = WaveguideInstrumentTag.Tabla;
    public const string PhysicsClass  = BseInstrumentEntry.PhysicsBandedBar;
    public const string KernelPreset  = "tabla";

    public static (BandedBarSample Receipt, byte[] PcmBytes) Render(
        double fundamentalHz,
        double durationSeconds,
        BigInteger d, BigInteger eExp, BigInteger n,
        int sampleRateHz = BandedWaveguideBarKernel.DefaultSampleRateHz,
        long seed        = 4242L)
    {
        var (receipt, pcm) = BandedWaveguideBarKernel.Bundle(
            KernelPreset, fundamentalHz, durationSeconds, sampleRateHz, seed);
        var signed = BandedWaveguideBarKernel.Sign(receipt, d, eExp, n);
        return (signed, pcm);
    }
}

public static class MridangamRender
{
    public const string Ns            = "cinema.bse.instrument.mridangam";
    public const string InstrumentTag = WaveguideInstrumentTag.Mridangam;
    public const string PhysicsClass  = BseInstrumentEntry.PhysicsBandedBar;
    public const string KernelPreset  = "mridangam";

    public static (BandedBarSample Receipt, byte[] PcmBytes) Render(
        double fundamentalHz,
        double durationSeconds,
        BigInteger d, BigInteger eExp, BigInteger n,
        int sampleRateHz = BandedWaveguideBarKernel.DefaultSampleRateHz,
        long seed        = 4242L)
    {
        var (receipt, pcm) = BandedWaveguideBarKernel.Bundle(
            KernelPreset, fundamentalHz, durationSeconds, sampleRateHz, seed);
        var signed = BandedWaveguideBarKernel.Sign(receipt, d, eExp, n);
        return (signed, pcm);
    }
}

public static class BansuriRender
{
    public const string Ns            = "cinema.bse.instrument.bansuri";
    public const string InstrumentTag = WaveguideInstrumentTag.Bansuri;
    public const string PhysicsClass  = BseInstrumentEntry.PhysicsWoodwindPipe;
    public const string DeferReason   = "bansuri-woodwind-pipe-deferred-to-v1.1";

    public static void Render(
        double fundamentalHz,
        double durationSeconds,
        BigInteger d, BigInteger eExp, BigInteger n,
        int sampleRateHz = 48000,
        long seed        = 4242L)
        => throw new NotSupportedException($"{Ns}|{DeferReason}");
}
