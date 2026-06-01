using System.Text.RegularExpressions;
using Xunit;

namespace IntegrationTests;

/// <summary>
/// DOC.7 — Live smoke for `docs/README.md`.  Walks every relative-Markdown
/// link from the docs index and asserts the target file exists.  Catches
/// rot-by-rename quickly.
/// </summary>
public sealed class DocsLinkSmokeTests
{
    [Fact]
    public void Docs_Readme_Has_No_Broken_Relative_Links()
    {
        var repoRoot = FindRepoRoot();
        var indexPath = Path.Combine(repoRoot, "docs", "README.md");
        Assert.True(File.Exists(indexPath), $"docs/README.md not found at {indexPath}");

        var text = File.ReadAllText(indexPath);
        // Match `[label](path)`; skip http(s)/mailto/anchors-only.
        var linkRe = new Regex(@"\[[^\]]+\]\(([^)\s]+)\)", RegexOptions.Compiled);

        var broken = new List<string>();
        foreach (Match m in linkRe.Matches(text))
        {
            var raw = m.Groups[1].Value;
            if (raw.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                raw.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                raw.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase) ||
                raw.StartsWith("#")) continue;

            // Strip anchor + query.
            var path = raw.Split('#', 2)[0].Split('?', 2)[0];
            if (string.IsNullOrWhiteSpace(path)) continue;

            // Resolve relative to docs/.
            var abs = Path.GetFullPath(Path.Combine(repoRoot, "docs", path));
            // If it ends with a directory marker, accept either the dir or its README.
            if (!File.Exists(abs) && !Directory.Exists(abs))
            {
                broken.Add($"{raw}  →  {abs}");
            }
        }
        Assert.True(broken.Count == 0,
            "Broken relative links in docs/README.md:" + Environment.NewLine + string.Join(Environment.NewLine, broken));
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Repo root not found.");
    }
}
