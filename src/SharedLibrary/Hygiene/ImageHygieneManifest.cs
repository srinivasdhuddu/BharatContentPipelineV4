// P1.15 — Signed pin of the final image-hygiene policy: the matrix of
// forbidden file/folder patterns that must NEVER survive the docker
// build context. Pure-static, sealed, deterministic. Reason-trace Ns:
// cinema.prelaunch.image-hygiene (aligned with the pre-existing P1.2
// ImageHygieneTests Ns).
//
// AUDIT (2026-05-14, audit-before-draft Rule 13):
//   • `.dockerignore` already exists and was last touched at P1.2 with
//     the canonical "P1.2 — image hygiene" section pinning BNOS_*_MSG.txt
//     / *_COMMIT_MSG.txt / *_FOLLOWUP_MSG.txt / appsettings.Development.json
//     / *.jsonl / samples/ / firstmovie-frames/ / playwright-report/
//     / test-results/ / probe-*.json / gpu_probe.py / tests/ etc.
//   • Existing P1.2 lint at tests/IntegrationTests/Hygiene/
//     ImageHygieneTests.cs covers the dockerignore content + the
//     root-level-stragglers no-op assertion. The single baseline
//     failure was 6 leftover BNOS_*_MSG.txt + TIER_C_FINAL_SEAL_MSG.txt
//     at repo root — P1.15 closes that by git-mv'ing them into the
//     (already-ignored) docs/commit-messages/ archive folder.
//   • The real P1.15 gap = SIGNED PIN of the forbidden-pattern matrix
//     so future drift in `.dockerignore` or the existence of new
//     scratch-script categories is caught by the lint suite (this
//     primitive's CanonicalSections + ForbiddenGlobs lists are the
//     source of truth, mirrored into the runbook).
//   • No `IImageHygiene*` interface or signed-attestation receipt
//     existed before P1.15. Greenfield primitive surface.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace SharedLibrary.Hygiene;

/// <summary>P1.15 — one forbidden-pattern row.</summary>
public sealed record ImageHygienePattern(
    string Section,
    string Glob,
    string Reason);

/// <summary>
/// P1.15 — Pure-static pin of the image-hygiene policy: forbidden
/// glob patterns + .dockerignore canonical section names. Sealed so
/// drift in `.dockerignore` or in the operator runbook trips the
/// lint suite immediately.
/// </summary>
public static class ImageHygieneManifest
{
    public const string Ns = "cinema.prelaunch.image-hygiene";

    // ───── Canonical .dockerignore section names ─────
    public const string SectionBuildArtefacts   = "BuildArtefacts";
    public const string SectionIdeEditor        = "IdeEditor";
    public const string SectionSourceControl    = "SourceControl";
    public const string SectionTestsBenchmarks  = "TestsBenchmarks";
    public const string SectionFrontEndBuild    = "FrontEndBuild";
    public const string SectionDockerCompose    = "DockerCompose";
    public const string SectionSecretsEnv       = "SecretsEnv";
    public const string SectionLogsTemp         = "LogsTemp";
    public const string SectionOs               = "Os";
    public const string SectionImageHygieneP12  = "ImageHygieneP1_2";

    /// <summary>
    /// Forbidden glob patterns the docker build context MUST NEVER
    /// contain — sorted Ordinal by glob.
    /// </summary>
    public static readonly ImmutableArray<ImageHygienePattern> ForbiddenPatterns =
        ImmutableArray.Create(
            new ImageHygienePattern(SectionImageHygieneP12, "*.err",                            "stderr captures may leak prod env"),
            new ImageHygienePattern(SectionLogsTemp,        "*.log",                            "log files may leak prod env"),
            new ImageHygienePattern(SectionSecretsEnv,      ".env",                             "local secrets must never ship"),
            new ImageHygienePattern(SectionSourceControl,   ".git/",                            "VCS history must never ship"),
            new ImageHygienePattern(SectionImageHygieneP12, "**/*.jsonl",                       "Copilot transcripts may leak PII"),
            new ImageHygienePattern(SectionImageHygieneP12, "**/appsettings.Development.json",  "dev settings must never ship to prod"),
            new ImageHygienePattern(SectionBuildArtefacts,  "**/bin/",                          "build artefacts rebuilt inside container"),
            new ImageHygienePattern(SectionBuildArtefacts,  "**/obj/",                          "build artefacts rebuilt inside container"),
            new ImageHygienePattern(SectionImageHygieneP12, "BNOS_*_MSG.txt",                   "BNOS commit-message stragglers"),
            new ImageHygienePattern(SectionImageHygieneP12, "*_COMMIT_MSG.txt",                 "generic commit-message stragglers"),
            new ImageHygienePattern(SectionImageHygieneP12, "*_FOLLOWUP_MSG.txt",               "follow-up commit-message stragglers"),
            new ImageHygienePattern(SectionImageHygieneP12, "docs/commit-messages/",            "archived commit messages — history only"),
            new ImageHygienePattern(SectionImageHygieneP12, "firstmovie-frames/",               "rendered frames bloat the build context"),
            new ImageHygienePattern(SectionImageHygieneP12, "gpu_probe.py",                     "scratch probe — never ships"),
            new ImageHygienePattern(SectionImageHygieneP12, "playwright-report/",               "test reports — never ship"),
            new ImageHygienePattern(SectionImageHygieneP12, "probe-*.json",                     "scratch probe captures — never ship"),
            new ImageHygienePattern(SectionImageHygieneP12, "samples/",                         "sample receipts bloat the build context"),
            new ImageHygienePattern(SectionImageHygieneP12, "test-results/",                    "test outputs — never ship"),
            new ImageHygienePattern(SectionTestsBenchmarks, "tests/",                           "tests never ship to a prod image")
        );

    /// <summary>Lookup by glob. Throws <see cref="KeyNotFoundException"/>.</summary>
    public static ImageHygienePattern For(string glob)
    {
        ArgumentNullException.ThrowIfNull(glob);
        foreach (var p in ForbiddenPatterns)
            if (string.Equals(p.Glob, glob, StringComparison.Ordinal)) return p;
        throw new KeyNotFoundException(Ns + "|glob-unknown|" + glob);
    }

    /// <summary>Canonical forbidden globs sorted Ordinal.</summary>
    public static readonly ImmutableArray<string> CanonicalGlobs =
        ForbiddenPatterns.Select(p => p.Glob)
            .OrderBy(g => g, StringComparer.Ordinal)
            .ToImmutableArray();

    /// <summary>Canonical .dockerignore section names sorted Ordinal.</summary>
    public static readonly ImmutableArray<string> CanonicalSections =
        ForbiddenPatterns.Select(p => p.Section)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(s => s, StringComparer.Ordinal)
            .ToImmutableArray();
}
