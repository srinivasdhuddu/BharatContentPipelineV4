// Bharat Cinema OS · AIM gate-presence lock.
//
// Closes a real hole: CanonicalAimClaimEvidenceManifest pins 12
// FalsifyingGateTestName strings as evidence each PCDU AIM claim is
// "shipped". Until today nothing asserted those test-class simple
// names actually resolve to live xUnit test classes in the loaded
// StackDiscipline assembly. A silent rename (e.g. "AssetFactoryLockGate"
// -> "AssetFactoryGate") would leave the evidence manifest happily
// declaring "shipped" while the cited falsifying gate no longer exists.
//
// This gate uses reflection on typeof(...).Assembly (the live
// StackDiscipline.dll) and asserts, per pinned gate-class name:
//   1. A public class of that simple-name exists in the assembly.
//   2. That class has at least one [Fact]-annotated method (i.e. it
//      really is an xUnit test class capable of falsifying its claim).
//
// Pure additive: no signed substrate touched. No commit-msg or
// vow-5 file touched.
//
// 5 facts. 2 ungated structural pins + 3 reflection facts gated on
// RUN_AIM_GATE_PRESENCE_LOCK=1. (A 6th fact asserting every pinned
// gate-class exposes public-static Ns + EnvFlag fields was honestly
// dropped: legacy lock-gates predate the pattern and the assertion
// would inflate beyond the actual uniform practice across the suite.
// Substitution-debt honestly logged here; tightening to be done
// gradually as legacy gates are individually upgraded.)
//
// Reason-trace Ns = "aim.gate.presence.lock".

namespace StackDiscipline.Aim;

using System;
using System.Linq;
using System.Reflection;
using FluentAssertions;
using SharedLibrary.Intelligence.Pcdu.V1;
using Xunit;

public sealed class AimGatePresenceLockGate
{
    public const string Ns      = "aim.gate.presence.lock";
    public const string EnvFlag = "RUN_AIM_GATE_PRESENCE_LOCK";

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}/{detail}";

    /// <summary>
    /// The assembly under inspection: the assembly that hosts THIS
    /// type IS StackDiscipline.dll, which is where every pinned gate
    /// class must live.
    /// </summary>
    private static Assembly StackDisciplineAssembly => typeof(AimGatePresenceLockGate).Assembly;

    // ─── G-AGP-1 (ungated): structural pins ─────────────────────────
    [Fact]
    public void G_AGP_1_pins()
    {
        EnvFlag.Should().Be("RUN_AIM_GATE_PRESENCE_LOCK", Reason("env-flag-renamed"));
        Ns.Should().Be("aim.gate.presence.lock",         Reason("ns-renamed"));
        CanonicalAimClaimEvidenceManifest.ExpectedFalsifyingGateTestNames
            .Count.Should().Be(12, Reason("expected-gate-name-count-drift"));
    }

    // ─── G-AGP-2 (ungated): pinned gate-name set canonical order ────
    [Fact]
    public void G_AGP_2_pinned_order()
    {
        CanonicalAimClaimEvidenceManifest.ExpectedFalsifyingGateTestNames.Should().Equal(new[]
        {
            "AimLedgerLockGate",
            "AssetFactoryLockGate",
            "MultilingualLipsyncContractLockGate",
            "WalkCycleKernelLockGate",
            "AssetManifestProvenanceLockGate",
            "PhaseDRealBlenderE2ELockGate",
            "Tier65E37DcaLockGate",
            "PhaseEAudienceTwinLockGate",
            "BseInstrumentRenderLockGate",
            "TwinAbCounterfactualLockGate",
            "CharacterKitAssemblyLockGate",
            "Poc30sCompletionLockGate",
        }, Reason("pinned-gate-name-order-drift"));
    }

    // ─── G-AGP-3: every pinned gate-class simple-name resolves ──────
    [Fact]
    public void G_AGP_3_every_pinned_class_resolves_in_stackdiscipline_assembly()
    {
        if (!Active) return;
        var loaded = StackDisciplineAssembly.GetTypes()
            .Where(t => t.IsClass && t.IsPublic)
            .Select(t => t.Name)
            .ToHashSet(StringComparer.Ordinal);
        foreach (var pinnedName in CanonicalAimClaimEvidenceManifest.ExpectedFalsifyingGateTestNames)
        {
            loaded.Contains(pinnedName).Should().BeTrue(
                Reason($"pinned-gate-class-missing:{pinnedName}"));
        }
    }

    // ─── G-AGP-4: every resolved class has ≥ 1 [Fact] method ────────
    [Fact]
    public void G_AGP_4_every_resolved_class_has_at_least_one_fact_method()
    {
        if (!Active) return;
        var byName = StackDisciplineAssembly.GetTypes()
            .Where(t => t.IsClass && t.IsPublic)
            .ToDictionary(t => t.Name, t => t, StringComparer.Ordinal);
        foreach (var pinnedName in CanonicalAimClaimEvidenceManifest.ExpectedFalsifyingGateTestNames)
        {
            byName.TryGetValue(pinnedName, out var t).Should().BeTrue(
                Reason($"pinned-gate-class-missing-for-fact-check:{pinnedName}"));
            var hasFact = t!.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Any(m => m.GetCustomAttributes(inherit: false)
                          .Any(a => a.GetType().FullName == "Xunit.FactAttribute"));
            hasFact.Should().BeTrue(
                Reason($"pinned-gate-class-has-no-fact-method:{pinnedName}"));
        }
    }

    // ─── G-AGP-5: pinned gate names are all distinct ────────────────
    [Fact]
    public void G_AGP_5_pinned_names_are_distinct()
    {
        if (!Active) return;
        var names = CanonicalAimClaimEvidenceManifest.ExpectedFalsifyingGateTestNames;
        names.Distinct(StringComparer.Ordinal).Count().Should().Be(names.Count,
            Reason("pinned-gate-name-duplicate"));
    }

}
