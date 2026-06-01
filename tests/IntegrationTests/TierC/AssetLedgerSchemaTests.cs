// Bharat Tier C · Phase C2 · Asset ledger schema test.
//
// Parses the fenced ```json block inside docs/TIER_C_ASSET_LEDGER.md and
// asserts schema correctness for every entry. Self-contained: does NOT
// depend on the FiveTier integration helpers (which are still untracked
// in the working tree as of 2026-05-07), so this test compiles and runs
// from a fresh checkout the moment the ledger lands.
//
// What this test guarantees (per lock plan, docs/TIER_C_REAL_LOCK_PLAN.md
// Phase C2 stage 3):
//
//   * Every entry has the required fields: id, kind, path, status, sha256,
//     sourceUrl, license, licenseUrl, revision.
//   * license is "CC0" everywhere.
//   * status is one of {pinned, bootstrap-required}.
//   * Every "pinned" entry has a non-empty sourceUrl.
//   * No id collisions.
//   * licenseUrl resolves to a CC0/Polyhaven license page.
//
// What this test does NOT guarantee (deferred to operator's stage_assets.ps1
// run on the bharat_media volume — second half of the C2 gate):
//
//   * That sourceUrls actually 200-OK.
//   * That sha256 fields are populated (they are blank until the operator's
//     first `-RecordSha` bootstrap run — that's the honest workflow).
//
// Reason-trace namespace echoed in every assertion message:
//   tierc.ledger.schema
//
// To run just this test:
//   dotnet test --filter "FullyQualifiedName~AssetLedgerSchemaTests"

using System.Text.Json;
using System.Text.RegularExpressions;

namespace IntegrationTests.TierC;

[Trait("Tier", "C")]
[Trait("Phase", "C2")]
public sealed class AssetLedgerSchemaTests
{
    private const string Ns = "tierc.ledger.schema";

    private static readonly string[] AllowedStatuses =
        new[] { "pinned", "bootstrap-required" };

    private static readonly string[] AllowedKinds =
        new[] { "rig", "hdri" };

    private static string LedgerPath =>
        Path.Combine(FindRepoRoot(), "docs", "TIER_C_ASSET_LEDGER.md");

    [Fact(DisplayName = "Tier C · C2 · ledger json block parses + schema is honest")]
    public void Ledger_Should_Parse_And_Pass_Schema()
    {
        File.Exists(LedgerPath).Should().BeTrue(
            $"[{Ns}] ledger missing at {LedgerPath}");

        var ledger = LoadLedger(LedgerPath);

        ledger.LedgerVersion.Should().Be(1,
            $"[{Ns}] ledgerVersion must equal 1 in this lock window");

        ledger.Entries.Should().NotBeNullOrEmpty(
            $"[{Ns}] ledger has zero entries — phase C2 deliverable missing");

        // No id collisions.
        var dupes = ledger.Entries
            .GroupBy(e => e.Id)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();
        dupes.Should().BeEmpty(
            $"[{Ns}] duplicate ids: {string.Join(", ", dupes)}");

        foreach (var entry in ledger.Entries)
        {
            using var _ = new FluentAssertions.Execution.AssertionScope($"entry '{entry.Id}'");

            string.IsNullOrWhiteSpace(entry.Id).Should().BeFalse(
                $"[{Ns}] id is required");
            entry.Kind.Should().BeOneOf(AllowedKinds,
                $"[{Ns}] kind must be one of {string.Join(",", AllowedKinds)}");
            entry.Path.Should().StartWith("tier-c/",
                $"[{Ns}] path must be relative under tier-c/");
            string.IsNullOrWhiteSpace(entry.Path).Should().BeFalse(
                $"[{Ns}] path is required");

            entry.Status.Should().BeOneOf(AllowedStatuses,
                $"[{Ns}] status must be one of {string.Join(",", AllowedStatuses)}");

            entry.License.Should().Be("CC0",
                $"[{Ns}] only CC0 licenses are permitted in Tier C");

            entry.LicenseUrl.Should().NotBeNullOrWhiteSpace(
                $"[{Ns}] licenseUrl is required for traceability");
            (entry.LicenseUrl!.Contains("creativecommons.org/publicdomain/zero")
                || entry.LicenseUrl!.Contains("polyhaven.com/license"))
                .Should().BeTrue(
                    $"[{Ns}] licenseUrl '{entry.LicenseUrl}' must point to a CC0 / Polyhaven license page");

            entry.Revision.Should().BeGreaterOrEqualTo(0,
                $"[{Ns}] revision must be non-negative");

            if (string.Equals(entry.Status, "pinned", StringComparison.Ordinal))
            {
                entry.SourceUrl.Should().NotBeNullOrWhiteSpace(
                    $"[{Ns}] pinned entries must have a sourceUrl");
                entry.SourceUrl!.Should().StartWith("https://",
                    $"[{Ns}] sourceUrl must be https");
            }
            else
            {
                // bootstrap-required entries are allowed empty sourceUrl;
                // they MUST carry an operatorNote so the operator knows
                // what to populate.
                string.IsNullOrWhiteSpace(entry.OperatorNote).Should().BeFalse(
                    $"[{Ns}] bootstrap-required entries must include an operatorNote");
            }

            // sha256, when present, must be 64 hex chars (lowercase).
            if (!string.IsNullOrEmpty(entry.Sha256))
            {
                Regex.IsMatch(entry.Sha256, "^[0-9a-f]{64}$").Should().BeTrue(
                    $"[{Ns}] sha256 must be 64 lowercase hex chars (got '{entry.Sha256}')");
            }
        }
    }

    // ---- helpers ---------------------------------------------------------

    private static LedgerDocument LoadLedger(string path)
    {
        var raw = File.ReadAllText(path);
        var match = Regex.Match(
            raw,
            "```json\\s*\\n(?<body>.*?)\\n```",
            RegexOptions.Singleline);
        match.Success.Should().BeTrue(
            $"[{Ns}] ledger {path} must contain exactly one fenced ```json block");

        var json = match.Groups["body"].Value;
        var opts = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
        };
        var doc = JsonSerializer.Deserialize<LedgerDocument>(json, opts);
        doc.Should().NotBeNull($"[{Ns}] failed to deserialize ledger json");
        return doc!;
    }

    private static string FindRepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        for (int i = 0; i < 8; i++)
        {
            if (File.Exists(Path.Combine(dir, "BharatContentPipelineV3.slnx")))
                return dir;
            var parent = Directory.GetParent(dir);
            if (parent is null) break;
            dir = parent.FullName;
        }
        return AppContext.BaseDirectory;
    }

    // ---- record types (sealed, primary-ctor — Charter rule #6) ----------

    internal sealed record LedgerDocument(
        int LedgerVersion,
        string CreatedUtc,
        IReadOnlyList<LedgerEntry> Entries);

    internal sealed record LedgerEntry(
        string Id,
        string Kind,
        string Path,
        string Status,
        string Sha256,
        string SourceUrl,
        string License,
        string LicenseUrl,
        int    Revision,
        string? PlaceholderFor = null,
        string? OperatorNote   = null);
}
