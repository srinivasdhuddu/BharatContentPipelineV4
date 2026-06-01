using System.Text.RegularExpressions;
using Xunit;

namespace IntegrationTests;

/// <summary>
/// SEC.0 — guard against accidental secret commits.
/// Scans tracked source files (.cs/.json/.yml/.yaml/.ts/.md/.props) under
/// the repo root for high-risk credential patterns.  Skips obvious template
/// files (`.env.example`, `appsettings*.json` placeholders, fixtures).
/// </summary>
public sealed class SecretScanTests
{
    private static readonly (string Name, Regex Pattern)[] Patterns =
    [
        ("Anthropic API key",         new Regex(@"sk-ant-[A-Za-z0-9_\-]{20,}", RegexOptions.Compiled)),
        ("OpenAI API key",            new Regex(@"sk-[A-Za-z0-9]{32,}",        RegexOptions.Compiled)),
        ("AWS access key",            new Regex(@"AKIA[0-9A-Z]{16}",           RegexOptions.Compiled)),
        ("Google API key",            new Regex(@"AIza[0-9A-Za-z\-_]{35}",     RegexOptions.Compiled)),
        ("PEM private key",           new Regex(@"-----BEGIN (RSA |EC |OPENSSH |DSA )?PRIVATE KEY-----", RegexOptions.Compiled)),
        ("JWT (header.payload.sig)",  new Regex(@"eyJ[A-Za-z0-9_\-]{10,}\.eyJ[A-Za-z0-9_\-]{10,}\.[A-Za-z0-9_\-]{10,}", RegexOptions.Compiled)),
    ];

    private static readonly string[] SkipDirs = ["bin", "obj", ".git", "node_modules", "TestResults", "dist", ".vs", ".angular"];
    private static readonly string[] SkipFiles = [".env.example"];
    private static readonly string[] AllowedExtensions = [".cs", ".json", ".yml", ".yaml", ".ts", ".md", ".props", ".csproj", ".html", ".css"];

    [Fact]
    public void Repository_Has_No_Committed_Secrets()
    {
        var repoRoot = FindRepoRoot();
        var hits = new List<string>();

        foreach (var file in Directory.EnumerateFiles(repoRoot, "*.*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(repoRoot, file).Replace('\\', '/');
            if (SkipDirs.Any(d => rel.Contains($"/{d}/", StringComparison.OrdinalIgnoreCase)
                               || rel.StartsWith($"{d}/", StringComparison.OrdinalIgnoreCase))) continue;
            if (SkipFiles.Any(f => rel.EndsWith(f, StringComparison.OrdinalIgnoreCase))) continue;

            var ext = Path.GetExtension(file).ToLowerInvariant();
            if (!AllowedExtensions.Contains(ext)) continue;

            string text;
            try { text = File.ReadAllText(file); }
            catch { continue; }

            foreach (var (name, pattern) in Patterns)
            {
                var m = pattern.Match(text);
                if (m.Success)
                {
                    hits.Add($"{rel}: {name} matched '{Truncate(m.Value, 24)}'");
                }
            }
        }

        Assert.True(hits.Count == 0,
            "Committed-secret scan found candidate(s):" + Environment.NewLine + string.Join(Environment.NewLine, hits));
    }

    private static string Truncate(string s, int n) => s.Length <= n ? s : s[..n] + "…";

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Repo root not found.");
    }
}
