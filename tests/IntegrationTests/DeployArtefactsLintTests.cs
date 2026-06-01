using Xunit;

namespace IntegrationTests;

/// <summary>
/// DEPLOY.9 — guards the existence of every DEPLOY-batch artefact.
/// Lightweight presence checks; per-file content lints (Dockerfile shape,
/// tracker glyphs, contract taxonomy) live in their own dedicated test files.
/// </summary>
public sealed class DeployArtefactsLintTests
{
    public static IEnumerable<object[]> RequiredArtefacts => new[]
    {
        // DEPLOY.0
        new object[] { ".dockerignore" },
        new object[] { "docs/dockerfile-template.md" },
        // DEPLOY.1
        new object[] { "docs/runbooks/compose-profiles.md" },
        // DEPLOY.2
        new object[] { "docker-compose.override.yml" },
        // DEPLOY.3 / DEPLOY.4
        new object[] { ".github/workflows/ci.yml" },
        new object[] { ".github/workflows/release.yml" },
        // DEPLOY.5
        new object[] { "Makefile" },
        new object[] { "docs/runbooks/rollback.md" },
        // DEPLOY.6
        new object[] { "docs/runbooks/config-matrix.md" },
        new object[] { "src/ApiGateway/appsettings.Production.json" },
        // DEPLOY.7
        new object[] { "scripts/deploy-smoke.ps1" },
        // DEPLOY.8
        new object[] { "scripts/backup.ps1" },
        new object[] { "docs/runbooks/backup-restore.md" },
        // DEPLOY.9
        new object[] { "infra/deploy/SMOKE.md" },
    };

    [Theory]
    [MemberData(nameof(RequiredArtefacts))]
    public void Required_Deploy_Artefact_Exists(string relativePath)
    {
        var full = Path.Combine(FindRepoRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(full), $"DEPLOY artefact missing: {relativePath}");
    }

    [Fact]
    public void Makefile_Has_Rollback_Target()
    {
        var mf = File.ReadAllText(Path.Combine(FindRepoRoot(), "Makefile"));
        Assert.Contains(".PHONY: rollback", mf);
        Assert.Contains("VERSION", mf);
    }

    [Fact]
    public void Ci_Workflow_Builds_And_Tests()
    {
        var ci = File.ReadAllText(Path.Combine(FindRepoRoot(), ".github", "workflows", "ci.yml"));
        Assert.Contains("dotnet build", ci);
        Assert.Contains("dotnet test", ci);
        Assert.Contains("docker/build-push-action", ci);
    }

    [Fact]
    public void Release_Workflow_Triggered_On_Version_Tag()
    {
        var rel = File.ReadAllText(Path.Combine(FindRepoRoot(), ".github", "workflows", "release.yml"));
        Assert.Contains("v*.*.*", rel);
        Assert.Contains("ghcr.io", rel);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Repo root not found.");
    }
}
