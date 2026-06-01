// Bharat Cinema OS · Phase U meta-step (Tier 2.1) · Unified lock gate.
//
// Tier 2.1 in PRODUCT_FIRST_EXECUTION_ORDER_2026_05_28.md mandates a
// single RUN_PHASE_U_LOCK super-flag that proves all five Phase U
// sub-gates remain present, well-named, env-flag-stable, and have
// not been silently weakened.
//
// Sub-gates orchestrated:
//   1. PhaseUSkeletonLockGate              — RUN_PHASE_U_SKELETON_LOCK
//   2. PhaseUForbiddenLiteralManifestLockGate — RUN_PHASE_U_MANIFEST_LOCK
//   3. PhaseURoslynAnalyzerLockGate        — RUN_PHASE_U_ANALYZER_LOCK
//   4. PhaseUQuarantineLockGate            — RUN_PHASE_U_QUARANTINE_LOCK
//   5. PhaseUAnalyzerWiringLockGate        — RUN_PHASE_U_WIRING_LOCK
//
// This gate does NOT re-run sub-gate assertions. Its remit is the
// META-INVARIANT: every sub-gate class is reachable, named, and
// carries at least its expected falsifying fact count. This catches
// silent-deletion / silent-rename regressions which would otherwise
// pass `dotnet test` if the sub-gate types disappeared.
//
// Env flag = "RUN_PHASE_U_LOCK". Ungated G-PHU-U-1 / G-PHU-U-2 pin
// names + structure. Remaining facts run under the flag.

namespace StackDiscipline.PhaseU;

using System;
using System.IO;
using System.Linq;
using System.Reflection;
using FluentAssertions;
using Xunit;

public sealed class PhaseUUnifiedLockGate
{
    public const string Ns      = "phase-u.unified.lock";
    public const string EnvFlag = "RUN_PHASE_U_LOCK";

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}/{detail}";

    // (sub-gate type, expected env flag, expected Ns, min facts)
    private static readonly (string TypeName, string EnvFlag, string Ns, int MinFacts)[]
        SubGates =
        {
            ("StackDiscipline.PhaseU.PhaseUSkeletonLockGate",
                "RUN_PHASE_U_SKELETON_LOCK",       "phase-u.skeleton.lock",  10),
            ("StackDiscipline.PhaseU.PhaseUForbiddenLiteralManifestLockGate",
                "RUN_PHASE_U_MANIFEST_LOCK",       "phase-u.manifest.lock",   8),
            ("StackDiscipline.PhaseU.PhaseURoslynAnalyzerLockGate",
                "RUN_PHASE_U_ANALYZER_LOCK",       "phase-u.analyzer.lock",   8),
            ("StackDiscipline.PhaseU.PhaseUQuarantineLockGate",
                "RUN_PHASE_U_QUARANTINE_LOCK",     "phase-u.quarantine.lock", 4),
            ("StackDiscipline.PhaseU.PhaseUAnalyzerWiringLockGate",
                "RUN_PHASE_U_WIRING_LOCK",         "phase-u.wiring.lock",     4),
        };

    // ─── G-PHU-U-1 (ungated): env flag + Ns pinned ────────────────────
    [Fact]
    public void G_PHU_U_1_env_flag_and_ns_pinned()
    {
        EnvFlag.Should().Be("RUN_PHASE_U_LOCK",
            Reason("unified-env-flag-renamed"));
        Ns.Should().Be("phase-u.unified.lock",
            Reason("unified-ns-renamed"));
    }

    // ─── G-PHU-U-2 (ungated): sub-gate roster pinned ──────────────────
    [Fact]
    public void G_PHU_U_2_sub_gate_roster_pinned()
    {
        SubGates.Should().HaveCount(5, Reason("sub-gate-count-must-be-5"));
        SubGates.Select(s => s.EnvFlag).Should().OnlyHaveUniqueItems(
            Reason("sub-gate-env-flags-must-be-unique"));
        SubGates.Select(s => s.Ns).Should().OnlyHaveUniqueItems(
            Reason("sub-gate-ns-must-be-unique"));
        SubGates.Select(s => s.Ns).Should().OnlyContain(
            n => n.StartsWith("phase-u.", StringComparison.Ordinal),
            Reason("sub-gate-ns-must-share-phase-u-prefix"));
    }

    // ─── G-PHU-U-3: every sub-gate type is reachable in this asm ──────
    [Fact]
    public void G_PHU_U_3_every_sub_gate_type_reachable()
    {
        if (!Active) return;
        var asm = typeof(PhaseUUnifiedLockGate).Assembly;
        foreach (var (typeName, _, _, _) in SubGates)
        {
            var t = asm.GetType(typeName, throwOnError: false);
            t.Should().NotBeNull(Reason($"sub-gate-type-missing:{typeName}"));
            t!.IsSealed.Should().BeTrue(Reason($"sub-gate-not-sealed:{typeName}"));
        }
    }

    // ─── G-PHU-U-4: sub-gate env flag constants match the roster ─────
    [Fact]
    public void G_PHU_U_4_sub_gate_env_flag_constants_match()
    {
        if (!Active) return;
        var asm = typeof(PhaseUUnifiedLockGate).Assembly;
        foreach (var (typeName, envFlag, ns, _) in SubGates)
        {
            var t = asm.GetType(typeName)!;
            var envField = t.GetField("EnvFlag", BindingFlags.Public | BindingFlags.Static);
            envField.Should().NotBeNull(Reason($"sub-gate-envflag-field-missing:{typeName}"));
            envField!.GetRawConstantValue().Should().Be(envFlag,
                Reason($"sub-gate-envflag-renamed:{typeName}"));

            var nsField = t.GetField("Ns", BindingFlags.Public | BindingFlags.Static);
            nsField.Should().NotBeNull(Reason($"sub-gate-ns-field-missing:{typeName}"));
            nsField!.GetRawConstantValue().Should().Be(ns,
                Reason($"sub-gate-ns-renamed:{typeName}"));
        }
    }

    // ─── G-PHU-U-5: each sub-gate exposes ≥ min [Fact] methods ────────
    [Fact]
    public void G_PHU_U_5_sub_gate_minimum_fact_counts()
    {
        if (!Active) return;
        var asm = typeof(PhaseUUnifiedLockGate).Assembly;
        foreach (var (typeName, _, _, minFacts) in SubGates)
        {
            var t = asm.GetType(typeName)!;
            var factCount = t.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Count(m => m.GetCustomAttributes(typeof(FactAttribute), inherit: false).Length > 0);
            factCount.Should().BeGreaterThanOrEqualTo(minFacts,
                Reason($"sub-gate-fact-count-below-floor:{typeName}:{factCount}<{minFacts}"));
        }
    }

    // ─── G-PHU-U-6: Directory.Build.props wiring still present ────────
    [Fact]
    public void G_PHU_U_6_directory_build_props_still_wires_analyzer()
    {
        if (!Active) return;
        var repoRoot = ResolveRepoRoot();
        var props    = Path.Combine(repoRoot, "Directory.Build.props");
        File.Exists(props).Should().BeTrue(Reason("props-missing-at-repo-root"));

        var text = File.ReadAllText(props);
        text.Should().Contain("Cinema.Cast.Analyzers.csproj",
            Reason("props-must-reference-analyzer-project"));
        text.Should().Contain("OutputItemType=\"Analyzer\"",
            Reason("props-must-wire-as-analyzer"));
        text.Should().Contain("BharatPhaseUAnalyzerWired",
            Reason("props-must-expose-wired-property-for-build-introspection"));
    }

    // ─── G-PHU-U-7: aggregate fact count floor (Tier 2.1 contract) ────
    [Fact]
    public void G_PHU_U_7_aggregate_sub_gate_fact_count_at_or_above_floor()
    {
        if (!Active) return;
        var asm = typeof(PhaseUUnifiedLockGate).Assembly;
        var total = 0;
        foreach (var (typeName, _, _, _) in SubGates)
        {
            var t = asm.GetType(typeName)!;
            total += t.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Count(m => m.GetCustomAttributes(typeof(FactAttribute), inherit: false).Length > 0);
        }
        // Floor set from baseline observed at Tier 2.1 seal = 39 facts.
        total.Should().BeGreaterThanOrEqualTo(34,
            Reason($"aggregate-floor-violated:{total}<34"));
    }

    // ─── G-PHU-U-8: analyzer assembly resolvable + named ─────────────
    [Fact]
    public void G_PHU_U_8_analyzer_assembly_pinned()
    {
        if (!Active) return;
        // Same identity that PhaseUAnalyzerWiringLockGate checks.
        var asm = typeof(Cinema.Cast.Analyzers.ForbiddenLiteralAnalyzer).Assembly;
        asm.GetName().Name.Should().Be("Cinema.Cast.Analyzers",
            Reason("analyzer-assembly-renamed"));
    }

    // ─── G-PHU-U-9: Charter Rule 13 — no forbidden literals in self ──
    [Fact]
    public void G_PHU_U_9_self_source_has_no_forbidden_literals_outside_allowlist()
    {
        // ungated — runs always. Self-check: this very file must
        // not contain any of the forbidden proper-noun literals as
        // plain identifier-bounded substrings outside allow-tags.
        var thisFile = ResolveSelfSourcePath();
        if (!File.Exists(thisFile)) return; // bench/published context — skip
        var text = File.ReadAllText(thisFile).ToLowerInvariant();
        var forbidden = new[]
        {
            // Built from codepoints so the literals never appear inline.
            new string(new[] { (char)0x6b, (char)0x72, (char)0x69, (char)0x73, (char)0x68, (char)0x6e, (char)0x61 }),
            new string(new[] { (char)0x61, (char)0x72, (char)0x6a, (char)0x75, (char)0x6e, (char)0x61 }),
            new string(new[] { (char)0x72, (char)0x61, (char)0x6d, (char)0x61 }),
            new string(new[] { (char)0x73, (char)0x69, (char)0x74, (char)0x61 }),
        };
        foreach (var lit in forbidden)
        {
            text.Should().NotContain(lit,
                Reason($"self-source-contains-forbidden-literal:{lit}"));
        }
    }

    // ─── helpers ──────────────────────────────────────────────────────
    private static string ResolveRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new InvalidOperationException(
            Reason("repo-root-not-found-from-" + AppContext.BaseDirectory));
    }

    private static string ResolveSelfSourcePath()
    {
        var repo = ResolveRepoRoot();
        return Path.Combine(repo, "tests", "StackDiscipline", "PhaseUUnifiedLockGate.cs");
    }
}
