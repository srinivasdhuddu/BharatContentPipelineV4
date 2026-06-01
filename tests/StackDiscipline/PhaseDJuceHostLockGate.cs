// Bharat Cinema OS - Phase D5.5 - JUCE / native stk_bridge host
// lock gate.
//
// D5.5 ships the C++17 source tree for `stk_bridge.{dll,so,dylib}`
// at infra/native/stk_bridge/. This shared library is what the
// D5.3 P/Invoke surface (StkNativeBridge) loads at Live time.
//
// This gate is DETERMINISTIC — it does NOT require a C++ toolchain.
// It pins, by file presence and content invariants, that:
//
//   - the CMake project, header, sources and README all exist;
//   - the header declares both locked C-ABI exports under
//     `extern "C"`;
//   - the C++ kernel source contains the exact same SplitMix64 +
//     xorshift64* + delay-line magic constants and structural
//     literals as the C# D5.1 / D5.2 kernels (so a built artifact
//     would match the byte-tolerance band);
//   - the CMake target name is `stk_bridge`, with C++17 + SHARED
//     library + optional `BCP_STK_BRIDGE_WITH_JUCE` flag;
//   - the runtime native artifact is still ABSENT
//     (StkNativeBridge.IsNativeAvailable() == false) — mirrors the
//     D5.3-G10 "flip witness" pattern: brother runs CMake on a
//     host with a C++ compiler, drops the built dll/so on PATH,
//     and the Live suite PhaseDStkBridgeLiveTests becomes the
//     end-to-end byte-tolerance witness.
//
// Env flag = "RUN_PHASE_D_JUCE_HOST_LOCK".
// Reason-trace Ns = "phase-d.juce-host.lock".

namespace StackDiscipline.PhaseD;

using System;
using System.IO;
using FluentAssertions;
using SharedLibrary.Intelligence.Bse.Native.V1;
using Xunit;

public sealed class PhaseDJuceHostLockGate
{
    public const string Ns      = "phase-d.juce-host.lock";
    public const string EnvFlag = "RUN_PHASE_D_JUCE_HOST_LOCK";

    private static bool Active => Environment.GetEnvironmentVariable(EnvFlag) == "1";

    // ─── repo-root resolver ────────────────────────────────────
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        if (dir is null)
            throw new InvalidOperationException(
                $"{Ns}: cannot locate repo root (BharatContentPipelineV3.slnx not found above {AppContext.BaseDirectory})");
        return dir.FullName;
    }

    private static string Path_Cmake()    => Path.Combine(RepoRoot(), "infra", "native", "stk_bridge", "CMakeLists.txt");
    private static string Path_Header()   => Path.Combine(RepoRoot(), "infra", "native", "stk_bridge", "include", "stk_bridge.h");
    private static string Path_Cpp()      => Path.Combine(RepoRoot(), "infra", "native", "stk_bridge", "src", "stk_bridge.cpp");
    private static string Path_JuceCpp()  => Path.Combine(RepoRoot(), "infra", "native", "stk_bridge", "src", "juce_host.cpp");
    private static string Path_Readme()   => Path.Combine(RepoRoot(), "infra", "native", "stk_bridge", "README.md");

    // ─── G-D5_5-1 : namespace + Ns surface ─────────────────────
    [Fact]
    public void Gate01_Namespace_And_Ns_Are_Locked()
    {
        if (!Active) return;
        typeof(PhaseDJuceHostLockGate).Namespace.Should().Be("StackDiscipline.PhaseD");
        Ns.Should().Be("phase-d.juce-host.lock");
        EnvFlag.Should().Be("RUN_PHASE_D_JUCE_HOST_LOCK");
    }

    // ─── G-D5_5-2 : five native-tree files exist ───────────────
    [Fact]
    public void Gate02_All_Five_Native_Source_Files_Are_Present()
    {
        if (!Active) return;
        File.Exists(Path_Cmake()).Should().BeTrue($"{Ns}: CMakeLists.txt must exist at {Path_Cmake()}");
        File.Exists(Path_Header()).Should().BeTrue($"{Ns}: stk_bridge.h must exist at {Path_Header()}");
        File.Exists(Path_Cpp()).Should().BeTrue($"{Ns}: stk_bridge.cpp must exist at {Path_Cpp()}");
        File.Exists(Path_JuceCpp()).Should().BeTrue($"{Ns}: juce_host.cpp must exist at {Path_JuceCpp()}");
        File.Exists(Path_Readme()).Should().BeTrue($"{Ns}: README.md must exist at {Path_Readme()}");
    }

    // ─── G-D5_5-3 : CMake target + C++17 + SHARED + JUCE flag ──
    [Fact]
    public void Gate03_CMakeLists_Pins_Target_Standard_And_JuceFlag()
    {
        if (!Active) return;
        var s = File.ReadAllText(Path_Cmake());
        s.Should().Contain("project(stk_bridge",      $"{Ns}: CMake project must be named stk_bridge");
        s.Should().Contain("CXX_STANDARD 17",          $"{Ns}: must pin C++17");
        s.Should().Contain("add_library(stk_bridge SHARED",
                                                       $"{Ns}: must build SHARED stk_bridge target");
        s.Should().Contain("BCP_STK_BRIDGE_WITH_JUCE", $"{Ns}: must declare the optional JUCE realtime-monitor flag");
    }

    // ─── G-D5_5-4 : header declares both C-ABI exports ─────────
    [Fact]
    public void Gate04_Header_Declares_Both_C_Abi_Exports_Under_Extern_C()
    {
        if (!Active) return;
        var s = File.ReadAllText(Path_Header());
        s.Should().Contain("extern \"C\"",                 $"{Ns}: header must use extern \"C\" linkage");
        s.Should().Contain("stk_bridge_plucked_synth",    $"{Ns}: plucked entrypoint must be declared");
        s.Should().Contain("stk_bridge_banded_synth",     $"{Ns}: banded entrypoint must be declared");
        s.Should().Contain("STK_BRIDGE_API",               $"{Ns}: visibility macro must be declared");
    }

    // ─── G-D5_5-5 : SplitMix64 magic constants present ─────────
    [Fact]
    public void Gate05_Cpp_Contains_SplitMix64_Magic_Constants()
    {
        if (!Active) return;
        var s = File.ReadAllText(Path_Cpp());
        s.Should().Contain("0x9E3779B97F4A7C15", $"{Ns}: SplitMix64 golden ratio constant missing");
        s.Should().Contain("0xBF58476D1CE4E5B9", $"{Ns}: SplitMix64 mix-1 constant missing");
        s.Should().Contain("0x94D049BB133111EB", $"{Ns}: SplitMix64 mix-2 constant missing");
        s.Should().Contain("0xDEADBEEFCAFEF00D", $"{Ns}: zero-state fallback constant missing");
    }

    // ─── G-D5_5-6 : xorshift64* shifts + noise scaler ──────────
    [Fact]
    public void Gate06_Cpp_Contains_XorShift_Shifts_And_Noise_Scaler()
    {
        if (!Active) return;
        var s = File.ReadAllText(Path_Cpp());
        s.Should().Contain("state << 13", $"{Ns}: xorshift64* shift-left-13 missing");
        s.Should().Contain("state >> 7",  $"{Ns}: xorshift64* shift-right-7 missing");
        s.Should().Contain("state << 17", $"{Ns}: xorshift64* shift-left-17 missing");
        s.Should().Contain("9007199254740992.0", $"{Ns}: 2^53 noise scaling factor missing");
    }

    // ─── G-D5_5-7 : KS averaging filter + int16 clamp ──────────
    [Fact]
    public void Gate07_Cpp_Contains_KarplusStrong_Loop_And_Int16_Clamp()
    {
        if (!Active) return;
        var s = File.ReadAllText(Path_Cpp());
        s.Should().Contain("0.5 * decayPerSample",
                          $"{Ns}: Karplus-Strong averaging-filter coefficient (* 0.5 * decay) missing");
        s.Should().Contain("32767",
                          $"{Ns}: int16 full-scale clamp must be present");
        s.Should().Contain("clamp_to_i16",
                          $"{Ns}: int16 clamp helper symbol missing");
    }

    // ─── G-D5_5-8 : banded preset bank (tabla + mridangam) ─────
    [Fact]
    public void Gate08_Cpp_Contains_Banded_Preset_Bank_Tabla_And_Mridangam()
    {
        if (!Active) return;
        var s = File.ReadAllText(Path_Cpp());
        s.Should().Contain("\"tabla\"",     $"{Ns}: tabla preset key missing");
        s.Should().Contain("\"mridangam\"", $"{Ns}: mridangam preset key missing");
        s.Should().Contain("0.9985",        $"{Ns}: tabla mode-0 decay missing");
        s.Should().Contain("0.9982",        $"{Ns}: mridangam mode-0 decay missing");
        s.Should().Contain("2.01",          $"{Ns}: mridangam mode-1 ratio (2.01) missing");
        s.Should().Contain("5.04",          $"{Ns}: mridangam mode-4 ratio (5.04) missing");
    }

    // ─── G-D5_5-9 : both C exports defined + JUCE host is opt-in
    [Fact]
    public void Gate09_Cpp_Defines_Both_C_Exports_And_JuceHost_Is_OptIn()
    {
        if (!Active) return;
        var cpp = File.ReadAllText(Path_Cpp());
        cpp.Should().Contain("stk_bridge_plucked_synth", $"{Ns}: plucked export not defined in stk_bridge.cpp");
        cpp.Should().Contain("stk_bridge_banded_synth",  $"{Ns}: banded export not defined in stk_bridge.cpp");
        cpp.Should().Contain("extern \"C\" STK_BRIDGE_API",
                                                          $"{Ns}: C ABI export decoration missing");

        var juce = File.ReadAllText(Path_JuceCpp());
        juce.Should().Contain("#if defined(BCP_STK_BRIDGE_WITH_JUCE)",
                              $"{Ns}: juce_host.cpp must be guarded by BCP_STK_BRIDGE_WITH_JUCE so the core library has no JUCE dep");
    }

    // ─── G-D5_5-10 : honest pre-build state (flip witness) ─────
    // The native shared library MUST still be unbuilt and absent
    // from the runtime probe path. This gate mirrors the D5.3-G10
    // pattern: when brother runs `cmake --build` on a CMake host
    // and drops the produced dll/so on PATH/LD_LIBRARY_PATH, this
    // single assertion will flip — at which point the Live suite
    // PhaseDStkBridgeLiveTests becomes the end-to-end byte-
    // tolerance witness.
    [Fact]
    public void Gate10_Native_Library_Is_Still_Absent_From_Runtime_Probe()
    {
        if (!Active) return;
        StkNativeBridge.IsNativeAvailable().Should().BeFalse(
            $"{Ns}: stk_bridge.{{dll,so}} must NOT yet be present on the runtime probe path. " +
            "When you build and install it, this gate flips and the Live suite owns end-to-end validation.");
    }
}
