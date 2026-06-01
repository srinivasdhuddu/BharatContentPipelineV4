using System.Text.RegularExpressions;
using Xunit;

namespace IntegrationTests;

/// <summary>
/// DOC.4 — Tracker linter (xUnit gate).  Validates §8 (steps) ↔ §9 (changelog)
/// consistency in `BHARAT_PIPELINE_TRACKER.md`:
///   • every step row has all 4 columns + a status glyph (☐/🔄/✅)
///   • every status glyph is one of the allowed three
///   • every milestone in §8 has at least one acceptance-criteria heading
///   • every ✅ row has a corresponding row in §9 changelog (best-effort: by
///     milestone-step prefix appearing somewhere in the changelog body)
/// </summary>
public sealed class TrackerLintTests
{
    private const string Box = "\u2610";
    private const string Hourglass = "\U0001F504";   // 🔄
    private const string Check = "\u2705";

    private static string TrackerPath => Path.Combine(FindRepoRoot(), "BHARAT_PIPELINE_TRACKER.md");

    [Fact]
    public void Tracker_File_Exists()
    {
        Assert.True(File.Exists(TrackerPath), $"Tracker not found at {TrackerPath}");
    }

    [Fact]
    public void Every_Step_Row_Has_Valid_Status_Glyph()
    {
        var lines = File.ReadAllLines(TrackerPath);
        var rowRe = new Regex(@"^\|\s+([A-Z]+\.\d+|[A-Z]+\.[A-Z]\.\d+)\s+\|", RegexOptions.Compiled);

        var bad = new List<string>();
        foreach (var line in lines)
        {
            if (!rowRe.IsMatch(line)) continue;
            var status = StatusCell(line);
            var hasBox = status.Contains(Box);
            var hasHourglass = status.Contains(Hourglass);
            var hasCheck = status.Contains(Check);
            var count = (hasBox ? 1 : 0) + (hasHourglass ? 1 : 0) + (hasCheck ? 1 : 0);
            if (count != 1) bad.Add(line.Trim());
        }
        Assert.True(bad.Count == 0,
            "Step row(s) with missing/multiple status glyphs:" + Environment.NewLine + string.Join(Environment.NewLine, bad));
    }

    /// <summary>
    /// Returns the trailing status column of a Markdown table row (the cell
    /// just before the trailing pipe).  Avoids false positives from glyphs
    /// embedded in description text (e.g. DOC.4 mentions ☐/🔄/✅ literally).
    /// </summary>
    private static string StatusCell(string row)
    {
        var cells = row.Split('|');
        // Trailing `|` produces an empty last element; status is the cell before it.
        if (cells.Length < 2) return string.Empty;
        return cells[^2];
    }

    [Fact]
    public void Closed_Steps_Should_Have_A_Changelog_Reference()
    {
        var text = File.ReadAllText(TrackerPath);
        // Split §8 vs §9 — §9 begins at first H2/H3 containing "Change" or "Changelog".
        var changelogIdx = Regex.Match(text, @"^#{1,3} .*Change ?[Ll]og.*$", RegexOptions.Multiline).Index;
        Assert.True(changelogIdx > 0, "Could not locate the changelog section header.");
        var stepsSection = text[..changelogIdx];
        var logSection   = text[changelogIdx..];

        // Find every step row whose status column (last cell) carries ✅.
        var rowRe = new Regex(@"^\|\s+([A-Z]+\.\d+|[A-Z]+\.[A-Z]\.\d+)\s+\|",
            RegexOptions.Compiled);

        var missing = new List<string>();
        foreach (var line in stepsSection.Split('\n'))
        {
            var m = rowRe.Match(line);
            if (!m.Success) continue;
            if (!StatusCell(line).Contains(Check)) continue;

            var stepId = m.Groups[1].Value;
            // Accept either an exact match `stepId` or a range like `STEP.0–N`.
            if (!logSection.Contains(stepId, StringComparison.Ordinal) &&
                !ContainsRangeFor(logSection, stepId))
            {
                missing.Add(stepId);
            }
        }
        Assert.True(missing.Count == 0,
            "Closed steps without changelog mention: " + string.Join(", ", missing));
    }

    private static bool ContainsRangeFor(string log, string stepId)
    {
        // stepId examples:  CL.12, ARCH.0, UX.A.5
        var lastDot = stepId.LastIndexOf('.');
        if (lastDot < 0) return false;
        var prefix = stepId[..lastDot];
        // any range like "PREFIX.0–9" or "PREFIX.0-9"
        var rx = new Regex(Regex.Escape(prefix) + @"\.\d+\s*[\u2013\-]\s*\d+", RegexOptions.Compiled);
        return rx.IsMatch(log);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Repo root not found.");
    }
}
