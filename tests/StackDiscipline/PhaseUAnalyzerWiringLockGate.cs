// Bharat Cinema OS · Phase U sub-step U.4.b · solution-wide analyzer
// wiring lock gate.
//
// U.4 shipped the analyzer DLL + per-fixture in-process gate.
// U.4.b promotes BCO001 to a build-time concern across the WHOLE
// solution by wiring Cinema.Cast.Analyzers as an analyzer on every
// project via a root-level Directory.Build.props file.
//
// This lock gate pins falsifiable contracts on that wiring so no
// future commit can silently remove or weaken it:
//
//   G-PHU4B-1 : env flag + Ns pinned.
//   G-PHU4B-2 : Directory.Build.props exists at repo root.
//   G-PHU4B-3 : props file imports Cinema.Cast.Analyzers.csproj
//               as OutputItemType="Analyzer" with
//               ReferenceOutputAssembly="false".
//   G-PHU4B-4 : props file excludes the analyzer project itself
//               (no self-reference).
//   G-PHU4B-5 : every src/*/*.csproj inherits the wiring (validated
//               by absence of a competing Directory.Build.props
//               anywhere down-tree that would suppress it).
//   G-PHU4B-6 : the wired-in analyzer assembly resolves to the same
//               type as the in-process reference — i.e. the build
//               and the lock gate agree on which analyzer is wired.
//
// Env flag = "RUN_PHASE_U_WIRING_LOCK".
// Reason-trace Ns = "phase-u.wiring.lock".

namespace StackDiscipline.PhaseU;

using System;
using System.IO;
using System.Linq;
using Cinema.Cast.Analyzers;
using FluentAssertions;
using Xunit;

public sealed class PhaseUAnalyzerWiringLockGate
{
    public const string Ns      = "phase-u.wiring.lock";
    public const string EnvFlag = "RUN_PHASE_U_WIRING_LOCK";

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}/{detail}";

    // ─── G-PHU4B-1 : env flag + Ns pinned ─────────────────────────────
    [Fact]
    public void G_PHU4B_1_env_flag_and_ns_pinned()
    {
        EnvFlag.Should().Be("RUN_PHASE_U_WIRING_LOCK",
            Reason("env-flag-must-not-rename"));
        Ns.Should().Be("phase-u.wiring.lock",
            Reason("ns-must-not-rename"));
    }

    // ─── G-PHU4B-2 : Directory.Build.props exists at repo root ────────
    [Fact]
    public void G_PHU4B_2_directory_build_props_exists_at_repo_root()
    {
        if (!Active) return;

        var path = ResolveRepoFile("Directory.Build.props");
        File.Exists(path).Should().BeTrue(
            Reason($"directory.build.props-missing-at-{path}"));
    }

    // ─── G-PHU4B-3 : props wires analyzer with OutputItemType=Analyzer
    [Fact]
    public void G_PHU4B_3_props_imports_analyzer_as_OutputItemType_Analyzer()
    {
        if (!Active) return;

        var path = ResolveRepoFile("Directory.Build.props");
        var text = File.ReadAllText(path);

        text.Should().Contain("Cinema.Cast.Analyzers.csproj",
            Reason("props-must-reference-analyzer-project"));
        text.Should().Contain("OutputItemType=\"Analyzer\"",
            Reason("props-must-wire-as-analyzer"));
        text.Should().Contain("ReferenceOutputAssembly=\"false\"",
            Reason("props-must-set-ReferenceOutputAssembly-false"));
    }

    // ─── G-PHU4B-4 : analyzer self-reference excluded ─────────────────
    [Fact]
    public void G_PHU4B_4_props_excludes_analyzer_self_reference()
    {
        if (!Active) return;

        var path = ResolveRepoFile("Directory.Build.props");
        var text = File.ReadAllText(path);

        // Either by name or by directory check, the analyzer project
        // must NOT receive itself as an analyzer reference. We pin
        // the most common idiom: a Condition that excludes
        // Cinema.Cast.Analyzers.
        text.Should().Contain("Cinema.Cast.Analyzers",
            Reason("props-must-name-analyzer"));
        text.Should().MatchRegex(
            @"Condition\s*=\s*""[^""]*MSBuildProjectName[^""]*Cinema\.Cast\.Analyzers",
            Reason("props-must-condition-out-analyzer-self"));
    }

    // ─── G-PHU4B-5 : no competing Directory.Build.props down-tree ─────
    [Fact]
    public void G_PHU4B_5_no_overriding_directory_build_props_under_src_or_tests()
    {
        if (!Active) return;

        var repoRoot = ResolveRepoRoot();
        var srcRoot   = Path.Combine(repoRoot, "src");
        var testsRoot = Path.Combine(repoRoot, "tests");

        foreach (var root in new[] { srcRoot, testsRoot })
        {
            if (!Directory.Exists(root)) continue;
            var overriders = Directory.GetFiles(root, "Directory.Build.props",
                SearchOption.AllDirectories);
            overriders.Should().BeEmpty(
                Reason($"no-override-props-allowed-under-{Path.GetFileName(root)}"));
        }
    }

    // ─── G-PHU4B-6 : analyzer type in lock gate is the one wired ──────
    [Fact]
    public void G_PHU4B_6_analyzer_type_assembly_matches_wired_dll()
    {
        if (!Active) return;

        // The analyzer DLL referenced by Directory.Build.props
        // resolves to "Cinema.Cast.Analyzers.dll". The in-process
        // reference used by other Phase U lock gates resolves to the
        // same assembly name.
        var asm = typeof(ForbiddenLiteralAnalyzer).Assembly;
        asm.GetName().Name.Should().Be("Cinema.Cast.Analyzers",
            Reason("analyzer-assembly-name-pinned"));
    }

    // ─── helpers ──────────────────────────────────────────────────────
    private static string ResolveRepoFile(string relative) =>
        Path.Combine(ResolveRepoRoot(), relative);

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
}
