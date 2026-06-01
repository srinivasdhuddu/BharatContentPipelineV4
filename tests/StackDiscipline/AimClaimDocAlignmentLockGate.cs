// Bharat Cinema OS · AIM claim doc-alignment lock.
//
// Closes a real spec-truth drift hole caught by audit:
// CanonicalAimClaimEvidenceManifest's 12 ClaimTitle strings must
// match the corresponding "### Claim N — <title>" headings in
// BharatCinemaOSAIM/19_PCDU_AIM_LEDGER.md verbatim. Until today,
// 4 of 12 titles silently drifted (see AIM-CLAIM-DOC-ALIGN.1 commit
// for the verbatim before/after). This gate prevents re-drift in
// either direction: spec edit OR canonical-manifest edit will
// surface immediately.
//
// 4 facts. 2 ungated structural pins + 2 reflection-free pure-IO
// facts gated on RUN_AIM_CLAIM_DOC_ALIGN_LOCK=1.
//
// Reason-trace Ns = "aim.claim.doc.align.lock".

namespace StackDiscipline.Aim;

using System;
using System.IO;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Intelligence.Pcdu.V1;
using Xunit;

public sealed class AimClaimDocAlignmentLockGate
{
    public const string Ns      = "aim.claim.doc.align.lock";
    public const string EnvFlag = "RUN_AIM_CLAIM_DOC_ALIGN_LOCK";

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}/{detail}";

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        dir.Should().NotBeNull(Reason("repo-root-not-found"));
        return dir!.FullName;
    }

    // The 12 ClaimTitle strings, as they MUST appear in
    // 19_PCDU_AIM_LEDGER.md after the "### Claim N — " prefix.
    // This is the spec-truth list (sourced from the doc, June 2026).
    public static readonly string[] ExpectedClaimTitles = new[]
    {
        "PCDU content-addressed DAG",
        "Procedural humanoid via bmesh + auto-skin",
        "Phoneme-driven lipsync",
        "Foot-IK + root motion",
        "Procedural worlds via Geometry-Nodes",
        "EEVEE on RTX 3070, 1080p30",
        "Camera intelligence via DCA",
        "Engagement scoring is policy-aware",
        "IP-sovereign procedural BGM",
        "Reflective Critic converges",
        "Same IdentityHash across nativities",
        "Real duration 20 + min",
    };

    // ─── G-ACD-1 (ungated): structural pins ─────────────────────────
    [Fact]
    public void G_ACD_1_pins()
    {
        EnvFlag.Should().Be("RUN_AIM_CLAIM_DOC_ALIGN_LOCK", Reason("env-flag-renamed"));
        Ns.Should().Be("aim.claim.doc.align.lock",         Reason("ns-renamed"));
        ExpectedClaimTitles.Length.Should().Be(12, Reason("expected-title-count-drift"));
    }

    // ─── G-ACD-2 (ungated): canonical-manifest title list matches ──
    [Fact]
    public void G_ACD_2_canonical_manifest_titles_match_expected()
    {
        var d = new System.Numerics.BigInteger(2753);
        var e = new System.Numerics.BigInteger(17);
        var n = new System.Numerics.BigInteger(3233);
        var m = CanonicalAimClaimEvidenceManifest.Mint(d, e, n);
        m.Bindings.Select(b => b.ClaimTitle).Should().Equal(
            ExpectedClaimTitles, Reason("canonical-claim-title-drift"));
    }

    // ─── G-ACD-3: every expected title appears verbatim in doc ─────
    [Fact]
    public void G_ACD_3_every_title_appears_verbatim_in_doc()
    {
        if (!Active) return;
        var path = Path.Combine(RepoRoot(), "BharatCinemaOSAIM", "19_PCDU_AIM_LEDGER.md");
        File.Exists(path).Should().BeTrue(Reason($"doc-missing:{path}"));
        var contents = File.ReadAllText(path);
        for (var i = 0; i < ExpectedClaimTitles.Length; i++)
        {
            // Expected pattern: "### Claim <N> — <title>".
            // Em-dash (U+2014) is the verbatim character used in the doc.
            var needle = $"### Claim {i + 1} \u2014 {ExpectedClaimTitles[i]}";
            contents.Contains(needle, StringComparison.Ordinal).Should().BeTrue(
                Reason($"title-not-found-verbatim-in-doc:claim-{i + 1}:{ExpectedClaimTitles[i]}"));
        }
    }

    // ─── G-ACD-4: doc contains exactly 12 sequentially-numbered claims ──
    [Fact]
    public void G_ACD_4_doc_has_contiguous_1_to_12_claim_headings()
    {
        if (!Active) return;
        var path = Path.Combine(RepoRoot(), "BharatCinemaOSAIM", "19_PCDU_AIM_LEDGER.md");
        var contents = File.ReadAllText(path);
        for (var i = 1; i <= 12; i++)
        {
            var needle = $"### Claim {i} \u2014 ";
            contents.Contains(needle, StringComparison.Ordinal).Should().BeTrue(
                Reason($"doc-missing-claim-heading:{i}"));
        }
        // No 13th claim in the doc (catches accidental addition without
        // a parallel canonical-manifest update).
        contents.Contains("### Claim 13 \u2014 ", StringComparison.Ordinal).Should().BeFalse(
            Reason("unexpected-claim-13-in-doc"));
    }
}
