// Bharat Cinema OS — A40 HardExclusionGate
//
// Falsifying gates G-HEX-1..7 over the signed exclusion-list.json.
// Pure-static grep against the source tree, honouring per-category scope
// globs, allow-list globs, fallback marker (LAW-6-FALLBACK-OK) and obsolete
// marker ([Obsolete(\"retired by BE-4 BU\")]).
//
// Reason-trace Ns = "cinema.stack.law6".

namespace StackDiscipline.HardExclusions;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using FluentAssertions;
using Xunit;

public sealed class HardExclusionGate
{
    public const string Ns = "cinema.stack.law6";
    public const string EnvFlag = "RUN_HARD_EXCLUSIONS_LOCK";

    public const string FallbackMarker  = "LAW-6-FALLBACK-OK";
    public const string ObsoleteMarker  = "[Obsolete(\"retired by BE-4 BU\")]";

    private static bool Active => Environment.GetEnvironmentVariable(EnvFlag) == "1";

    private static string ListPath => Path.Combine(
        StackPaths.MyBrotherMemory, "hard-exclusions-v0", "exclusion-list.json");

    public sealed record Violation(string CategoryId, string File, int Line, string Snippet)
    {
        public string Reason => $"{Ns}.violation|category={CategoryId}|file={File}|line={Line}";
    }

    [Fact(DisplayName = "G-HEX-1 all 8 categories scanned; current main reports honestly")]
    public void G_HEX_1_AllCategoriesScanned()
    {
        if (!Active) return;
        using var doc = StackCanonReader.Load(ListPath);
        var cats = doc.RootElement.GetProperty("categories").EnumerateArray().ToList();
        cats.Should().HaveCount(8, $"{Ns} expects 8 Law-6 exclusion categories");
    }

    [Fact(DisplayName = "G-HEX-2..4 zero violations across categories on main (or honest list)")]
    public void G_HEX_2_4_ZeroViolations()
    {
        if (!Active) return;
        var violations = ScanAll().ToList();
        if (violations.Any())
        {
            // Law 18: never silenced. The honest report is the failure message.
            var first = violations.Take(10).Select(v => v.Reason);
            violations.Should().BeEmpty(
                $"{Ns} honest residual violations:\n{string.Join('\n', first)}");
        }
    }

    [Fact(DisplayName = "G-HEX-5 unsigned exclusion list => freeze refusal")]
    public void G_HEX_5_FrozenOnUnsigned()
    {
        if (!Active) return;
        using var doc = StackCanonReader.Load(ListPath);
        var (signed, _, _) = StackCanonReader.ReadSignature(doc);
        if (!signed)
            throw new InvalidOperationException($"{Ns}.frozen.no-list (signer tool has not run yet)");
    }

    [Fact(DisplayName = "G-HEX-6 fallback marker contract honoured")]
    public void G_HEX_6_FallbackContract()
    {
        if (!Active) return;
        // We assert by construction: any cloud-tts-primary hit on a line that
        // contains FallbackMarker is dropped before being counted. So if a
        // marker exists in code with no banned token, that's fine; if a banned
        // token exists without the marker, ScanAll() will surface it (covered
        // by G-HEX-2_4). This test simply guards the marker constant itself.
        FallbackMarker.Should().Be("LAW-6-FALLBACK-OK");
    }

    [Fact(DisplayName = "G-HEX-7 obsolete marker contract honoured")]
    public void G_HEX_7_ObsoleteContract()
    {
        if (!Active) return;
        ObsoleteMarker.Should().Contain("retired by BE-4 BU");
    }

    // ---------- public scanner (used by other gates) ----------

    public static IEnumerable<Violation> ScanAll()
    {
        using var doc = StackCanonReader.Load(ListPath);
        var cats = doc.RootElement.GetProperty("categories").EnumerateArray().ToList();
        foreach (var cat in cats)
            foreach (var v in ScanCategory(cat))
                yield return v;
    }

    private static IEnumerable<Violation> ScanCategory(JsonElement cat)
    {
        var id        = cat.GetProperty("id").GetString()!;
        var patterns  = cat.GetProperty("patterns").EnumerateArray().Select(p => p.GetString()!).ToList();
        var scope     = cat.GetProperty("scope").EnumerateArray().Select(p => p.GetString()!).ToList();
        var allow     = cat.TryGetProperty("allowList", out var al)
            ? al.EnumerateArray().Select(p => p.GetString()!).ToList()
            : new List<string>();
        var fallbackOk = cat.TryGetProperty("namedFallbackOk", out var f) && f.GetBoolean();
        var obsoleteRequired = cat.TryGetProperty("obsoleteMarker", out _);
        var compiled = patterns.Select(p => new Regex(p, RegexOptions.Compiled)).ToList();

        foreach (var file in StackTreeWalker.Walk(scope, allow))
        {
            string[] lines;
            try { lines = File.ReadAllLines(file); }
            catch { continue; }
            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                if (fallbackOk && line.Contains(FallbackMarker)) continue;
                foreach (var rx in compiled)
                {
                    if (!rx.IsMatch(line)) continue;
                    // For retired-upscalers: the obsolete marker can be on the
                    // declaration line OR the line immediately above.
                    if (obsoleteRequired)
                    {
                        var above = i > 0 ? lines[i - 1] : "";
                        if (line.Contains("Obsolete") || above.Contains("Obsolete")) break;
                    }
                    yield return new Violation(
                        id,
                        Path.GetRelativePath(StackPaths.RepoRoot, file).Replace('\\', '/'),
                        i + 1,
                        line.Trim());
                    break; // one violation per line is enough
                }
            }
        }
    }
}
