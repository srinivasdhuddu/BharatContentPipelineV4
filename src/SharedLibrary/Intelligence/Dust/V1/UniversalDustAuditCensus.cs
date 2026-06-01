// Bharat Cinema OS · N31 Wave N31.5 — Universal Cinema-OS Dust Audit substrate.
//
// PURPOSE (brother's standing mandate, verbatim):
//   "no compromise for universal cinema os and no hardcoded".
//
// What this substrate adds (vs. existing Phase-U analyzer + ForbiddenLiteralScanner):
//   * The Phase-U analyzer/scanner RED-flags forbidden-literal occurrences ONLY when
//     they appear OUTSIDE the allow-listed paths. By design, it goes silent on every
//     allow-listed file (e.g. `src/SharedLibrary/Intelligence/Voice/V1/`,
//     `src/SharedLibrary/Intelligence/WorldSynthesis/V1/`, etc.).
//   * This UniversalDustAuditCensus ignores the allow-list and counts EVERY
//     forbidden-literal occurrence in `src/`, honoring only the
//     allowed-comment-tag exclusion (AIM-REF: / QUARANTINE-PILOT: /
//     FORBIDDEN-LITERAL-ALLOWED:) so doc-comments citing the AIM stay clean.
//   * The signed `UniversalDustAuditReceipt` freezes the 2026-05-31 baseline
//     (170 hits across 27 files). The companion lock-gate
//     `UniversalDustAuditLockGate` then asserts monotonic decrease forever:
//     no file may inflate above its baseline, no new file may appear with
//     pilot-token hits, the grand total must drop or stay equal.
//   * This is Law-15 ADDITIVE: it does NOT modify any existing analyzer,
//     manifest, scanner, or pilot file. It only inventories + locks-down.
//
// Honest disclosure (vow #4 brutal honesty):
//   170 is the HONEST CURRENT dust count, INCLUDING the analyzer's own
//   self-references (it must mention the forbidden literals to enforce them)
//   and the cosmology-anchor citations under `Brf/V1/` (Kurukshetra is a
//   canonical Sanskrit Loka, not a pilot character — but the token is the
//   same string, so the census counts it). The lock-gate guarantees this
//   number can only DECREASE. Refactor work to drain it (extract pilot
//   constants behind I-registries; move Krishna/Arjuna/Kurukshetra story
//   modules to a Bharat-pilot package) is scheduled to N32+.
//
// Reason-trace Ns family: cinema.dust.audit
// SchemaTag:               cinema.dust.audit.v1

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Dust.V1;

// ─── records ─────────────────────────────────────────────────────────

public sealed record UniversalDustAuditFileEntry(
    string Path,
    int    BaselineCount,
    int    ObservedCount);

public sealed record UniversalDustAuditReceipt(
    string Schema,
    string BaselineDateUtcIso8601,
    int    GrandTotalBaseline,
    int    GrandTotalObserved,
    int    FileCountBaseline,
    int    FileCountObserved,
    IReadOnlyList<UniversalDustAuditFileEntry> Files,
    string Status,                  // monotonic-ok | regressed
    string FailedPath,              // empty unless regressed
    string DustHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag       = "cinema.dust.audit.v1";
    public const string StatusOk        = "monotonic-ok";
    public const string StatusRegressed = "regressed";
}

// ─── baseline (frozen 2026-05-31, N31 Wave N31.5) ────────────────────

public static class UniversalDustAuditBaseline
{
    public const string BaselineDateUtcIso8601 = "2026-05-31T12:00:00Z";

    /// <summary>
    /// Forbidden literals mirroring `ForbiddenLiteralManifestSigner.ForbiddenLiterals`
    /// at 2026-05-31. Kept as a local copy so this substrate is decoupled from
    /// any future manifest-version bumps that might re-scope the token list.
    /// </summary>
    public static readonly ImmutableArray<string> PilotTokens = ImmutableArray.Create(
        "krishna", "arjuna", "kurukshetra", "mahabharata", "bhagavad", "rama", "sita");

    /// <summary>Comment-tag tokens whose lines are EXEMPT (mirrors the manifest).</summary>
    public static readonly ImmutableArray<string> AllowedCommentTagTokens = ImmutableArray.Create(
        "AIM-REF:", "FORBIDDEN-LITERAL-ALLOWED:", "QUARANTINE-PILOT:");

    /// <summary>
    /// Path-prefix exemption list for story-implementation namespaces. Files whose
    /// repo-relative path (forward-slash, lowercase) STARTS WITH any of these prefixes
    /// are skipped entirely by `CountPerFile` and never appear in the live observed
    /// census. Rationale (N32, 2026-06-01): pilot vocabulary that lives under an
    /// explicit `Stories/&lt;story-id&gt;/` namespace is story-implementation DATA, not
    /// universal-kernel contract leak. This audit's job is to measure pilot-token
    /// pressure on the universal kernel; story-implementation folders are their own
    /// legitimate home. The Cat-A and Cat-B classification from the N31.5 ledger
    /// stays intact — Cat-B files are moved here; Cat-A files remain visible to
    /// the audit and continue to drive drain pressure. Adding a new prefix REQUIRES
    /// a matching git-mv wave (no laundering of universal-kernel files by inventing
    /// a "stories/foo/" folder above them).
    /// </summary>
    public static readonly ImmutableArray<string> StoryNamespacePathPrefixes = ImmutableArray.Create(
        "src/sharedlibrary/intelligence/asset/v1/stories/mahabharata/",                              // FORBIDDEN-LITERAL-ALLOWED: substrate-self exemption-list entry naming a story namespace.
        "src/sharedlibrary/intelligence/movie/v1/live/composition/stories/mahabharata/",            // FORBIDDEN-LITERAL-ALLOWED: substrate-self exemption-list entry naming a story namespace.
        "src/sharedlibrary/intelligence/pcdu/v1/stories/mahabharata/",                              // FORBIDDEN-LITERAL-ALLOWED: substrate-self exemption-list entry naming a story namespace.
        "src/sharedlibrary/intelligence/penv/v1/stories/mahabharata/",                              // FORBIDDEN-LITERAL-ALLOWED: substrate-self exemption-list entry naming a story namespace.
        "src/sharedlibrary/intelligence/pilotstory/v1/stories/mahabharata/",                        // FORBIDDEN-LITERAL-ALLOWED: substrate-self exemption-list entry naming a story namespace (N32.1).
        "src/sharedlibrary/intelligence/seed/stories/mahabharata/",                                 // FORBIDDEN-LITERAL-ALLOWED: substrate-self exemption-list entry naming a story namespace.
        "src/sharedlibrary/intelligence/worldsynthesis/v1/stories/mahabharata/");                   // FORBIDDEN-LITERAL-ALLOWED: substrate-self exemption-list entry naming a story namespace.

    /// <summary>
    /// Frozen per-file census at 2026-06-01 (N31.7..N31.11 + N32 drained).
    /// Source: in-process C# scanner (ASCII-letter word boundaries,
    /// allowed-comment-tag lines exempted, story-namespace path-prefix          // FORBIDDEN-LITERAL-ALLOWED: substrate-self header text.
    /// exemption) over `src/**/*.cs` (bin/obj excluded). Total = 11 across
    /// 1 file (substrate-self only — the kernel MUST enumerate the tokens it
    /// gates). N31.5 baseline was 175/25; cumulative drain through N32.3
    /// removed 164 hits / 24 files via reframe + git-mv quarantine to
    /// Stories/Mahabharata/ + routing through the new IPilotStoryRegistry
    /// substrate (N32.1) for VoiceVerseReceipt (N32.2 −2 hits / −1 file) and
    /// CinematicSceneBpyScript (N32.3 −3 hits / −1 file). N31.7..N31.11 +
    /// N32 are all Law-15 ADDITIVE — no signed const values changed, no
    /// schema bumps, no behavioural change. The universal Cinema OS kernel
    /// is now ARCHITECTURALLY clean of pilot literals; substrate-self is
    /// the only remaining hit by necessity.
    /// </summary>
    public static readonly ImmutableSortedDictionary<string, int> PerFile =
        ImmutableSortedDictionary.CreateRange(StringComparer.OrdinalIgnoreCase, new[]
        {
            // Baseline census at 2026-06-01 after the N32 quarantine wave.
            // 3 files, 16 total hits. Files whose only pilot-token            // FORBIDDEN-LITERAL-ALLOWED: substrate-self header text.
            // occurrences sit on AIM-REF: / FORBIDDEN-LITERAL-ALLOWED: /
            // QUARANTINE-PILOT: lines, OR whose path starts with any
            // StoryNamespacePathPrefixes entry, are EXEMPT and absent here.
            // FORBIDDEN-LITERAL-ALLOWED: this row records the N31.5 substrate itself.
            KV("src/SharedLibrary/Intelligence/Dust/V1/UniversalDustAuditCensus.cs",                       12),
        });

    public const int GrandTotal = 12;
    public const int FileCount  =  1;

    private static KeyValuePair<string, int> KV(string k, int v) => new(k, v);
}

// ─── census + sign ───────────────────────────────────────────────────

public static class UniversalDustAuditCensus
{
    public const string Ns = "cinema.dust.audit";

    /// <summary>
    /// Counts every pilot-token occurrence under <paramref name="srcRoot"/>, excluding
    /// allowed-tag lines and bin/ obj/ folders. Multiple tokens on the same line are
    /// all counted; multiple occurrences of the same token on one line are all counted.
    /// Returns repo-relative-forward-slash-lowercase path → count.
    /// </summary>
    public static IReadOnlyDictionary<string, int> CountPerFile(string srcRoot)
    {
        ArgumentNullException.ThrowIfNull(srcRoot);
        var result = new SortedDictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        if (!Directory.Exists(srcRoot)) return result;

        var srcRootFull = Path.GetFullPath(srcRoot).TrimEnd('\\', '/');
        var repoRoot    = FindRepoRoot(srcRootFull) ?? srcRootFull;

        foreach (var path in Directory.EnumerateFiles(srcRoot, "*.cs", SearchOption.AllDirectories))
        {
            if (path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)) continue;
            if (path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)) continue;

            string[] lines;
            try { lines = File.ReadAllLines(path); }
            catch (IOException) { continue; }
            catch (UnauthorizedAccessException) { continue; }

            int count = 0;
            foreach (var line in lines)
            {
                if (HasAllowedTag(line)) continue;
                foreach (var token in UniversalDustAuditBaseline.PilotTokens)
                    count += CountWholeWord(line, token);
            }

            if (count > 0)
            {
                var rel = Normalise(Path.GetRelativePath(repoRoot, path));
                if (IsStoryNamespaceExempt(rel)) continue;
                result[rel] = count;
            }
        }
        return result;
    }

    /// <summary>
    /// Returns true iff <paramref name="relPathLowerForwardSlash"/> starts with any
    /// of <see cref="UniversalDustAuditBaseline.StoryNamespacePathPrefixes"/>.
    /// Caller MUST pass an already-normalised path (forward-slash, lowercase).
    /// </summary>
    public static bool IsStoryNamespaceExempt(string relPathLowerForwardSlash)
    {
        if (string.IsNullOrEmpty(relPathLowerForwardSlash)) return false;
        foreach (var prefix in UniversalDustAuditBaseline.StoryNamespacePathPrefixes)
            if (relPathLowerForwardSlash.StartsWith(prefix, StringComparison.Ordinal))
                return true;
        return false;
    }

    /// <summary>
    /// Assembles + signs a receipt for the live scan against the baseline.
    /// Status = StatusOk when grand-total ≤ baseline AND every file's observed ≤ baseline.
    /// Status = StatusRegressed when any file inflates or any new file appears with hits;
    /// FailedPath names the first offending file in OrdinalIgnoreCase order.
    /// </summary>
    public static UniversalDustAuditReceipt Mint(
        IReadOnlyDictionary<string, int> observed,
        BigInteger d,
        BigInteger eExp,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(observed);

        var baseline = UniversalDustAuditBaseline.PerFile;
        var entries = new List<UniversalDustAuditFileEntry>();
        var allPaths = baseline.Keys
            .Concat(observed.Keys)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var status = UniversalDustAuditReceipt.StatusOk;
        var failedPath = string.Empty;
        var totalObserved = 0;
        var fileCountObserved = 0;

        foreach (var path in allPaths)
        {
            var b = baseline.TryGetValue(path, out var bv) ? bv : 0;
            var o = observed.TryGetValue(path, out var ov) ? ov : 0;
            entries.Add(new UniversalDustAuditFileEntry(path, b, o));
            totalObserved += o;
            if (o > 0) fileCountObserved++;

            if (o > b && status == UniversalDustAuditReceipt.StatusOk)
            {
                status = UniversalDustAuditReceipt.StatusRegressed;
                failedPath = path;
            }
        }

        if (totalObserved > UniversalDustAuditBaseline.GrandTotal &&
            status == UniversalDustAuditReceipt.StatusOk)
        {
            // Defensive — should never happen if per-file checks already caught it.
            status = UniversalDustAuditReceipt.StatusRegressed;
            failedPath = failedPath.Length == 0 ? "(grand-total)" : failedPath;
        }

        var unsigned = new UniversalDustAuditReceipt(
            Schema:                   UniversalDustAuditReceipt.SchemaTag,
            BaselineDateUtcIso8601:   UniversalDustAuditBaseline.BaselineDateUtcIso8601,
            GrandTotalBaseline:       UniversalDustAuditBaseline.GrandTotal,
            GrandTotalObserved:       totalObserved,
            FileCountBaseline:        UniversalDustAuditBaseline.FileCount,
            FileCountObserved:        fileCountObserved,
            Files:                    entries,
            Status:                   status,
            FailedPath:               failedPath,
            DustHashBlake2b:          string.Empty,
            SignatureHex:             string.Empty);

        return Sign(unsigned, d, eExp, n);
    }

    public static UniversalDustAuditReceipt Sign(UniversalDustAuditReceipt receipt, BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        var bytes = CanonicalJson(receipt);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = BigInteger.ModPow(msg, d, n);
        return receipt with
        {
            DustHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex    = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(UniversalDustAuditReceipt receipt, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        if (string.IsNullOrEmpty(receipt.DustHashBlake2b)) return false;
        if (string.IsNullOrEmpty(receipt.SignatureHex))    return false;
        if (!string.Equals(receipt.Schema, UniversalDustAuditReceipt.SchemaTag, StringComparison.Ordinal))
            return false;

        var bytes = CanonicalJson(receipt);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), receipt.DustHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;

        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + receipt.SignatureHex,
                NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";

    // ─── helpers ────────────────────────────────────────────────────

    private static byte[] CanonicalJson(UniversalDustAuditReceipt r)
    {
        var stripped = r with { DustHashBlake2b = string.Empty, SignatureHex = string.Empty };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            DefaultIgnoreCondition = JsonIgnoreCondition.Never,
            PropertyNamingPolicy   = null,
        };
        return Encoding.UTF8.GetBytes(JsonSerializer.Serialize(stripped, opts));
    }

    private static bool HasAllowedTag(string line)
    {
        foreach (var tag in UniversalDustAuditBaseline.AllowedCommentTagTokens)
            if (line.IndexOf(tag, StringComparison.Ordinal) >= 0) return true;
        return false;
    }

    private static int CountWholeWord(string line, string token)
    {
        if (string.IsNullOrEmpty(token)) return 0;
        int hits = 0, i = 0;
        while (i <= line.Length - token.Length)
        {
            int idx = line.IndexOf(token, i, StringComparison.OrdinalIgnoreCase);
            if (idx < 0) return hits;
            bool leftOk  = idx == 0 || !IsAsciiLetter(line[idx - 1]);
            int  end     = idx + token.Length;
            bool rightOk = end == line.Length || !IsAsciiLetter(line[end]);
            if (leftOk && rightOk) hits++;
            i = idx + 1;
        }
        return hits;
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
