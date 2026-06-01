// P1.3 — Real DB wired. Static composition-root lint. Asserts every
// production service Program.cs binds the real SQL Server provider and
// throws on missing connection strings, and that no production source
// file uses UseInMemoryDatabase. Also asserts CinematicRenderService
// refuses to silently fall back to in-memory durability stores when
// running under a non-Development environment.
//
// Reason-trace Ns: cinema.prelaunch.real-db.
// Source of truth: /memories/repo/PHASE_1_SUBPLAN.md - P1.3 DoD.

using System;
using System.IO;
using System.Linq;
using FluentAssertions;
using Xunit;

namespace IntegrationTests.Composition;

[Trait("Phase", "Prelaunch-P1.3-RealDbWired")]
public sealed class ProdDbCompositionLintTests
{
    public const string Ns = "cinema.prelaunch.real-db";

    private static readonly string[] ProdServices =
    {
        "OrchestratorService",
        "IntelligenceService",
        "LabService",
        "AssetIntelligenceService",
        "CinematicRenderService",
    };

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException(Ns + "|repo-root-not-found");
    }

    private static string ReadProgram(string service)
    {
        var path = Path.Combine(RepoRoot(), "src", service, "Program.cs");
        if (!File.Exists(path)) throw new InvalidOperationException(Ns + "|missing-program:" + service);
        return File.ReadAllText(path);
    }

    [Theory]
    [InlineData("OrchestratorService")]
    [InlineData("IntelligenceService")]
    [InlineData("LabService")]
    [InlineData("AssetIntelligenceService")]
    [InlineData("CinematicRenderService")]
    public void ProdService_Uses_SqlServer_Provider(string service)
    {
        ReadProgram(service).Should().Contain("UseSqlServer",
            Ns + "|missing-UseSqlServer:" + service);
    }

    [Theory]
    [InlineData("OrchestratorService")]
    [InlineData("IntelligenceService")]
    [InlineData("LabService")]
    [InlineData("AssetIntelligenceService")]
    public void ProdService_Throws_On_Missing_Sql_ConnectionString(string service)
    {
        var text = ReadProgram(service);
        text.Should().Contain("GetConnectionString(\"SqlServer\")",
            Ns + "|missing-conn-lookup:" + service);
        text.Should().Contain("throw new InvalidOperationException",
            Ns + "|missing-throw:" + service);
    }

    [Fact]
    public void CinematicRenderService_Throws_On_Missing_BlenderJobAuditDb_When_Not_Development()
    {
        var text = ReadProgram("CinematicRenderService");
        text.Should().Contain("BlenderJobAuditDb-required",
            Ns + "|missing-bl-prod-guard");
        text.Should().Contain("builder.Environment.IsDevelopment()",
            Ns + "|missing-bl-env-gate");
    }

    [Fact]
    public void CinematicRenderService_Throws_On_Missing_RenderQueueDb_When_Not_Development()
    {
        var text = ReadProgram("CinematicRenderService");
        text.Should().Contain("RenderQueueDb-required",
            Ns + "|missing-rq-prod-guard");
    }

    [Fact]
    public void CinematicRenderService_Prod_Guards_Carry_ReasonTrace_Namespace()
    {
        var text = ReadProgram("CinematicRenderService");
        text.Should().Contain("cinema.prelaunch.real-db|prod|",
            Ns + "|missing-reason-trace");
    }

    [Fact]
    public void No_Production_Source_Uses_UseInMemoryDatabase()
    {
        var srcRoot = Path.Combine(RepoRoot(), "src");
        var bad = Directory.EnumerateFiles(srcRoot, "*.cs", SearchOption.AllDirectories)
            .Where(p => File.ReadAllText(p).Contains("UseInMemoryDatabase", StringComparison.Ordinal))
            .Select(p => Path.GetRelativePath(RepoRoot(), p).Replace('\\', '/'))
            .ToArray();
        bad.Should().BeEmpty(Ns + "|prod-uses-in-memory-db: " + string.Join(",", bad));
    }

    [Fact]
    public void Every_Prod_Service_Program_Exists()
    {
        foreach (var svc in ProdServices)
        {
            File.Exists(Path.Combine(RepoRoot(), "src", svc, "Program.cs"))
                .Should().BeTrue(Ns + "|missing-program:" + svc);
        }
    }

    [Fact]
    public void OrchestratorService_Uses_Hangfire_SqlServer_Storage()
    {
        // Hangfire job durability MUST share the prod DB story.
        ReadProgram("OrchestratorService").Should().Contain("UseSqlServerStorage",
            Ns + "|hangfire-not-sqlserver");
    }

    [Fact]
    public void CinematicRenderService_InMemory_Fallback_Is_Gated_By_IsDevelopment()
    {
        var text = ReadProgram("CinematicRenderService");
        // Two gated branches expected: BL.10 audit + RQ.8 queue.
        var devChecks = CountOccurrences(text, "builder.Environment.IsDevelopment()");
        devChecks.Should().BeGreaterThanOrEqualTo(2,
            Ns + "|expected-2-dev-gates-got:" + devChecks);
    }

    [Fact]
    public void Production_DB_Canon_Is_SqlServer_Not_Postgres()
    {
        // Repo canon guard. If anyone re-introduces UseNpgsql in src/, this fails
        // and forces a separate locked migration plan.
        var srcRoot = Path.Combine(RepoRoot(), "src");
        var bad = Directory.EnumerateFiles(srcRoot, "*.cs", SearchOption.AllDirectories)
            .Where(p => File.ReadAllText(p).Contains("UseNpgsql", StringComparison.Ordinal))
            .Select(p => Path.GetRelativePath(RepoRoot(), p).Replace('\\', '/'))
            .ToArray();
        bad.Should().BeEmpty(Ns + "|unexpected-postgres-provider: " + string.Join(",", bad));
    }

    private static int CountOccurrences(string haystack, string needle)
    {
        int count = 0, idx = 0;
        while ((idx = haystack.IndexOf(needle, idx, StringComparison.Ordinal)) >= 0)
        {
            count++;
            idx += needle.Length;
        }
        return count;
    }
}
