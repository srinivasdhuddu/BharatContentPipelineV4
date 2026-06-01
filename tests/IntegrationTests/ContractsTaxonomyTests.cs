using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using FluentAssertions;
using Xunit;

namespace IntegrationTests;

/// <summary>
/// WIRE.0 — Contracts taxonomy guard.
///
/// Locks the rule set established by CL.9 + ADR-0008:
///   1. Every NEW contract authored after CL.9 lives under
///      <c>SharedLibrary/Contracts/{Domain}/V{N}/</c> with namespace
///      <c>SharedLibrary.Contracts.{Domain}.V{N}</c>.
///   2. Legacy CL.9-relocated contracts are pinned to <c>SharedLibrary.Models.*</c>
///      / <c>SharedLibrary.Events</c> namespaces for back-compat — they are
///      grandfathered, but no NEW types are allowed in those namespaces (forces
///      authors into the <c>Contracts/{Domain}/V{N}/</c> taxonomy).
///   3. The legacy back-compat namespaces are EXEMPT from the V{N} rule.
///   4. <c>Contracts/_Catalog/</c> is exempt from the V{N} rule (registry, not a contract).
/// </summary>
public sealed class ContractsTaxonomyTests
{
    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        return dir!.FullName;
    }

    private static readonly Regex VersionedFolderRx =
        new(@"[\\/]Contracts[\\/](?<domain>[A-Za-z][A-Za-z0-9]*)[\\/]V\d+[\\/]",
            RegexOptions.Compiled);

    [Fact]
    public void EveryFile_UnderContracts_LivesIn_VersionedFolder_OrIsCatalog_OrIsReadme()
    {
        var contracts = Path.Combine(FindRepoRoot(), "src", "SharedLibrary", "Contracts");
        Directory.Exists(contracts).Should().BeTrue("CL.9 created SharedLibrary/Contracts/.");

        var violations = new System.Collections.Generic.List<string>();

        foreach (var file in Directory.EnumerateFiles(contracts, "*.cs", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(contracts, file).Replace('\\', '/');

            // Allow:  _Catalog/*  (WIRE.3 registry)
            //         SchemaVersioning.cs (WIRE.4 transport-level concern, not a domain contract)
            //         Examples/*  (DOC.6 canonical wire-shape JSON samples — not C# contracts)
            if (rel.StartsWith("_Catalog/", StringComparison.Ordinal)) continue;
            if (rel.StartsWith("Examples/", StringComparison.Ordinal)) continue;
            if (rel.Equals("SchemaVersioning.cs", StringComparison.Ordinal)) continue;

            // Every other .cs MUST be inside a V{N} folder.
            if (!VersionedFolderRx.IsMatch(file))
                violations.Add(rel);
        }

        violations.Should().BeEmpty(
            "every Contracts/*.cs (except _Catalog/* and SchemaVersioning.cs) must live under " +
            "Contracts/{Domain}/V{N}/ (ADR-0008 §3 + WIRE.0).");
    }

    [Fact]
    public void EveryDomainFolder_UnderContracts_HasAtLeastOne_VnSubfolder()
    {
        var contracts = Path.Combine(FindRepoRoot(), "src", "SharedLibrary", "Contracts");

        // Skip:  underscore-prefixed utility folders (`_Catalog/`)
        //        `Examples/` (DOC.6 canonical wire-shape JSON samples — not a domain).
        var domainFolders = Directory.EnumerateDirectories(contracts, "*", SearchOption.TopDirectoryOnly)
            .Where(d =>
            {
                var name = Path.GetFileName(d);
                return !name.StartsWith("_", StringComparison.Ordinal)
                    && !name.Equals("Examples", StringComparison.Ordinal);
            });

        var missing = new System.Collections.Generic.List<string>();
        foreach (var domain in domainFolders)
        {
            var hasV = Directory.EnumerateDirectories(domain, "V*", SearchOption.TopDirectoryOnly)
                .Any(d => Regex.IsMatch(Path.GetFileName(d), @"^V\d+$"));
            if (!hasV) missing.Add(Path.GetFileName(domain));
        }

        missing.Should().BeEmpty(
            "every Contracts/{Domain}/ folder must contain at least one V{N} subfolder " +
            "(ADR-0008 §3).  Empty domains are dead weight; remove the folder if you have no contracts yet.");
    }
}
