using Xunit;

namespace IntegrationTests;

/// <summary>
/// DEPLOY.0 — guards the canonical multi-stage Dockerfile shape.
///
/// Every <c>src/*/Dockerfile</c> (except <c>src/client/Dockerfile</c>, which is
/// nginx-fronted Angular) must:
///   • be multi-stage (at least 3 of the 4 stage names base/build/publish/final),
///   • use <c>mcr.microsoft.com/dotnet/aspnet:10.0</c> for the runtime base,
///   • use <c>mcr.microsoft.com/dotnet/sdk:10.0</c> for the build stage,
///   • end with an <c>ENTRYPOINT ["dotnet", "*.dll"]</c> line.
///
/// Side-fact: the repo-root <c>.dockerignore</c> exists.
/// </summary>
public sealed class DockerfileLintTests
{
    private static readonly string[] ExemptByPath =
    {
        // Angular client uses an nginx-fronted build, not the .NET template.
        "client",
        "rcos-client",
        // BL.6 — Python-based Blender worker; uses pika scaffold (and eventually
        // a Blender base image), not the .NET multi-stage template.
        "BlenderWorker",
        // Python / Node sidecars (CUDA / Blender / Three.js base images) —
        // not .NET microservices. See BHARAT_PIPELINE_TRACKER §2.6 sidecar list.
        "DepthService",
        "EnvironmentFactoryService",
        "IndicTtsService",
        "LayerSplitService",
        "LipSyncAnimatorService",
        "LipSyncService",
        "ParallaxComposer",
        "RiggingService",
    };

    [Fact]
    public void Repo_Root_Has_Dockerignore()
    {
        var path = Path.Combine(FindRepoRoot(), ".dockerignore");
        Assert.True(File.Exists(path), $".dockerignore not found at {path}");
    }

    [Fact]
    public void Every_Service_Dockerfile_Follows_Canonical_Shape()
    {
        var srcRoot = Path.Combine(FindRepoRoot(), "src");
        Assert.True(Directory.Exists(srcRoot), $"src/ not found at {srcRoot}");

        var bad = new List<string>();
        foreach (var dockerfile in Directory.EnumerateFiles(srcRoot, "Dockerfile", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(FindRepoRoot(), dockerfile).Replace('\\', '/');
            if (ExemptByPath.Any(seg => rel.Contains($"/{seg}/", StringComparison.OrdinalIgnoreCase))) continue;

            var text = File.ReadAllText(dockerfile);
            var stages = 0;
            if (text.Contains("AS base", StringComparison.OrdinalIgnoreCase)) stages++;
            if (text.Contains("AS build", StringComparison.OrdinalIgnoreCase)) stages++;
            if (text.Contains("AS publish", StringComparison.OrdinalIgnoreCase)) stages++;
            if (text.Contains("AS final", StringComparison.OrdinalIgnoreCase)) stages++;

            var problems = new List<string>();
            if (stages < 3)
                problems.Add($"only {stages}/4 canonical stage names found");
            if (!text.Contains("mcr.microsoft.com/dotnet/aspnet:10.0", StringComparison.Ordinal))
                problems.Add("missing aspnet:10.0 runtime base");
            if (!text.Contains("mcr.microsoft.com/dotnet/sdk:10.0", StringComparison.Ordinal))
                problems.Add("missing sdk:10.0 build stage");
            if (!text.Contains("ENTRYPOINT [\"dotnet\"", StringComparison.Ordinal))
                problems.Add("missing ENTRYPOINT [\"dotnet\", \"*.dll\"]");

            if (problems.Count > 0)
                bad.Add($"{rel}: " + string.Join("; ", problems));
        }

        Assert.True(bad.Count == 0,
            "Dockerfile(s) drift from the canonical template (see docs/dockerfile-template.md):"
            + Environment.NewLine + string.Join(Environment.NewLine, bad));
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Repo root not found.");
    }
}
