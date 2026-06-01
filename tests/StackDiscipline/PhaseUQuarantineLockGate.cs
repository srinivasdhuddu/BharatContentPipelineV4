// Bharat Cinema OS · Phase U sub-step U.3 · FirstMovie quarantine lock gate.
//
// Locks the QUARANTINE-PILOT: tagging step that closed Phase U.
// Pins three falsifiable contracts:
//   1. Scanner uses ASCII-letter word-boundary matching.
//      "dramatic" / "drama" / "IndianEpicDrama" / "Raman" must NOT
//      trigger the `rama` literal. "sitar" / "hesitation" must NOT
//      trigger the `sita` literal.
//   2. Whole-word matches still fire. "Krishna" inside quotes,
//      colons, parentheses, underscores, and at start/end of line.
//   3. The `QUARANTINE-PILOT:` allow-tag is honoured per-line:
//      a leaky line carrying the tag is skipped.
//   4. Repo-wide leak count is ZERO at U.3 close (regression floor).
//
// Falsifying tests (G-PHU3-1..6):
//   1. Env flag + Ns pinned.
//   2. Negative: drama / sitar / Raman do NOT leak.
//   3. Positive: bare-token / quoted / punctuated whole-word leaks.
//   4. QUARANTINE-PILOT: tag suppresses leak on that line only.
//   5. Repo leak count == 0 (the U.3 verdict).
//   6. Manifest's AllowedCommentTagTokens still contains QUARANTINE-PILOT:.
//
// Env flag = "RUN_PHASE_U_QUARANTINE_LOCK".
// Reason-trace Ns = "phase-u.quarantine.lock".

namespace StackDiscipline.PhaseU;

using System;
using System.IO;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Intelligence.Cast.V1.Registry;
using Xunit;

public sealed class PhaseUQuarantineLockGate
{
    public const string Ns      = "phase-u.quarantine.lock";
    public const string EnvFlag = "RUN_PHASE_U_QUARANTINE_LOCK";

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    // ─── G-PHU3-1 : env flag + Ns pinned ──────────────────────────────
    [Fact]
    public void G_PHU3_1_env_flag_and_ns_pinned()
    {
        EnvFlag.Should().Be("RUN_PHASE_U_QUARANTINE_LOCK");
        Ns.Should().Be("phase-u.quarantine.lock");
    }

    // ─── G-PHU3-2 : negative - substring inside English word ──────────
    [Fact]
    public void G_PHU3_2_substring_inside_english_word_must_not_leak()
    {
        if (!Active) return;
        var tempRoot = Path.Combine(Path.GetTempPath(), "phaseu_quarantine_neg_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(tempRoot, "leaky"));
        try
        {
            // None of these lines mention the forbidden tokens as whole
            // words. The scanner must return zero leaks for this fixture.
            var benign = new[]
            {
                "namespace Benign;",
                "public enum Mood { Dramatic, MeloDramatic, IndianEpicDrama }",
                "// scope drama and dramatic chiaroscuro and Raman scattering",
                "public const string Inst = \"sitar\"; // melody",
                "double hesitation = 0.5; // GestureHesitation reference",
                "// website hesitation and parasitical example",
            };
            File.WriteAllLines(Path.Combine(tempRoot, "leaky", "Benign.cs"), benign);

            var manifest = ForbiddenLiteralManifestSigner.Assemble();
            var leaks    = ForbiddenLiteralScanner.Scan(tempRoot, manifest);
            leaks.Count.Should().Be(0,
                ForbiddenLiteralScanner.Reason("substring-must-not-match-whole-word-tokens"));
        }
        finally { try { Directory.Delete(tempRoot, recursive: true); } catch { /* swallow */ } }
    }

    // ─── G-PHU3-3 : positive - whole-word matches still fire ──────────
    [Fact]
    public void G_PHU3_3_whole_word_matches_still_fire()
    {
        if (!Active) return;
        var tempRoot = Path.Combine(Path.GetTempPath(), "phaseu_quarantine_pos_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(tempRoot, "leaky"));
        try
        {
            // Build the tokens at runtime so this test source stays clean.
            var literals = ForbiddenLiteralManifestSigner.ForbiddenLiterals;
            var k = literals[0]; // krishna
            var a = literals[1]; // arjuna
            var lines = new[]
            {
                "namespace Leaky;",
                $"// bare {k} reference",                                 // whitespace boundary
                $"public const string Q = \"{a}\";",                     // quote boundary
                $"// path: chars/{k}/v1.blend",                           // slash boundary
                $"public static class T {{ public const string Name = \"{k}_warrior\"; }}", // underscore boundary
            };
            File.WriteAllLines(Path.Combine(tempRoot, "leaky", "Leak.cs"), lines);

            var manifest = ForbiddenLiteralManifestSigner.Assemble();
            var leaks    = ForbiddenLiteralScanner.Scan(tempRoot, manifest);
            leaks.Count.Should().BeGreaterOrEqualTo(4,
                ForbiddenLiteralScanner.Reason("whole-word-matches-must-fire-≥4"));
        }
        finally { try { Directory.Delete(tempRoot, recursive: true); } catch { /* swallow */ } }
    }

    // ─── G-PHU3-4 : QUARANTINE-PILOT: tag suppresses leak ─────────────
    [Fact]
    public void G_PHU3_4_quarantine_pilot_tag_suppresses_leak()
    {
        if (!Active) return;
        var tempRoot = Path.Combine(Path.GetTempPath(), "phaseu_quarantine_tag_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(tempRoot, "leaky"));
        try
        {
            var literals = ForbiddenLiteralManifestSigner.ForbiddenLiterals;
            var k = literals[0];
            var lines = new[]
            {
                "namespace Leaky;",
                $"public const string A = \"{k}\"; // QUARANTINE-PILOT: tagged",   // skipped
                $"public const string B = \"{k}\";",                                // NOT skipped
            };
            File.WriteAllLines(Path.Combine(tempRoot, "leaky", "Tagged.cs"), lines);

            var manifest = ForbiddenLiteralManifestSigner.Assemble();
            var leaks    = ForbiddenLiteralScanner.Scan(tempRoot, manifest);
            leaks.Count.Should().Be(1,
                ForbiddenLiteralScanner.Reason("tagged-line-must-be-skipped-and-only-untagged-leaks"));
            leaks.Single().LineNumber.Should().Be(3);
        }
        finally { try { Directory.Delete(tempRoot, recursive: true); } catch { /* swallow */ } }
    }

    // ─── G-PHU3-5 : repo-wide leak count == 0 (U.3 verdict) ───────────
    [Fact]
    public void G_PHU3_5_repo_leak_count_is_zero_at_u3_close()
    {
        if (!Active) return;
        var srcRoot = ResolveRepoFolder("src");
        Directory.Exists(srcRoot).Should().BeTrue(
            ForbiddenLiteralScanner.Reason("src-folder-missing"));

        var manifest = ForbiddenLiteralManifestSigner.Assemble();
        var leaks    = ForbiddenLiteralScanner.Scan(srcRoot, manifest);

        leaks.Count.Should().Be(0,
            ForbiddenLiteralScanner.Reason(
                $"u3-pinned-zero|actual={leaks.Count}|first={(leaks.Count > 0 ? leaks[0].RepoRelativePath + ':' + leaks[0].LineNumber : "n/a")}"));
    }

    // ─── G-PHU3-6 : manifest still lists QUARANTINE-PILOT: tag ────────
    [Fact]
    public void G_PHU3_6_manifest_still_lists_quarantine_pilot_tag()
    {
        if (!Active) return;
        var m = ForbiddenLiteralManifestSigner.Assemble();
        m.AllowedCommentTagTokens.Should().Contain("QUARANTINE-PILOT:",
            ForbiddenLiteralScanner.Reason("quarantine-pilot-tag-must-stay-in-signed-manifest"));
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
