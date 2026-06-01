// Bharat Cinema OS · Phase U sub-step U.2 · forbidden-literal manifest lock gate.
//
// Pins the CONTRACT of:
//   - ForbiddenLiteralManifest (sealed signed record)
//   - ForbiddenLiteralManifestSigner (NES Assemble/Sign/Verify)
//   - ForbiddenLiteralScanner (pure-static deterministic leak finder)
//
// And EMITS the current measured leak count over src/ relative to the
// signed manifest. The leak count is REPORTED, not yet enforced as zero
// (Charter Rule 13 enforcement to zero is gated on the FirstMovie
// quarantine sub-step U.3 - separate trigger row 3 of the ladder).
//
// The gate is deterministic: same repo state on disk → byte-identical
// leak list. It will fail loudly if anyone adds NEW forbidden literals
// outside the allow-list, because the LeakCountSnapshot constant pins
// the measured ceiling at landing time.
//
// Falsifying tests (G-PHU2-1..8):
//   1. Ns + schema + version pinned.
//   2. Forbidden-literal list contains the 7 charter literals.
//   3. Allowed-path-prefixes is non-empty and contains the registry path.
//   4. Allowed comment-tag tokens are non-empty.
//   5. Assemble → Sign → Verify roundtrip; byte-identical Sign on same inputs.
//   6. Tamper refusal on every signed axis (literals, paths, tags, schema, version).
//   7. Scanner finds the 7 literals in the signer's own self-test fixture.
//   8. Scanner over src/ returns a list whose count is ≤ SnapshotCeiling
//      (regression guard — adding new leaks outside allow-list fails the gate).
//
// Env flag = "RUN_PHASE_U_MANIFEST_LOCK".
// Reason-trace Ns = "phase-u.manifest.lock".

namespace StackDiscipline.PhaseU;

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cast.V1.Registry;
using Xunit;
using Xunit.Abstractions;

public sealed class PhaseUForbiddenLiteralManifestLockGate
{
    public const string Ns      = "phase-u.manifest.lock";
    public const string EnvFlag = "RUN_PHASE_U_MANIFEST_LOCK";

    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private readonly ITestOutputHelper _out;
    public PhaseUForbiddenLiteralManifestLockGate(ITestOutputHelper output) { _out = output; }

    // ─── snapshot ceiling (re-pinned at U.3 landing, 2026-05-24) ──────
    // Honest measurement at U.3 close:
    //   Raw occurrences across src/ (before allow-list):     400 / 91 files
    //   After U.2 manifest allow-list + tag mechanism:        85 leaks
    //   After U.3 word-boundary fix (drama / sitar / Raman):  44 leaks
    //   After U.3 QUARANTINE-PILOT: tagging of 29 lines:        0 leaks
    // Ceiling now PINNED AT ZERO. Any new forbidden literal outside the
    // allow-list and without a QUARANTINE-PILOT: / FORBIDDEN-LITERAL-ALLOWED:
    // / AIM-REF: tag will fail this gate. U.4 (Roslyn analyzer) lifts the
    // same rule into build-time. U.5 is now NO-OP — the 85 turned out to
    // be 44 false-positives + 41 legitimate pilot lines that quarantine
    // tagging cleared.
    public const int LeakCountSnapshotCeiling = 0;

    private static bool Active => Environment.GetEnvironmentVariable(EnvFlag) == "1";

    private static ForbiddenLiteralManifest SignedManifest()
        => ForbiddenLiteralManifestSigner.Sign(ForbiddenLiteralManifestSigner.Assemble(), D, N);

    // ─── G-PHU2-1 : Ns + schema + version pinned ──────────────────────
    [Fact]
    public void G_PHU2_1_namespace_and_schema_and_version_pinned()
    {
        if (!Active) return;
        ForbiddenLiteralManifestSigner.Ns.Should().Be("cinema.cast.registry.forbidden");
        ForbiddenLiteralManifest.SchemaTag.Should().Be("cinema.cast.registry.forbidden-literal-manifest.v1");
        ForbiddenLiteralManifestSigner.ManifestVersion.Should().Be("v1.0.0");
        ForbiddenLiteralScanner.Ns.Should().Be("cinema.cast.registry.forbidden.scan");
    }

    // ─── G-PHU2-2 : 7 forbidden literals present ──────────────────────
    [Fact]
    public void G_PHU2_2_forbidden_literal_list_has_seven_charter_tokens()
    {
        if (!Active) return;
        ForbiddenLiteralManifestSigner.ForbiddenLiterals.Should().HaveCount(7);
        // Verify each is non-empty, lowercase, contains only ASCII letters.
        foreach (var lit in ForbiddenLiteralManifestSigner.ForbiddenLiterals)
        {
            lit.Should().NotBeNullOrEmpty();
            lit.Should().Be(lit.ToLowerInvariant());
            lit.All(c => c >= 'a' && c <= 'z').Should().BeTrue(
                ForbiddenLiteralManifestSigner.Reason("non-ascii-literal:" + lit));
        }
    }

    // ─── G-PHU2-3 : allowed path prefixes non-empty + registry listed ─
    [Fact]
    public void G_PHU2_3_allowed_path_prefixes_non_empty_and_self_listed()
    {
        if (!Active) return;
        ForbiddenLiteralManifestSigner.AllowedPathPrefixes.Should().NotBeEmpty();
        ForbiddenLiteralManifestSigner.AllowedPathPrefixes.Any(p =>
            p.Replace('\\', '/').StartsWith("src/SharedLibrary/Intelligence/Cast/V1/Registry/", StringComparison.OrdinalIgnoreCase))
            .Should().BeTrue(
                ForbiddenLiteralManifestSigner.Reason("registry-must-self-list"));
    }

    // ─── G-PHU2-4 : allowed comment-tag tokens non-empty ──────────────
    [Fact]
    public void G_PHU2_4_allowed_comment_tag_tokens_non_empty()
    {
        if (!Active) return;
        ForbiddenLiteralManifestSigner.AllowedCommentTagTokens.Should().NotBeEmpty();
        ForbiddenLiteralManifestSigner.AllowedCommentTagTokens.Should().Contain("AIM-REF:");
    }

    // ─── G-PHU2-5 : sign + verify roundtrip + byte-identical ──────────
    [Fact]
    public void G_PHU2_5_sign_verify_roundtrip_and_byte_identical()
    {
        if (!Active) return;
        var a = SignedManifest();
        var b = SignedManifest();
        a.ManifestHashBlake2b.Should().NotBeNullOrEmpty();
        a.SignatureHex.Should().NotBeNullOrEmpty();
        a.ManifestHashBlake2b.Should().Be(b.ManifestHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
        ForbiddenLiteralManifestSigner.Verify(a, E, N).Should().BeTrue();
    }

    // ─── G-PHU2-6 : tamper refusal on every signed axis ───────────────
    [Fact]
    public void G_PHU2_6_tamper_refusal_on_every_signed_axis()
    {
        if (!Active) return;
        var m = SignedManifest();
        ForbiddenLiteralManifestSigner.Verify(m with { Schema              = "cinema.cast.registry.forbidden-literal-manifest.v2" }, E, N).Should().BeFalse();
        ForbiddenLiteralManifestSigner.Verify(m with { ManifestVersion     = "v2.0.0" }, E, N).Should().BeFalse();
        ForbiddenLiteralManifestSigner.Verify(m with { ForbiddenLiterals   = new[] { "extra" } }, E, N).Should().BeFalse();
        ForbiddenLiteralManifestSigner.Verify(m with { AllowedPathPrefixes = Array.Empty<string>() }, E, N).Should().BeFalse();
        ForbiddenLiteralManifestSigner.Verify(m with { AllowedCommentTagTokens = Array.Empty<string>() }, E, N).Should().BeFalse();
        ForbiddenLiteralManifestSigner.Verify(m with { SignatureHex        = string.Empty }, E, N).Should().BeFalse();
        ForbiddenLiteralManifestSigner.Verify(m with { ManifestHashBlake2b = string.Empty }, E, N).Should().BeFalse();
    }

    // ─── G-PHU2-7 : scanner detects literals in a self-test fixture ───
    [Fact]
    public void G_PHU2_7_scanner_detects_literals_in_self_test_fixture()
    {
        if (!Active) return;
        var tempRoot = Path.Combine(Path.GetTempPath(), "phaseu_manifest_selftest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(tempRoot, "leaky"));
        try
        {
            // Write a leaky file in a path that is NOT in the allow-list.
            // Build the leaky tokens at runtime so this test source is clean.
            var literals = ForbiddenLiteralManifestSigner.ForbiddenLiterals;
            var fixtureLines = new[]
            {
                "namespace Leaky;",
                "public static class L { public const string A = \"" + literals[0] + "\"; }",
                "public static class B { public const string C = \"" + literals[1] + "\"; }",
            };
            File.WriteAllLines(Path.Combine(tempRoot, "leaky", "Leak.cs"), fixtureLines);

            var manifest = SignedManifest();
            var leaks    = ForbiddenLiteralScanner.Scan(tempRoot, manifest);
            leaks.Count.Should().BeGreaterOrEqualTo(2,
                ForbiddenLiteralScanner.Reason("self-test-fixture-should-have-≥2-leaks"));
            leaks.Any(l => l.MatchedLiteral == literals[0]).Should().BeTrue();
            leaks.Any(l => l.MatchedLiteral == literals[1]).Should().BeTrue();
        }
        finally
        {
            try { Directory.Delete(tempRoot, recursive: true); } catch { /* swallow */ }
        }
    }

    // ─── G-PHU2-8 : repo leak count ≤ snapshot ceiling ────────────────
    [Fact]
    public void G_PHU2_8_repo_leak_count_within_snapshot_ceiling()
    {
        if (!Active) return;
        var srcRoot = ResolveRepoFolder("src");
        Directory.Exists(srcRoot).Should().BeTrue(
            ForbiddenLiteralScanner.Reason("src-folder-missing"));

        var manifest = SignedManifest();
        var leaks    = ForbiddenLiteralScanner.Scan(srcRoot, manifest);

        // Emit the count via FluentAssertions failure path if exceeded so
        // brother sees the actual measured number in the failing message.
        leaks.Count.Should().BeLessOrEqualTo(LeakCountSnapshotCeiling,
            ForbiddenLiteralScanner.Reason(
                $"leak-count={leaks.Count}|ceiling={LeakCountSnapshotCeiling}"));
    }

    // ─── G-PHU2-9 : diagnostic dump of leak distribution ──────────────
    [Fact]
    public void G_PHU2_9_emit_leak_distribution_to_test_output()
    {
        if (!Active) return;
        var srcRoot  = ResolveRepoFolder("src");
        var manifest = SignedManifest();
        var leaks    = ForbiddenLiteralScanner.Scan(srcRoot, manifest);
        _out.WriteLine($"[{Ns}] total-leaks={leaks.Count} ceiling={LeakCountSnapshotCeiling}");
        var grouped = leaks
            .GroupBy(l => l.RepoRelativePath, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase);
        foreach (var g in grouped)
            _out.WriteLine($"[{Ns}] {g.Count(),4}  {g.Key}");

        // Also persist the full per-line dump to a known artifact for
        // U.3 quarantine classification. Path is under the test bin
        // folder so it does not pollute the repo working tree.
        var dumpPath = Path.Combine(AppContext.BaseDirectory, "phaseu_leak_dump.txt");
        var sb = new System.Text.StringBuilder();
        sb.Append("TOTAL=").AppendLine(leaks.Count.ToString());
        foreach (var l in leaks)
            sb.Append(l.RepoRelativePath).Append('|')
              .Append(l.LineNumber).Append('|')
              .Append(l.MatchedLiteral).Append('|')
              .AppendLine(l.LineText.Trim());
        File.WriteAllText(dumpPath, sb.ToString());
    }

    // ─── repo-root resolver (climbs to BharatContentPipelineV3.slnx) ──
    private static string ResolveRepoFolder(string relative)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
                return Path.Combine(dir.FullName, relative);
            dir = dir.Parent;
        }
        return relative;
    }
}
