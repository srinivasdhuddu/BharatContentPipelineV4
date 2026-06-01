using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using FluentAssertions;
using Xunit;

namespace IntegrationTests;

/// <summary>
/// DATA.10 — Single-Writer Rule.  Locked by ADR-0010 §3 + docs/data-model.md §2.
///
/// Parses every EF migration class + every <c>HasDefaultSchema</c> / placeholder
/// DbContext under <c>src/</c> and asserts that a service's migrations and
/// model only target its owning schema.
///
/// What is checked (writes — fail-on-violation):
///   • <c>migrationBuilder.EnsureSchema("X")</c>
///   • <c>migrationBuilder.CreateTable(name: ..., schema: "X", ...)</c>
///   • <c>migrationBuilder.AddColumn / DropTable / RenameTable(... schema: "X" ...)</c>
///   • <c>HasDefaultSchema("X")</c> calls inside DbContext.OnModelCreating
///
/// Cross-schema READS (raw SQL with another schema in a string literal) are
/// permitted at this gate; PR review remains the human enforcement.  This
/// test focuses on writes only.
/// </summary>
public sealed class SchemasAreSingleOwnerTests
{
    /// <summary>
    /// Map of owning service folder name (under <c>src/</c>) → set of schemas it MAY write to.
    /// Locked by docs/data-model.md §1 (DATA.1).  Update IN LOCKSTEP with that doc.
    /// </summary>
    private static readonly Dictionary<string, HashSet<string>> AllowedSchemasByService =
        new(StringComparer.OrdinalIgnoreCase)
        {
            // dbo is the SQL Server default — orchestrator owns the unqualified namespace.
            ["OrchestratorService"]   = new(StringComparer.OrdinalIgnoreCase) { "dbo" },
            ["LabService"]            = new(StringComparer.OrdinalIgnoreCase) { "lab" },
            ["ContentService"]        = new(StringComparer.OrdinalIgnoreCase) { "provenance", "audit" },
            ["BgmService"]            = new(StringComparer.OrdinalIgnoreCase) { "bgm" },

            // Phase 2 services — placeholders live in SharedLibrary until the real project stands up.
            ["AssetIntelligenceService"] = new(StringComparer.OrdinalIgnoreCase) { "ai" },
            ["VideoLabService"]          = new(StringComparer.OrdinalIgnoreCase) { "vlab" },

            // SharedLibrary holds DATA.4 + DATA.5 placeholders + cross-cutting helpers.
            // It may target the placeholder schemas (ai, vlab) — they relocate at AI.0 / VL.0.
            ["SharedLibrary"]         = new(StringComparer.OrdinalIgnoreCase) { "ai", "vlab" },
        };

    /// <summary>Cross-service primitives — declared once via raw SQL, never via EF migrations.</summary>
    private static readonly HashSet<string> CrossServicePrimitiveSchemas =
        new(StringComparer.OrdinalIgnoreCase) { "saga", "idem" };

    private static readonly Regex EnsureSchemaRx =
        new(@"\bEnsureSchema\s*\(\s*(?:name\s*:\s*)?""(?<s>[a-z][a-z0-9_]*)""", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex SchemaArgRx =
        new(@"\bschema\s*:\s*""(?<s>[a-z][a-z0-9_]*)""", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex HasDefaultSchemaRx =
        new(@"\bHasDefaultSchema\s*\(\s*""(?<s>[a-z][a-z0-9_]*)""", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        dir.Should().NotBeNull("repo root marker BharatContentPipelineV3.slnx must be reachable");
        return dir!.FullName;
    }

    private static string GetOwningServiceFolder(string filePath, string srcRoot)
    {
        // Strip srcRoot, take the first segment.  e.g. "OrchestratorService/Data/.../foo.cs" → "OrchestratorService".
        var rel = Path.GetRelativePath(srcRoot, filePath);
        var seg = rel.Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);
        return seg.Length > 0 ? seg[0] : string.Empty;
    }

    private static IEnumerable<(string Schema, int Line)> ExtractSchemas(string text, Regex rx)
    {
        foreach (Match m in rx.Matches(text))
        {
            var line = text.Take(m.Index).Count(c => c == '\n') + 1;
            yield return (m.Groups["s"].Value, line);
        }
    }

    [Fact]
    public void Migrations_OnlyTouch_OwningServiceSchema()
    {
        var src = Path.Combine(FindRepoRoot(), "src");
        var violations = new List<string>();

        var sources = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"));

        foreach (var file in sources)
        {
            var owningFolder = GetOwningServiceFolder(file, src);
            if (!AllowedSchemasByService.TryGetValue(owningFolder, out var allowed)) continue;

            var text = File.ReadAllText(file);

            var hits = ExtractSchemas(text, EnsureSchemaRx)
                .Concat(ExtractSchemas(text, SchemaArgRx))
                .Concat(ExtractSchemas(text, HasDefaultSchemaRx));

            foreach (var (schema, line) in hits)
            {
                if (allowed.Contains(schema)) continue;
                if (CrossServicePrimitiveSchemas.Contains(schema))
                {
                    violations.Add(
                        $"{Path.GetRelativePath(src, file)}:{line}  → schema '{schema}' is a cross-service " +
                        $"primitive (raw-SQL only per ADR-0010); EF migrations must NOT touch it.");
                    continue;
                }
                violations.Add(
                    $"{Path.GetRelativePath(src, file)}:{line}  → '{owningFolder}' wrote to schema '{schema}', " +
                    $"but it owns only [{string.Join(", ", allowed)}] (docs/data-model.md §1).");
            }
        }

        violations.Should().BeEmpty(
            "the single-writer rule (ADR-0010 §3) is violated. " +
            "Either move the table to the owning service, or update docs/data-model.md §1 + this test in lockstep.");
    }

    [Fact]
    public void EveryOwningService_HasAtLeastOne_MigrationOrModelDeclaration()
    {
        // Sanity check: if a service is declared as an owner above, we expect SOMEWHERE in src/<service>/
        // (or for placeholder services, somewhere under SharedLibrary/) to declare the schema at least once.
        // This protects against silent drift where docs/data-model.md says a service owns a schema but
        // no migration or DbContext targets it.

        var src = Path.Combine(FindRepoRoot(), "src");
        var declared = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var file in Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
                     .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
                     .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")))
        {
            var text = File.ReadAllText(file);
            foreach (var (s, _) in ExtractSchemas(text, EnsureSchemaRx)) declared.Add(s);
            foreach (var (s, _) in ExtractSchemas(text, HasDefaultSchemaRx)) declared.Add(s);
        }

        var allOwnedSchemas = AllowedSchemasByService
            .Where(kv => kv.Key is not "BgmService") // BG.0 is deferred; tracked openly in data-model.md §7
            .SelectMany(kv => kv.Value)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        // 'dbo' is the SQL Server default — Orchestrator does not need an explicit declaration.
        allOwnedSchemas.Remove("dbo");

        var missing = allOwnedSchemas.Except(declared, StringComparer.OrdinalIgnoreCase).ToList();
        missing.Should().BeEmpty(
            "schemas listed as owned in docs/data-model.md §1 must have at least one EnsureSchema or " +
            "HasDefaultSchema declaration somewhere under src/.");
    }
}
