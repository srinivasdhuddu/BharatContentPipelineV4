// Bharat Cinema OS - Phase D5.3 - StkNativeBridge.
//
// P/Invoke bridge to native C++ STK 5.0 wrappers (stk::Plucked,
// stk::BandedWG, stk::Mridangam) compiled as the shared library
// `stk_bridge` (Windows: stk_bridge.dll, Linux: libstk_bridge.so).
//
// D5.5 (JUCE host) ships the native build. UNTIL D5.5 lands the
// library is absent on this host and any native call throws
// DllNotFoundException — Live tests gate on RUN_REAL_STK=1 and
// honest-skip when the env flag is unset, matching the D4 Blender
// Live contract.
//
// The C++ contract (locked by this file):
//
//   int stk_bridge_plucked_synth(
//       const char* instrumentTag, double f0, double durSec,
//       int sampleRateHz, double decayPerSample, long long seed,
//       unsigned char* outPcm, int outCap, int* outLenBytes);
//
//   int stk_bridge_banded_synth(
//       const char* instrumentTag, double f0, double durSec,
//       int sampleRateHz, long long seed,
//       unsigned char* outPcm, int outCap, int* outLenBytes);
//
//   Returns 0 on success; non-zero error code on failure (caller
//   maps to InvalidOperationException with namespaced reason).
//   PCM out is 16-bit signed LE mono, length == outLenBytes.
//
// Reason-trace Ns = "rcos.bse.native.stk".

namespace SharedLibrary.Intelligence.Bse.Native.V1;

using System;
using System.Runtime.InteropServices;
using System.Text;

public static class StkNativeBridge
{
    public const string Ns          = "rcos.bse.native.stk";
    public const string LibraryName = "stk_bridge";

    // ─── extern surface (locked C ABI) ─────────────────────────

    [DllImport(LibraryName, EntryPoint = "stk_bridge_plucked_synth",
               CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    private static extern int stk_bridge_plucked_synth(
        [MarshalAs(UnmanagedType.LPStr)] string instrumentTag,
        double f0,
        double durSec,
        int    sampleRateHz,
        double decayPerSample,
        long   seed,
        [Out] byte[] outPcm,
        int    outCap,
        out int outLenBytes);

    [DllImport(LibraryName, EntryPoint = "stk_bridge_banded_synth",
               CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    private static extern int stk_bridge_banded_synth(
        [MarshalAs(UnmanagedType.LPStr)] string instrumentTag,
        double f0,
        double durSec,
        int    sampleRateHz,
        long   seed,
        [Out] byte[] outPcm,
        int    outCap,
        out int outLenBytes);

    // ─── managed wrappers ──────────────────────────────────────

    /// <summary>
    /// Synthesise plucked-string PCM via native STK
    /// <c>stk::Plucked</c>. Returns 16-bit signed LE mono bytes.
    /// Throws <see cref="DllNotFoundException"/> when native lib
    /// is absent; <see cref="InvalidOperationException"/> with
    /// namespaced reason on argument-validation or native-error.
    /// </summary>
    public static byte[] SynthPlucked(
        string instrumentTag,
        double fundamentalHz,
        double durationSeconds,
        int    sampleRateHz,
        double decayPerSample,
        long   seed)
    {
        ValidateCommon(instrumentTag, fundamentalHz, durationSeconds, sampleRateHz);
        int sampleCount = (int)Math.Round(sampleRateHz * durationSeconds, MidpointRounding.AwayFromZero);
        var buf = new byte[sampleCount * 2];
        int rc = stk_bridge_plucked_synth(
            instrumentTag, fundamentalHz, durationSeconds, sampleRateHz,
            decayPerSample, seed, buf, buf.Length, out int actualLen);
        if (rc != 0)
            throw new InvalidOperationException($"{Ns}|plucked-native-error|rc={rc}");
        if (actualLen != buf.Length)
            throw new InvalidOperationException(
                $"{Ns}|plucked-length-mismatch|expected={buf.Length}|actual={actualLen}");
        return buf;
    }

    /// <summary>
    /// Synthesise banded-bar (tabla/mridangam) PCM via native STK
    /// <c>stk::BandedWG</c> / <c>stk::Mridangam</c>. Returns 16-bit
    /// signed LE mono bytes. Throws as <see cref="SynthPlucked"/>.
    /// </summary>
    public static byte[] SynthBanded(
        string instrumentTag,
        double fundamentalHz,
        double durationSeconds,
        int    sampleRateHz,
        long   seed)
    {
        ValidateCommon(instrumentTag, fundamentalHz, durationSeconds, sampleRateHz);
        int sampleCount = (int)Math.Round(sampleRateHz * durationSeconds, MidpointRounding.AwayFromZero);
        var buf = new byte[sampleCount * 2];
        int rc = stk_bridge_banded_synth(
            instrumentTag, fundamentalHz, durationSeconds, sampleRateHz,
            seed, buf, buf.Length, out int actualLen);
        if (rc != 0)
            throw new InvalidOperationException($"{Ns}|banded-native-error|rc={rc}");
        if (actualLen != buf.Length)
            throw new InvalidOperationException(
                $"{Ns}|banded-length-mismatch|expected={buf.Length}|actual={actualLen}");
        return buf;
    }

    /// <summary>
    /// Probe whether the native <c>stk_bridge</c> library is loadable
    /// on this host. Returns true if any extern can resolve, false
    /// on <see cref="DllNotFoundException"/>. Honest probe — does not
    /// run any synthesis.
    /// </summary>
    public static bool IsNativeAvailable()
    {
        try
        {
            // Touch a no-op call: 1-sample buffer at minimum legal SR.
            var probe = new byte[2];
            _ = stk_bridge_plucked_synth(
                "probe", 440.0, 0.000020833 /* ~1 sample at 48k */,
                48000, 0.999, 0L, probe, probe.Length, out _);
            return true;
        }
        catch (DllNotFoundException)
        {
            return false;
        }
        catch (EntryPointNotFoundException)
        {
            return false;
        }
        catch
        {
            // Any other exception means the library DID load (else we
            // would have thrown DllNotFoundException before crossing
            // the P/Invoke boundary) — the native side just rejected
            // the probe call, which is fine for "is loadable" purposes.
            return true;
        }
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";

    private static void ValidateCommon(
        string instrumentTag, double fundamentalHz, double durationSeconds, int sampleRateHz)
    {
        if (string.IsNullOrWhiteSpace(instrumentTag))
            throw new InvalidOperationException($"{Ns}|instrument-tag-empty");
        if (double.IsNaN(fundamentalHz) || double.IsInfinity(fundamentalHz) || fundamentalHz <= 0.0)
            throw new InvalidOperationException($"{Ns}|fundamental-non-positive|{fundamentalHz}");
        if (double.IsNaN(durationSeconds) || double.IsInfinity(durationSeconds) || durationSeconds <= 0.0)
            throw new InvalidOperationException($"{Ns}|duration-non-positive|{durationSeconds}");
        if (sampleRateHz <= 0)
            throw new InvalidOperationException($"{Ns}|sample-rate-non-positive|{sampleRateHz}");
    }
}
