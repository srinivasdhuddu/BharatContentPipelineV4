// Bharat Cinema OS · Phase U sub-step U.2 · forbidden-literal scanner.
//
// Pure-static deterministic scanner. Given:
//   - a root directory (typically the repo's src/ folder), and
//   - a signed ForbiddenLiteralManifest,
// returns a stable, sorted list of LeakSite records describing every
// occurrence of any forbidden literal in a *.cs file that does NOT live
// under an allowed path prefix and is NOT on a line carrying an allowed
// comment-tag token.
//
// Match semantics (U.3 sharpened, 2026-05-24):
//   The forbidden literals (krishna, arjuna, kurukshetra, mahabharata,   // FORBIDDEN-LITERAL-ALLOWED: scanner self-documentation of the 7-token match set.
//   bhagavad, rama, sita) are CHARACTER / PROPER-NOUN tokens, not       // FORBIDDEN-LITERAL-ALLOWED: scanner self-documentation (continued) of the 7-token match set.
//   sub-string fragments. A match requires ASCII-letter word boundaries
//   on BOTH sides of the literal. This prevents false positives such as:
//     - "dramatic", "drama", "IndianEpicDrama"  (would match `rama`)   // FORBIDDEN-LITERAL-ALLOWED: false-positive example documenting the boundary rule.
//     - "sitar", "hesitation", "GestureHesitation" (would match `sita`) // FORBIDDEN-LITERAL-ALLOWED: false-positive example documenting the boundary rule.
//     - "Raman" (the physicist; would match `rama`)                    // FORBIDDEN-LITERAL-ALLOWED: false-positive example (Raman physicist) documenting the boundary rule.
//   Boundary = start/end of string OR any non-ASCII-letter char
//   (digits, underscore, punctuation, whitespace all count as boundary,
//   matching Charter Rule 13's intent of catching proper-noun usage).
//
// Determinism contract:
//   - File order: case-insensitive ordinal sort on repo-relative path.
//   - Match order: ascending line then column.
//   - Comparison: case-insensitive ordinal on the literal token.
//   - Skipped: bin/, obj/ directories anywhere in the path.
//
// This scanner is the ground truth used by the Phase U U.2 / U.3 lock gates.
//
// Reason-trace Ns = "cinema.cast.registry.forbidden.scan".

namespace SharedLibrary.Intelligence.Cast.V1.Registry;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

public sealed record ForbiddenLiteralLeakSite(
    string RepoRelativePath,
    int    LineNumber,
    string MatchedLiteral,
    string LineText);

public static class ForbiddenLiteralScanner
{
    public const string Ns = "cinema.cast.registry.forbidden.scan";

    public static IReadOnlyList<ForbiddenLiteralLeakSite> Scan(string srcRoot, ForbiddenLiteralManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(srcRoot);
        ArgumentNullException.ThrowIfNull(manifest);

        if (!Directory.Exists(srcRoot))
            return Array.Empty<ForbiddenLiteralLeakSite>();

        // Normalise allowed prefixes to forward-slash + lowercase for compare.
        var allowedPrefixes = manifest.AllowedPathPrefixes
            .Select(p => Normalise(p))
            .ToArray();

        var allowedTags = manifest.AllowedCommentTagTokens.ToArray();

        var srcRootFull = Path.GetFullPath(srcRoot).TrimEnd('\\', '/');
        var repoRoot    = FindRepoRoot(srcRootFull) ?? srcRootFull;

        var files = Directory.EnumerateFiles(srcRoot, "*.cs", SearchOption.AllDirectories)
            .Where(p => !p.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            .Where(p => !p.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            .Select(p => new
            {
                Full = Path.GetFullPath(p),
                Rel  = Normalise(Path.GetRelativePath(repoRoot, p)),
            })
            .OrderBy(x => x.Rel, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var leaks = new List<ForbiddenLiteralLeakSite>();
        foreach (var file in files)
        {
            if (IsAllowedPath(file.Rel, allowedPrefixes)) continue;

            string[] lines;
            try { lines = File.ReadAllLines(file.Full); }
            catch (IOException)     { continue; }
            catch (UnauthorizedAccessException) { continue; }

            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                if (HasAllowedTag(line, allowedTags)) continue;

                foreach (var literal in manifest.ForbiddenLiterals)
                {
                    if (ContainsWholeWord(line, literal))
                    {
                        leaks.Add(new ForbiddenLiteralLeakSite(
                            RepoRelativePath: file.Rel,
                            LineNumber:       i + 1,
                            MatchedLiteral:   literal,
                            LineText:         line.TrimEnd()));
                    }
                }
            }
        }

        return leaks;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";

    private static bool IsAllowedPath(string repoRelativeForwardSlashLower, IReadOnlyList<string> allowedPrefixes)
    {
        foreach (var prefix in allowedPrefixes)
        {
            if (repoRelativeForwardSlashLower.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private static bool HasAllowedTag(string line, IReadOnlyList<string> allowedTags)
    {
        foreach (var tag in allowedTags)
        {
            if (line.IndexOf(tag, StringComparison.Ordinal) >= 0) return true;
        }
        return false;
    }

    // ASCII-letter word-boundary containment check. Case-insensitive.
    // Boundary = start/end of string OR any char that is NOT [a-zA-Z].
    // Digits and underscore COUNT AS BOUNDARY here — a token like
    // "krishna_warrior" still matches `krishna` because `_` is not a    // FORBIDDEN-LITERAL-ALLOWED: example token in boundary-rule documentation.
    // letter (Charter Rule 13 intent: proper-noun must not appear).
    private static bool ContainsWholeWord(string line, string token)
    {
        if (string.IsNullOrEmpty(token)) return false;
        int i = 0;
        while (i <= line.Length - token.Length)
        {
            int idx = line.IndexOf(token, i, StringComparison.OrdinalIgnoreCase);
            if (idx < 0) return false;
            bool leftOk  = idx == 0 || !IsAsciiLetter(line[idx - 1]);
            int  endIdx  = idx + token.Length;
            bool rightOk = endIdx == line.Length || !IsAsciiLetter(line[endIdx]);
            if (leftOk && rightOk) return true;
            i = idx + 1;
        }
        return false;
    }

    private static bool IsAsciiLetter(char c)
        => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');

    private static string Normalise(string path)
        => path.Replace('\\', '/').TrimStart('/').ToLowerInvariant();

    private static string? FindRepoRoot(string start)
    {
        var dir = new DirectoryInfo(start);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
                return dir.FullName;
            dir = dir.Parent;
        }
        return null;
    }
}
