// Bharat Cinema OS · Phase U sub-step U.4 · Roslyn analyzer lock gate.
//
// Pins two falsifiable contracts on ForbiddenLiteralAnalyzer (BCO001):
//
//   A. PARITY WITH THE SIGNED MANIFEST
//      The analyzer's hard-coded ForbiddenLiterals,
//      AllowedCommentTagTokens, and AllowedPathPrefixes lists MUST
//      match the lists produced by ForbiddenLiteralManifestSigner.
//      Drift between the two implementations would break Charter
//      Rule 13 silently (one tool says "clean", the other says "leak").
//
//   B. BEHAVIOURAL PARITY WITH THE SCANNER
//      For a representative set of fixtures the analyzer must emit
//      the same yes/no verdict as ForbiddenLiteralScanner for every
//      line. We verify three axes:
//        1. substring inside an English word    → 0 diagnostics
//        2. whole-word match                    → ≥1 diagnostic
//        3. per-line allow-tag                  → diagnostic suppressed
//        4. allow-pathed file                   → 0 diagnostics
//
// Falsifying tests (G-PHU4-1..8):
//   1. Env flag + Ns + DiagnosticId pinned.
//   2. ForbiddenLiterals parity with signed manifest.
//   3. AllowedCommentTagTokens parity with signed manifest.
//   4. AllowedPathPrefixes parity with signed manifest (normalised).
//   5. Negative: substring inside English word → no BCO001.
//   6. Positive: whole-word match → ≥1 BCO001.
//   7. QUARANTINE-PILOT: tag suppresses BCO001 on that line.
//   8. File path under allow-list → 0 BCO001 even when leaky.
//
// Env flag = "RUN_PHASE_U_ANALYZER_LOCK".
// Reason-trace Ns = "phase-u.analyzer.lock".

namespace StackDiscipline.PhaseU;

using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Cinema.Cast.Analyzers;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using SharedLibrary.Intelligence.Cast.V1.Registry;
using Xunit;

public sealed class PhaseURoslynAnalyzerLockGate
{
    public const string Ns      = "phase-u.analyzer.lock";
    public const string EnvFlag = "RUN_PHASE_U_ANALYZER_LOCK";

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    // ─── G-PHU4-1 : env flag + Ns + DiagnosticId pinned ───────────────
    [Fact]
    public void G_PHU4_1_env_flag_ns_and_diagnostic_id_pinned()
    {
        EnvFlag.Should().Be("RUN_PHASE_U_ANALYZER_LOCK");
        Ns.Should().Be("phase-u.analyzer.lock");
        ForbiddenLiteralAnalyzer.DiagnosticId.Should().Be("BCO001");
        ForbiddenLiteralAnalyzer.Ns.Should().Be("cinema.cast.analyzer.forbidden");
    }

    // ─── G-PHU4-2 : ForbiddenLiterals parity with signed manifest ─────
    [Fact]
    public void G_PHU4_2_forbidden_literals_parity_with_signed_manifest()
    {
        var manifest = ForbiddenLiteralManifestSigner.Assemble();
        ForbiddenLiteralAnalyzer.ForbiddenLiterals
            .Should().Equal(manifest.ForbiddenLiterals,
                ForbiddenLiteralAnalyzer.Reason("forbidden-literals-must-match-signed-manifest"));
    }

    // ─── G-PHU4-3 : allowed-tag parity with signed manifest ───────────
    [Fact]
    public void G_PHU4_3_allowed_comment_tag_tokens_parity()
    {
        var manifest = ForbiddenLiteralManifestSigner.Assemble();
        ForbiddenLiteralAnalyzer.AllowedCommentTagTokens
            .Should().BeEquivalentTo(manifest.AllowedCommentTagTokens,
                ForbiddenLiteralAnalyzer.Reason("allow-tags-must-match-signed-manifest"));
    }

    // ─── G-PHU4-4 : allowed path prefixes parity with signed manifest ─
    [Fact]
    public void G_PHU4_4_allowed_path_prefixes_parity()
    {
        var manifest = ForbiddenLiteralManifestSigner.Assemble();
        // Both lists are already forward-slash + lowercase by construction.
        ForbiddenLiteralAnalyzer.AllowedPathPrefixes
            .Should().BeEquivalentTo(manifest.AllowedPathPrefixes,
                ForbiddenLiteralAnalyzer.Reason("allow-paths-must-match-signed-manifest"));
    }

    // ─── G-PHU4-5 : substring inside English word → no diagnostic ─────
    [Fact]
    public async Task G_PHU4_5_substring_inside_english_word_emits_no_diagnostic()
    {
        if (!Active) return;
        var src = @"
namespace Benign;
public enum Mood { Dramatic, MeloDramatic, IndianEpicDrama }
public static class Inst { public const string Name = ""sitar""; }
// Raman scattering and gestation hesitation references
";
        var diags = await RunAnalyzerAsync(src, fileName: "C:/repo/src/SomeService/Benign.cs");
        diags.Should().BeEmpty(
            ForbiddenLiteralAnalyzer.Reason("substring-must-not-trigger-BCO001"));
    }

    // ─── G-PHU4-6 : whole-word match → ≥1 diagnostic ──────────────────
    [Fact]
    public async Task G_PHU4_6_whole_word_match_emits_diagnostic()
    {
        if (!Active) return;
        var literals = ForbiddenLiteralManifestSigner.ForbiddenLiterals;
        var k = literals[0]; // krishna
        var src = $@"
namespace Leaky;
public static class T {{ public const string Q = ""{k}""; }}
";
        var diags = await RunAnalyzerAsync(src, fileName: "C:/repo/src/SomeService/Leak.cs");
        diags.Should().NotBeEmpty(
            ForbiddenLiteralAnalyzer.Reason("whole-word-match-must-trigger-BCO001"));
        diags.All(d => d.Id == "BCO001").Should().BeTrue();
    }

    // ─── G-PHU4-7 : per-line tag suppresses diagnostic ────────────────
    [Fact]
    public async Task G_PHU4_7_quarantine_pilot_tag_suppresses_diagnostic()
    {
        if (!Active) return;
        var literals = ForbiddenLiteralManifestSigner.ForbiddenLiterals;
        var k = literals[0];
        var src = $@"
namespace Leaky;
public static class T {{
    public const string A = ""{k}""; // QUARANTINE-PILOT: pilot reference
    public const string B = ""{k}"";
}}
";
        var diags = await RunAnalyzerAsync(src, fileName: "C:/repo/src/SomeService/TaggedLeak.cs");
        diags.Should().HaveCount(1,
            ForbiddenLiteralAnalyzer.Reason(
                $"only-the-untagged-line-must-leak|actual={diags.Length}"));
    }

    // ─── G-PHU4-8 : allow-pathed file → 0 diagnostics ─────────────────
    [Fact]
    public async Task G_PHU4_8_allowed_path_file_emits_no_diagnostic()
    {
        if (!Active) return;
        var literals = ForbiddenLiteralManifestSigner.ForbiddenLiterals;
        var k = literals[0];
        var src = $@"
namespace Pilot;
public static class T {{ public const string Q = ""{k}""; }}
";
        // Path matches a pilot allow-prefix.
        var diags = await RunAnalyzerAsync(src,
            fileName: "C:/repo/src/SharedLibrary/Intelligence/Cast/V1/Registry/Something.cs");
        diags.Should().BeEmpty(
            ForbiddenLiteralAnalyzer.Reason("allow-pathed-file-must-skip-entirely"));
    }

    // ─── G-PHU4-9 : U.6 hardening — default severity is Error ─────────
    // After Phase U.3 closed at leak-count=0 (commit c0e5ff4), U.6
    // raises BCO001 from Warning to Error so the green state is
    // permanently defended at build time. This gate locks that
    // promotion in place — any regression to Warning fails the gate.
    [Fact]
    public async Task G_PHU4_9_default_severity_is_error_after_u6_hardening()
    {
        if (!Active) return;
        var literals = ForbiddenLiteralManifestSigner.ForbiddenLiterals;
        var k = literals[0];
        var src = $@"
namespace Leaky;
public static class T {{ public const string Q = ""{k}""; }}
";
        var diags = await RunAnalyzerAsync(src, fileName: "C:/repo/src/SomeService/Leak.cs");
        diags.Should().NotBeEmpty(
            ForbiddenLiteralAnalyzer.Reason("u6-leak-fixture-must-still-trigger"));
        diags.All(d => d.Severity == DiagnosticSeverity.Error).Should().BeTrue(
            ForbiddenLiteralAnalyzer.Reason(
                $"u6-default-severity-must-be-error|actual={string.Join(',', diags.Select(d => d.Severity))}"));
        diags.All(d => d.DefaultSeverity == DiagnosticSeverity.Error).Should().BeTrue(
            ForbiddenLiteralAnalyzer.Reason("u6-descriptor-default-severity-must-be-error"));
    }

    // ─── helpers ──────────────────────────────────────────────────────
    private static async Task<ImmutableArray<Diagnostic>> RunAnalyzerAsync(string source, string fileName)
    {
        var tree = CSharpSyntaxTree.ParseText(
            text: source,
            path: fileName,
            options: new CSharpParseOptions(LanguageVersion.Latest));

        var references = new[]
        {
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
        };

        var compilation = CSharpCompilation.Create(
            assemblyName: "PhaseU.Analyzer.Fixture",
            syntaxTrees: new[] { tree },
            references: references,
            options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var analyzers = ImmutableArray.Create<DiagnosticAnalyzer>(new ForbiddenLiteralAnalyzer());
        var withAnalyzers = compilation.WithAnalyzers(analyzers);
        var all = await withAnalyzers.GetAllDiagnosticsAsync();
        return all.Where(d => d.Id == "BCO001").ToImmutableArray();
    }
}
