using System.Xml.Linq;

namespace BharatContentPipeline.IntegrationTests;

/// <summary>
/// Enforces §2.6 Microservice Independence Rule (BHARAT_PIPELINE_TRACKER.md).
///
/// Hard rules — every PR must keep these green:
///   1. Every microservice csproj under <c>src/</c> may only <ProjectReference> SharedLibrary.csproj.
///      No microservice may reference another microservice at compile time.
///   2. No source file under <c>src/{ServiceA}/</c> may contain a <c>using {ServiceB}.*;</c>
///      directive for any sibling service. (Cross-talk happens at runtime via HTTP/AMQP only.)
///   3. The set of microservice projects matches the topology table in §2.6 (drift detector).
///
/// Failing this file = blocked merge. No exceptions, no "just this once."
/// </summary>
public class MicroserviceIndependenceTests
{
    /// <summary>The single allowed compile-time dependency for every microservice.</summary>
    private const string AllowedRef = "SharedLibrary";

    /// <summary>
    /// Services on the deletion / consolidation list (Milestone CL).
    /// Their existing violations are tolerated until the corresponding CL step removes them.
    /// When a CL step deletes a service, remove it from this set; the test then enforces the rule
    /// strictly across the remaining services.
    /// </summary>
    private static readonly HashSet<string> PendingDeletion = new(StringComparer.OrdinalIgnoreCase)
    {
        // (empty — VideoService removed in CL.1, 2026-04-25)
    };

    /// <summary>Folder names under <c>src/</c> that are NOT .NET microservices and are skipped.</summary>
    private static readonly HashSet<string> NonServiceFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "client",        // Angular frontend
        "BlenderWorker", // Python/bpy worker (Milestone BL) — has no csproj
    };

    /// <summary>
    /// SharedLibrary itself is excluded from the "must reference only SharedLibrary" check
    /// (it cannot reference itself). ApiGateway is a pure Ocelot host with zero project refs.
    /// </summary>
    private static readonly HashSet<string> NotMicroservices = new(StringComparer.OrdinalIgnoreCase)
    {
        "SharedLibrary",
        "ApiGateway",
    };

    private static string SrcRoot => ResolveRepoPath("src");

    [Fact]
    public void Every_Microservice_Csproj_References_Only_SharedLibrary()
    {
        var violations = new List<string>();

        foreach (var csproj in EnumerateMicroserviceCsprojs())
        {
            var doc = XDocument.Load(csproj);
            var refs = doc.Descendants("ProjectReference")
                          .Select(e => e.Attribute("Include")?.Value ?? string.Empty)
                          .Where(v => !string.IsNullOrWhiteSpace(v))
                          .ToList();

            foreach (var include in refs)
            {
                var referenced = Path.GetFileNameWithoutExtension(include);
                if (!string.Equals(referenced, AllowedRef, StringComparison.OrdinalIgnoreCase))
                {
                    violations.Add(
                        $"{Path.GetFileName(csproj)} -> {referenced}.csproj  " +
                        $"(only '{AllowedRef}' is allowed; see §2.6)");
                }
            }
        }

        violations.Should().BeEmpty(
            "no microservice may <ProjectReference> another microservice at compile time. " +
            "All cross-service communication is HTTP or AMQP at runtime. " +
            "Move shared types into SharedLibrary/Contracts/." + Environment.NewLine +
            "Violations:" + Environment.NewLine + string.Join(Environment.NewLine, violations));
    }

    [Fact]
    public void No_Source_File_Imports_Another_Microservice_Namespace()
    {
        var serviceNames = EnumerateMicroserviceCsprojs()
            .Select(p => Path.GetFileNameWithoutExtension(p))
            .ToList();

        var violations = new List<string>();

        foreach (var serviceName in serviceNames)
        {
            if (PendingDeletion.Contains(serviceName)) continue; // tolerated until CL.1

            var serviceDir = Path.Combine(SrcRoot, serviceName);
            if (!Directory.Exists(serviceDir)) continue;

            var sourceFiles = Directory.EnumerateFiles(serviceDir, "*.cs", SearchOption.AllDirectories)
                .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
                .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"));

            foreach (var sourceFile in sourceFiles)
            {
                var text = File.ReadAllText(sourceFile);
                foreach (var sibling in serviceNames)
                {
                    if (string.Equals(sibling, serviceName, StringComparison.OrdinalIgnoreCase)) continue;

                    // Match `using {Sibling};` or `using {Sibling}.Foo.Bar;`
                    var pattern = $"using {sibling}";
                    var idx = text.IndexOf(pattern, StringComparison.Ordinal);
                    while (idx >= 0)
                    {
                        // Must be followed by `;` or `.`
                        var next = idx + pattern.Length < text.Length ? text[idx + pattern.Length] : '\0';
                        if (next == ';' || next == '.')
                        {
                            violations.Add(
                                $"{Path.GetRelativePath(SrcRoot, sourceFile)}  " +
                                $"imports namespace '{sibling}' (sibling microservice).");
                            break;
                        }
                        idx = text.IndexOf(pattern, idx + pattern.Length, StringComparison.Ordinal);
                    }
                }
            }
        }

        violations.Should().BeEmpty(
            "no source file in service A may `using ServiceB;` — that creates compile-time coupling " +
            "even without an explicit <ProjectReference>. Put shared types in SharedLibrary/Contracts/." +
            Environment.NewLine + "Violations:" + Environment.NewLine +
            string.Join(Environment.NewLine, violations));
    }

    [Fact]
    public void Microservice_Project_Set_Matches_Topology()
    {
        // Source of truth: §2.6 target topology table.
        // Update this set in lockstep with the table when a service is added / renamed / deleted.
        // CL.1 deleted VideoService; CL.5 renamed MediaService → BgmService; CL milestone adds AI + VL.
        var expected = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "ApiGateway",
            "AssetFactoryService",
            "BgmService",
            "CinematicRenderService",
            "ContentService",
            "LabService",
            "OrchestratorService",
            "SceneIntelligenceService",
            "ScriptService",
            "SharedLibrary",
            "StyleService",
            "TimelineService",
            "TranslationService",
            "VoiceService",
            "YouTubeService",

            // AI.0 — Asset Intelligence Sub-Pipeline owner (added at milestone AI).
            "AssetIntelligenceService",

            // BNOS Commit 2 — IntelligenceService (single writer for `intel.*` schema, ADR-0010).
            // See docs/BHARAT_NARRATIVE_OS_MASTER.md §D.
            "IntelligenceService",

            // BNOS Commit 7 — NarrativeService (ADR-0012 Cinematic Conductor chokepoint).
            // See docs/BHARAT_NARRATIVE_OS_MASTER.md §G Commit 7.
            "NarrativeService",

            // BNOS Commit 8b — ValidationService (objective post-render scoring; "critic's ask").
            // See docs/BHARAT_NARRATIVE_OS_MASTER.md §G Commit 8.
            "ValidationService",

            // KAN-378 — MotionDirectorService (deterministic motion choreography for E37 DCA / E42 SML).
            "MotionDirectorService",

            // KAN-379 — ScriptAnalyzerService (E16 Story Discovery + canon-gate intake).
            "ScriptAnalyzerService",

            // New services (added during VL milestones — not present yet):
            // "VideoLabService",
        };

        var actual = EnumerateAllCsprojs()
            .Select(p => Path.GetFileNameWithoutExtension(p))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var unexpected = actual.Except(expected, StringComparer.OrdinalIgnoreCase).ToList();
        var missing = expected.Except(actual, StringComparer.OrdinalIgnoreCase).ToList();

        unexpected.Should().BeEmpty(
            "an unexpected microservice project appeared. If this is intentional, add it to the " +
            "expected set in this test AND to the §2.6 topology table in BHARAT_PIPELINE_TRACKER.md.");
        missing.Should().BeEmpty(
            "a microservice project listed in the §2.6 topology is missing from disk. " +
            "Either restore it or update both this test and the tracker.");
    }

    // ---- helpers -------------------------------------------------------------------------------

    private static IEnumerable<string> EnumerateMicroserviceCsprojs()
    {
        return EnumerateAllCsprojs()
            .Where(p =>
            {
                var name = Path.GetFileNameWithoutExtension(p);
                return !NotMicroservices.Contains(name);
            });
    }

    private static IEnumerable<string> EnumerateAllCsprojs()
    {
        if (!Directory.Exists(SrcRoot))
            throw new DirectoryNotFoundException($"src/ folder not found at {SrcRoot}");

        return Directory.EnumerateDirectories(SrcRoot)
            .Where(d => !NonServiceFolders.Contains(Path.GetFileName(d)!))
            .SelectMany(d => Directory.EnumerateFiles(d, "*.csproj", SearchOption.TopDirectoryOnly));
    }

    /// <summary>Walk up from the test bin folder until we find the repo root (folder containing src/).</summary>
    private static string ResolveRepoPath(string relative)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src")))
            dir = dir.Parent;
        if (dir is null)
            throw new DirectoryNotFoundException("could not locate repo root by walking up from " + AppContext.BaseDirectory);
        return Path.Combine(dir.FullName, relative);
    }
}
