using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace IntegrationTests;

/// <summary>
/// ARCH.0 — CI guard for Architecture Decision Records.
/// Every <c>docs/adr/NNNN-*.md</c> file (except the <c>0000-template.md</c> stub)
/// must contain the four canonical sections in order:
///   <c>## Status</c>, <c>## Context</c>, <c>## Decision</c>, <c>## Consequences</c>.
/// See <c>docs/adr/README.md</c> and BHARAT_PIPELINE_TRACKER.md §8 ARCH.0.
/// </summary>
public class AdrFormatTests
{
    private static readonly string[] RequiredHeadings =
    {
        "## Status",
        "## Context",
        "## Decision",
        "## Consequences",
    };

    private static readonly Regex AdrFileNamePattern =
        new(@"^(?<num>\d{4})-[a-z0-9][a-z0-9-]*\.md$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static string LocateAdrFolder()
    {
        // Walk upward from the test assembly location until we find the repo root
        // (identified by the presence of BharatContentPipelineV3.slnx), then resolve docs/adr.
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
        {
            dir = dir.Parent;
        }

        dir.Should().NotBeNull("repo root containing BharatContentPipelineV3.slnx must be discoverable from test output");
        var adr = Path.Combine(dir!.FullName, "docs", "adr");
        Directory.Exists(adr).Should().BeTrue($"docs/adr folder must exist at '{adr}'");
        return adr;
    }

    [Fact]
    public void AdrFolder_ContainsTemplateAndReadme()
    {
        var folder = LocateAdrFolder();
        File.Exists(Path.Combine(folder, "0000-template.md"))
            .Should().BeTrue("0000-template.md is the canonical ADR template — required by ARCH.0");
        File.Exists(Path.Combine(folder, "README.md"))
            .Should().BeTrue("docs/adr/README.md is the ADR index — required by ARCH.0");
    }

    [Fact]
    public void EveryAdr_FollowsFileNameConvention()
    {
        var folder = LocateAdrFolder();
        var offenders = Directory.EnumerateFiles(folder, "*.md")
            .Select(Path.GetFileName)
            .Where(name => !string.Equals(name, "README.md", StringComparison.OrdinalIgnoreCase))
            .Where(name => !AdrFileNamePattern.IsMatch(name!))
            .ToList();

        offenders.Should().BeEmpty(
            "every ADR file must match NNNN-kebab-case-title.md; offenders: {0}",
            string.Join(", ", offenders));
    }

    [Fact]
    public void EveryAdr_ContainsRequiredSectionsInOrder()
    {
        var folder = LocateAdrFolder();
        var adrFiles = Directory.EnumerateFiles(folder, "*.md")
            .Where(p =>
            {
                var name = Path.GetFileName(p);
                if (string.Equals(name, "README.md", StringComparison.OrdinalIgnoreCase))
                    return false;
                // Template is exempt — it documents the format but isn't itself a binding ADR.
                if (string.Equals(name, "0000-template.md", StringComparison.OrdinalIgnoreCase))
                    return false;
                return AdrFileNamePattern.IsMatch(name);
            })
            .OrderBy(p => p)
            .ToList();

        var failures = new System.Collections.Generic.List<string>();

        foreach (var path in adrFiles)
        {
            var lines = File.ReadAllLines(path);
            var lastIndex = -1;
            foreach (var heading in RequiredHeadings)
            {
                var idx = Array.FindIndex(lines, lastIndex + 1,
                    line => line.TrimEnd().Equals(heading, StringComparison.Ordinal));

                if (idx < 0)
                {
                    failures.Add($"{Path.GetFileName(path)}: missing or out-of-order heading '{heading}'");
                    break;
                }
                lastIndex = idx;
            }
        }

        failures.Should().BeEmpty(
            "every ADR must contain '## Status', '## Context', '## Decision', '## Consequences' " +
            "in that order. Failures:\n  - {0}",
            string.Join("\n  - ", failures));
    }
}
