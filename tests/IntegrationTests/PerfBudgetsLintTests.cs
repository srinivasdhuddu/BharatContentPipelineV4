using System.Text.RegularExpressions;
using Xunit;

namespace IntegrationTests;

/// <summary>
/// PERF.0 / PERF.7 — guards <c>docs/perf-budgets.md</c> against silent drift.
///
/// Three facts:
///   • the file exists,
///   • the stage table contains every locked stage name (deletion guard),
///   • every numeric budget on a stage row parses to a positive duration.
///
/// CI-cheap (just file IO + regex), so it lives in the IntegrationTests harness
/// rather than in the heavier Harness project.
/// </summary>
public sealed class PerfBudgetsLintTests
{
    private static readonly string[] LockedStageNames =
    {
        "ScriptGenerate",
        "Translate",
        "VoiceTts",
        "ImageGen",
        "AudioMix",
        "RenderSlideshow",
        "RenderParallax2_5D",
        "RenderBlenderParametric",
        "RenderBlenderAutoDirected",
        "Review",
        "Upload",
    };

    private static string BudgetsPath => Path.Combine(FindRepoRoot(), "docs", "perf-budgets.md");

    [Fact]
    public void Budgets_File_Exists()
    {
        Assert.True(File.Exists(BudgetsPath), $"Perf budgets file not found at {BudgetsPath}");
    }

    [Fact]
    public void Budgets_File_Lists_Every_Locked_Stage()
    {
        var text = File.ReadAllText(BudgetsPath);
        var missing = new List<string>();
        foreach (var stage in LockedStageNames)
        {
            // Stage name appears in column 1 of a Markdown table row.
            var rx = new Regex($@"^\|\s+{Regex.Escape(stage)}\b", RegexOptions.Multiline);
            if (!rx.IsMatch(text)) missing.Add(stage);
        }
        Assert.True(missing.Count == 0,
            "Missing stage rows in docs/perf-budgets.md: " + string.Join(", ", missing));
    }

    [Fact]
    public void Every_Stage_Row_Has_Parseable_Budget()
    {
        var text = File.ReadAllText(BudgetsPath);
        // Each locked stage row has a budget cell containing at least one number
        // followed by an "s", "ms", "min", "kB" or "MB" unit (allowing the **bold** wrapper).
        var unitRx = new Regex(@"\b\d+(?:\.\d+)?\s*(?:ms|s|min|kB|MB)\b", RegexOptions.Compiled);
        var bad = new List<string>();
        foreach (var stage in LockedStageNames)
        {
            var rowRx = new Regex($@"^\|\s+{Regex.Escape(stage)}\b.*$", RegexOptions.Multiline);
            var m = rowRx.Match(text);
            if (!m.Success) continue; // already covered by the previous fact
            if (!unitRx.IsMatch(m.Value)) bad.Add($"{stage} → row has no parseable budget unit");
        }
        Assert.True(bad.Count == 0,
            "Unparseable budget rows in docs/perf-budgets.md:" + Environment.NewLine + string.Join(Environment.NewLine, bad));
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Repo root not found.");
    }
}
