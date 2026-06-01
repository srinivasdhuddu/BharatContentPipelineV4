// Bharat Cinema OS — A39 StackSsotGate
//
// Falsifying gates G-SSOT-1..6 over the signed stack-manifest.json + the
// running docker-compose.yml + the src tree + AIM markdown.
// Reason-trace Ns = "cinema.stack.ssot".
//
// Rules 6, 7, 8, 9 are delegated to A40 HardExclusionGate (Law 6 grep gate).
// This file owns rules 1, 2, 3, 4, 5, 10.

namespace StackDiscipline.Ssot;

using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using FluentAssertions;
using Xunit;
using YamlDotNet.RepresentationModel;

public sealed class StackSsotGate
{
    public const string Ns = "cinema.stack.ssot";
    public const string EnvFlag = "RUN_STACK_SSOT_LOCK";

    private static bool Active => Environment.GetEnvironmentVariable(EnvFlag) == "1";

    private static string ManifestPath => Path.Combine(
        StackPaths.MyBrotherMemory, "stack-ssot-v0", "stack-manifest.json");

    [Fact(DisplayName = "G-SSOT-1 all 10 rules report on current main")]
    public void G_SSOT_1_AllRulesReport()
    {
        if (!Active) return;
        File.Exists(ManifestPath).Should().BeTrue($"{Ns}.manifest-missing");
        using var doc = StackCanonReader.Load(ManifestPath);
        doc.RootElement.GetProperty("ciGateMatrix").GetArrayLength()
            .Should().Be(10, $"{Ns} expects 10 CI rules");
    }

    [Fact(DisplayName = "G-SSOT-2 / R3 no postgres token in src/**/*.cs")]
    public void G_SSOT_2_NoPostgresInCode()
    {
        if (!Active) return;
        var hits = GrepPostgres(StackPaths.SrcDir, includeCompletedAlready: false).ToList();
        hits.Should().BeEmpty($"{Ns}.drift.postgres-mention|files={string.Join(';', hits.Take(10))}");
    }

    [Fact(DisplayName = "G-SSOT-3 / R4 ConnectionStrings reference Server=sqlserver,1433")]
    public void G_SSOT_3_ConnectionStringSqlServer()
    {
        if (!Active) return;
        var compose = File.ReadAllText(StackPaths.DockerCompose);
        // Every ConnectionStrings__* env in the compose file must use Server=sqlserver,1433
        var lines = compose.Split('\n').Where(l => l.Contains("ConnectionStrings__")).ToList();
        foreach (var line in lines)
        {
            // Allow ConnectionStrings__SqlServer=Server=sqlserver,1433;...
            line.Should().Contain("Server=sqlserver,1433", $"{Ns}.connection-string-drift|line={line.Trim()}");
        }
    }

    [Fact(DisplayName = "G-SSOT-4 / R1+R2 docker-compose container names + images match manifest")]
    public void G_SSOT_4_ComposeAlignment()
    {
        if (!Active) return;
        using var doc = StackCanonReader.Load(ManifestPath);
        var stores = doc.RootElement.GetProperty("stores");

        var compose = ParseComposeServices();

        foreach (var store in stores.EnumerateObject())
        {
            // Skip honestly-not-deployed stores.
            if (store.Value.TryGetProperty("honest", out var honest) &&
                (honest.GetString() ?? "").Contains("planned, not yet deployed"))
                continue;

            var manifestContainer = store.Value.GetProperty("container").GetString();
            var manifestImage     = store.Value.GetProperty("image").GetString();

            // Locate by container_name in compose.
            var match = compose.FirstOrDefault(svc => svc.ContainerName == manifestContainer);
            match.Should().NotBeNull(
                $"{Ns}.compose-container-missing|store={store.Name}|container={manifestContainer}");
            match!.Image.Should().Be(manifestImage,
                $"{Ns}.compose-image-drift|container={manifestContainer}");
        }
    }

    [Fact(DisplayName = "G-SSOT-5 unsigned manifest => freeze refusal")]
    public void G_SSOT_5_FrozenOnUnsigned()
    {
        if (!Active) return;
        using var doc = StackCanonReader.Load(ManifestPath);
        var (signed, _, _) = StackCanonReader.ReadSignature(doc);
        if (!signed)
            throw new InvalidOperationException($"{Ns}.frozen.no-manifest (signer tool has not run yet)");
    }

    [Fact(DisplayName = "G-SSOT-6 tamper detection (Blake2b recompute vs declared)")]
    public void G_SSOT_6_TamperRefusal()
    {
        if (!Active) return;
        using var doc = StackCanonReader.Load(ManifestPath);
        var (signed, declared, _) = StackCanonReader.ReadSignature(doc);
        if (!signed) return;
        var recomputed = StackCanonReader.ComputeCanonHash(ManifestPath);
        recomputed.Should().Be(declared, $"{Ns}.tamper-refusal");
    }

    // ---------- helpers ----------

    private static IEnumerable<string> GrepPostgres(string root, bool includeCompletedAlready)
    {
        var patterns = new[] { "postgresql", "npgsql", "pg_dump", "pg_restore" };
        // 'postgres' alone is too broad (matches 'postgres-style' in comments etc.),
        // so we limit to dotted or import-like forms in code.
        foreach (var file in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}") ||
                file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")) continue;
            if (!includeCompletedAlready && file.Contains("CompletedAlready")) continue;
            var text = File.ReadAllText(file);
            var lower = text.ToLowerInvariant();
            if (patterns.Any(p => lower.Contains(p)))
            {
                yield return Path.GetRelativePath(StackPaths.RepoRoot, file);
            }
        }
    }

    private sealed record ComposeService(string ServiceKey, string ContainerName, string Image);

    private static List<ComposeService> ParseComposeServices()
    {
        var yaml = new YamlStream();
        using (var r = new StreamReader(StackPaths.DockerCompose))
            yaml.Load(r);
        var root = (YamlMappingNode)yaml.Documents[0].RootNode;
        var services = (YamlMappingNode)root.Children[new YamlScalarNode("services")];
        var result = new List<ComposeService>();
        foreach (var (key, node) in services.Children)
        {
            if (node is not YamlMappingNode svc) continue;
            string? container = null;
            string? image = null;
            if (svc.Children.TryGetValue(new YamlScalarNode("container_name"), out var cn) && cn is YamlScalarNode csn)
                container = csn.Value;
            if (svc.Children.TryGetValue(new YamlScalarNode("image"), out var im) && im is YamlScalarNode isn)
                image = isn.Value;
            result.Add(new ComposeService(((YamlScalarNode)key).Value ?? "", container ?? "", image ?? ""));
        }
        return result;
    }
}
