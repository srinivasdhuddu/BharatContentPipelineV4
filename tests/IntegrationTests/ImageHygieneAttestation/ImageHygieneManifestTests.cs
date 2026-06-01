// P1.15 — Tests for ImageHygieneManifest + ImageHygieneAttestation
// Receipt + lint that .dockerignore stays aligned with the manifest +
// the operator runbook covers every glob. Reason-trace Ns:
// cinema.prelaunch.image-hygiene.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Hygiene;
using SharedLibrary.Receipts;
using Xunit;

namespace IntegrationTests.ImageHygieneAttestation;

[Trait("Phase", "Prelaunch-P1.15-ImageHygiene")]
public sealed class ImageHygieneManifestTests
{
    public const string Ns = "cinema.prelaunch.image-hygiene";

    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    // ───────────────────────── Manifest matrix ────────────────────────────

    [Fact(DisplayName = Ns + " | exactly 19 forbidden patterns pinned")]
    public void Has_19_Patterns()
    {
        ImageHygieneManifest.ForbiddenPatterns.Length.Should().Be(19);
        ImageHygieneManifest.CanonicalGlobs.Length.Should().Be(19);
    }

    [Fact(DisplayName = Ns + " | exactly 6 canonical sections actually used")]
    public void Has_6_Sections()
    {
        ImageHygieneManifest.CanonicalSections.Length.Should().Be(6);
        ImageHygieneManifest.CanonicalSections.Should().Contain(new[]
        {
            ImageHygieneManifest.SectionBuildArtefacts,
            ImageHygieneManifest.SectionImageHygieneP12,
            ImageHygieneManifest.SectionLogsTemp,
            ImageHygieneManifest.SectionSecretsEnv,
            ImageHygieneManifest.SectionSourceControl,
            ImageHygieneManifest.SectionTestsBenchmarks,
        });
    }

    [Fact(DisplayName = Ns + " | every BNOS / commit-msg / followup glob pinned")]
    public void Commit_Msg_Globs_Pinned()
    {
        ImageHygieneManifest.CanonicalGlobs.Should().Contain("BNOS_*_MSG.txt");
        ImageHygieneManifest.CanonicalGlobs.Should().Contain("*_COMMIT_MSG.txt");
        ImageHygieneManifest.CanonicalGlobs.Should().Contain("*_FOLLOWUP_MSG.txt");
        ImageHygieneManifest.CanonicalGlobs.Should().Contain("docs/commit-messages/");
    }

    [Fact(DisplayName = Ns + " | tests/ + bin/ + obj/ + .git/ pinned")]
    public void Core_Forbidden_Pinned()
    {
        ImageHygieneManifest.CanonicalGlobs.Should().Contain("tests/");
        ImageHygieneManifest.CanonicalGlobs.Should().Contain("**/bin/");
        ImageHygieneManifest.CanonicalGlobs.Should().Contain("**/obj/");
        ImageHygieneManifest.CanonicalGlobs.Should().Contain(".git/");
    }

    [Fact(DisplayName = Ns + " | dev-settings + transcripts + secrets pinned")]
    public void Leaky_Surfaces_Pinned()
    {
        ImageHygieneManifest.CanonicalGlobs.Should().Contain("**/appsettings.Development.json");
        ImageHygieneManifest.CanonicalGlobs.Should().Contain("**/*.jsonl");
        ImageHygieneManifest.CanonicalGlobs.Should().Contain(".env");
        ImageHygieneManifest.CanonicalGlobs.Should().Contain("*.err");
        ImageHygieneManifest.CanonicalGlobs.Should().Contain("*.log");
    }

    [Fact(DisplayName = Ns + " | scratch probes + sample/playwright/test outputs pinned")]
    public void Scratch_Surfaces_Pinned()
    {
        ImageHygieneManifest.CanonicalGlobs.Should().Contain("samples/");
        ImageHygieneManifest.CanonicalGlobs.Should().Contain("firstmovie-frames/");
        ImageHygieneManifest.CanonicalGlobs.Should().Contain("playwright-report/");
        ImageHygieneManifest.CanonicalGlobs.Should().Contain("test-results/");
        ImageHygieneManifest.CanonicalGlobs.Should().Contain("probe-*.json");
        ImageHygieneManifest.CanonicalGlobs.Should().Contain("gpu_probe.py");
    }

    [Fact(DisplayName = Ns + " | unknown glob throws Ns-prefixed KeyNotFound")]
    public void Unknown_Glob_Throws()
    {
        Action act = () => ImageHygieneManifest.For("nonsense.bin");
        act.Should().Throw<KeyNotFoundException>()
           .Which.Message.Should().Contain(Ns);
    }

    [Fact(DisplayName = Ns + " | CanonicalGlobs is sorted Ordinal")]
    public void Canonical_Sort()
    {
        var sorted = ImageHygieneManifest.CanonicalGlobs
                       .OrderBy(g => g, StringComparer.Ordinal).ToArray();
        ImageHygieneManifest.CanonicalGlobs.Should().Equal(sorted);
    }

    [Fact(DisplayName = Ns + " | every pattern row has non-empty Section + Glob + Reason")]
    public void Patterns_Are_Well_Formed()
    {
        foreach (var p in ImageHygieneManifest.ForbiddenPatterns)
        {
            p.Section.Should().NotBeNullOrWhiteSpace();
            p.Glob   .Should().NotBeNullOrWhiteSpace();
            p.Reason .Should().NotBeNullOrWhiteSpace();
        }
    }

    // ───────────────────────── Signed receipt ─────────────────────────────

    private static ImageHygieneAttestationReceipt DraftReceipt()
        => new(
            Schema:             ImageHygieneAttestationReceipt.SchemaTag,
            PatternCount:       ImageHygieneManifest.ForbiddenPatterns.Length,
            Patterns:           ImageHygieneManifest.ForbiddenPatterns
                                  .Select(p => new ImageHygienePatternEntry(p.Section, p.Glob, p.Reason))
                                  .ToArray(),
            PublishedAtUtcIso:  "2026-05-14T00:00:00Z",
            OperatorId:         "ops-charter",
            ContentHashBlake2b: "",
            SignatureHex:       "");

    [Fact(DisplayName = Ns + " | schema tag pinned (cinema.image-hygiene.attestation.v1)")]
    public void Schema_Pinned()
        => ImageHygieneAttestationReceipt.SchemaTag
              .Should().Be("cinema.image-hygiene.attestation.v1");

    [Fact(DisplayName = Ns + " | signer Ns pinned (cinema.prelaunch.image-hygiene)")]
    public void Signer_Ns_Pinned()
        => ImageHygieneAttestationReceiptSigner.Ns.Should().Be(Ns);

    [Fact(DisplayName = Ns + " | sign + verify round-trip with charter triple")]
    public void Sign_Verify_RoundTrip()
    {
        var signed = ImageHygieneAttestationReceiptSigner.Sign(DraftReceipt(), D, E, N);
        signed.ContentHashBlake2b.Should().NotBeNullOrEmpty();
        signed.SignatureHex      .Should().NotBeNullOrEmpty();
        ImageHygieneAttestationReceiptSigner.Verify(signed, E, N).Should().BeTrue();
    }

    [Fact(DisplayName = Ns + " | tampered PatternCount fails verify")]
    public void Tampered_Count_Fails_Verify()
    {
        var signed   = ImageHygieneAttestationReceiptSigner.Sign(DraftReceipt(), D, E, N);
        var tampered = signed with { PatternCount = 99 };
        ImageHygieneAttestationReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | reordered patterns still verify (Ordinal sort canonical)")]
    public void Reordered_Patterns_Verifies()
    {
        var signed    = ImageHygieneAttestationReceiptSigner.Sign(DraftReceipt(), D, E, N);
        var reordered = signed with { Patterns = signed.Patterns.Reverse().ToArray() };
        var resigned  = ImageHygieneAttestationReceiptSigner.Sign(reordered, D, E, N);
        resigned.ContentHashBlake2b.Should().Be(signed.ContentHashBlake2b);
        resigned.SignatureHex      .Should().Be(signed.SignatureHex);
    }

    [Fact(DisplayName = Ns + " | tampered glob fails verify")]
    public void Tampered_Value_Fails_Verify()
    {
        var signed = ImageHygieneAttestationReceiptSigner.Sign(DraftReceipt(), D, E, N);
        var bad    = signed.Patterns.Select(p =>
            p.Glob == "tests/" ? p with { Glob = "src/" } : p).ToArray();
        var tampered = signed with { Patterns = bad };
        ImageHygieneAttestationReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact(DisplayName = Ns + " | null receipt verify returns false (no throw)")]
    public void Null_Verify_False()
        => ImageHygieneAttestationReceiptSigner.Verify(null!, E, N).Should().BeFalse();

    [Fact(DisplayName = Ns + " | empty signature fails verify")]
    public void Empty_Sig_Fails_Verify()
        => ImageHygieneAttestationReceiptSigner.Verify(DraftReceipt(), E, N).Should().BeFalse();

    [Fact(DisplayName = Ns + " | Sign(null) throws ArgumentNullException")]
    public void Sign_Null_Throws()
    {
        Action act = () => ImageHygieneAttestationReceiptSigner.Sign(null!, D, E, N);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact(DisplayName = Ns + " | canonical JSON is deterministic across calls")]
    public void Canonical_Json_Deterministic()
    {
        var a = ImageHygieneAttestationReceiptSigner.CanonicalJson(DraftReceipt());
        var b = ImageHygieneAttestationReceiptSigner.CanonicalJson(DraftReceipt());
        a.Should().Equal(b);
    }

    // ───────────────────────── Repo-handoff lint ──────────────────────────

    [Fact(DisplayName = Ns + " | .dockerignore covers every forbidden glob in the manifest")]
    public void Dockerignore_Covers_Manifest()
    {
        var path = Path.Combine(RepoRoot(), ".dockerignore");
        File.Exists(path).Should().BeTrue(Ns + "|dockerignore-missing");
        var text = File.ReadAllText(path);
        foreach (var glob in ImageHygieneManifest.CanonicalGlobs)
        {
            text.Should().Contain(glob,
                Ns + "|dockerignore-missing-glob-" + glob);
        }
    }

    [Fact(DisplayName = Ns + " | repo root has zero BNOS / commit / followup msg stragglers")]
    public void Repo_Root_Has_No_Msg_Stragglers()
    {
        var root = RepoRoot();
        var stragglers = Directory.EnumerateFiles(root, "BNOS_*_MSG.txt", SearchOption.TopDirectoryOnly)
            .Concat(Directory.EnumerateFiles(root, "*_COMMIT_MSG.txt", SearchOption.TopDirectoryOnly))
            .Concat(Directory.EnumerateFiles(root, "*_FOLLOWUP_MSG.txt", SearchOption.TopDirectoryOnly))
            .ToArray();
        stragglers.Should().BeEmpty(
            Ns + "|root-msg-stragglers: " + string.Join(",", stragglers));
    }

    [Fact(DisplayName = Ns + " | PROD_IMAGE_BUILD_RUNBOOK.md exists + lists every glob")]
    public void Runbook_Exists()
    {
        var path = Path.Combine(RepoRoot(), "docs", "runbooks",
                                "PROD_IMAGE_BUILD_RUNBOOK.md");
        File.Exists(path).Should().BeTrue(Ns + "|runbook-missing");
        var text = File.ReadAllText(path);
        text.Should().Contain(Ns);
        text.Should().Contain("cinema.image-hygiene.attestation.v1");
        text.Should().Contain("Honest Deferrals");
        text.Should().Contain("brother lock p1.15 prod image done");
        foreach (var glob in ImageHygieneManifest.CanonicalGlobs)
        {
            text.Should().Contain(glob, Ns + "|runbook-missing-glob-" + glob);
        }
    }

    [Fact(DisplayName = Ns + " | runbook references parent Phase 1 trigger")]
    public void Runbook_References_Parent_Trigger()
    {
        var path = Path.Combine(RepoRoot(), "docs", "runbooks",
                                "PROD_IMAGE_BUILD_RUNBOOK.md");
        var text = File.ReadAllText(path);
        text.Should().Contain("brother lock phase 1 prep done");
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null &&
               !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
        {
            dir = dir.Parent;
        }
        if (dir is null) throw new InvalidOperationException(Ns + "|repo-root-not-found");
        return dir.FullName;
    }
}
