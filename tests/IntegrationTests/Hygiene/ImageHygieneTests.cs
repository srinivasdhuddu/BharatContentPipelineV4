// P1.2 — Image hygiene lint. Pure-static repo introspection. Asserts no
// commit-message artefacts, dev settings, transcripts, sample bytes,
// scratch probe files, or test/playwright artefacts survive the docker
// build context (i.e. that .dockerignore properly excludes them OR they
// no longer exist at the repo root).
//
// Source of truth: /memories/repo/PHASE_1_SUBPLAN.md - P1.2 DoD.
// Reason-trace Ns: cinema.prelaunch.image-hygiene

using System;
using System.IO;
using System.Linq;
using FluentAssertions;
using Xunit;

namespace IntegrationTests.Hygiene;

[Trait("Phase", "Prelaunch-P1.2-ImageHygiene")]
public sealed class ImageHygieneTests
{
    public const string Ns = "cinema.prelaunch.image-hygiene";

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException(Ns + "|repo-root-not-found");
    }

    private static string ReadDockerignore() =>
        File.ReadAllText(Path.Combine(RepoRoot(), ".dockerignore"));

    private static string[] DockerignoreLines() =>
        File.ReadAllLines(Path.Combine(RepoRoot(), ".dockerignore"));

    [Fact]
    public void Dockerignore_Exists_At_Repo_Root()
    {
        File.Exists(Path.Combine(RepoRoot(), ".dockerignore")).Should().BeTrue(Ns + "|dockerignore-missing");
    }

    [Fact]
    public void No_BNOS_Commit_Message_Files_At_Repo_Root()
    {
        var stragglers = Directory.EnumerateFiles(RepoRoot(), "BNOS_*_MSG.txt", SearchOption.TopDirectoryOnly).ToArray();
        stragglers.Should().BeEmpty(Ns + "|commit-msgs-still-at-root: " + string.Join(",", stragglers));
    }

    [Fact]
    public void No_Generic_CommitMsg_Files_At_Repo_Root()
    {
        var stragglers = Directory.EnumerateFiles(RepoRoot(), "*_COMMIT_MSG.txt", SearchOption.TopDirectoryOnly)
            .Concat(Directory.EnumerateFiles(RepoRoot(), "*_FOLLOWUP_MSG.txt", SearchOption.TopDirectoryOnly))
            .ToArray();
        stragglers.Should().BeEmpty(Ns + "|generic-msgs-still-at-root: " + string.Join(",", stragglers));
    }

    [Fact]
    public void Commit_Messages_Folder_Exists_Under_Docs()
    {
        Directory.Exists(Path.Combine(RepoRoot(), "docs", "commit-messages"))
            .Should().BeTrue(Ns + "|commit-msgs-folder-missing");
    }

    [Fact]
    public void Dockerignore_Excludes_CommitMessages_Folder_And_Patterns()
    {
        var content = ReadDockerignore();
        content.Should().Contain("docs/commit-messages/", Ns + "|commit-msg-folder-not-ignored");
        content.Should().Contain("BNOS_*_MSG.txt", Ns + "|bnos-glob-not-ignored");
        content.Should().Contain("*_COMMIT_MSG.txt", Ns + "|commit-glob-not-ignored");
    }

    [Fact]
    public void Dockerignore_Excludes_Development_AppSettings()
    {
        ReadDockerignore().Should().Contain("appsettings.Development.json", Ns + "|dev-settings-not-ignored");
    }

    [Fact]
    public void Dockerignore_Excludes_Transcripts_And_Err_Logs()
    {
        var content = ReadDockerignore();
        content.Should().Contain("*.jsonl", Ns + "|jsonl-not-ignored");
        content.Should().Contain("*.err", Ns + "|err-not-ignored");
        content.Should().Contain("*.log", Ns + "|log-not-ignored");
    }

    [Fact]
    public void Dockerignore_Excludes_Samples_And_Frames_And_Playwright()
    {
        var content = ReadDockerignore();
        content.Should().Contain("samples/", Ns + "|samples-not-ignored");
        content.Should().Contain("firstmovie-frames/", Ns + "|frames-not-ignored");
        content.Should().Contain("playwright-report/", Ns + "|playwright-not-ignored");
        content.Should().Contain("test-results/", Ns + "|test-results-not-ignored");
    }

    [Fact]
    public void Dockerignore_Excludes_Probe_And_Scratch_Scripts()
    {
        var content = ReadDockerignore();
        content.Should().Contain("probe-*.json", Ns + "|probe-not-ignored");
        content.Should().Contain("gpu_probe.py", Ns + "|gpu-probe-not-ignored");
    }

    [Fact]
    public void Dockerignore_Excludes_Tests_Folder()
    {
        ReadDockerignore().Should().Contain("tests/", Ns + "|tests-not-ignored");
    }

    [Fact]
    public void Dockerignore_Excludes_Build_Artefacts()
    {
        var content = ReadDockerignore();
        content.Should().Contain("**/bin/", Ns + "|bin-not-ignored");
        content.Should().Contain("**/obj/", Ns + "|obj-not-ignored");
    }

    [Fact]
    public void Dockerignore_Excludes_Dotenv()
    {
        var content = ReadDockerignore();
        content.Should().Contain(".env", Ns + "|env-not-ignored");
    }

    [Fact]
    public void Dockerignore_Excludes_Git_Folder()
    {
        ReadDockerignore().Should().Contain(".git/", Ns + "|git-not-ignored");
    }

    [Fact]
    public void Dockerignore_Has_No_Negation_Reintroducing_Forbidden_Patterns()
    {
        // ! lines re-include things. Only .env.example is allowed.
        var bad = DockerignoreLines()
            .Where(l => l.StartsWith("!", StringComparison.Ordinal))
            .Where(l => !l.Equals("!.env.example", StringComparison.Ordinal))
            .ToArray();
        bad.Should().BeEmpty(Ns + "|forbidden-negation: " + string.Join(",", bad));
    }
}
