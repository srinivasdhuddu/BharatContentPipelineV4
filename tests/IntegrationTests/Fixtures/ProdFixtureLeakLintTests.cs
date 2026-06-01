// P1.4 — Charter-fixture leak lint. Pure-static repo introspection.
// Asserts that no production source file under src/ uses fixture-only
// constants, the charter master seed (9999), the test-only fixed UTC
// string literal, or the deprecated beat fixture identifiers
// (`beat_i4_*`, `beat_ctve6`, `beat-i2`).
//
// Reason-trace Ns: cinema.prelaunch.fixture-purge.
// Source of truth: /memories/repo/PHASE_1_SUBPLAN.md - P1.4 DoD.

using System;
using System.IO;
using System.Linq;
using FluentAssertions;
using Xunit;

namespace IntegrationTests.Fixtures;

[Trait("Phase", "Prelaunch-P1.4-FixturePurge")]
public sealed class ProdFixtureLeakLintTests
{
    public const string Ns = "cinema.prelaunch.fixture-purge";

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException(Ns + "|repo-root-not-found");
    }

    private static string[] ProdFiles() =>
        Directory.EnumerateFiles(Path.Combine(RepoRoot(), "src"), "*.cs", SearchOption.AllDirectories).ToArray();

    private static string[] FindContaining(string needle) =>
        ProdFiles()
            .Where(p => File.ReadAllText(p).Contains(needle, StringComparison.Ordinal))
            .Select(p => Path.GetRelativePath(RepoRoot(), p).Replace('\\', '/'))
            .ToArray();

    [Fact]
    public void No_Production_Source_Contains_FixedFixtureUtc_Constant()
    {
        var hits = FindContaining("FixedFixtureUtc");
        hits.Should().BeEmpty(Ns + "|fixed-fixture-utc-still-in-src: " + string.Join(",", hits));
    }

    [Fact]
    public void No_Production_Source_Contains_FixedFixture_Suffix_Symbol()
    {
        // Generic regression guard for any *FixedFixture* / *FixtureUtc symbol
        // re-emerging on a prod type. Comments saying "fixture" stay allowed.
        var hits = ProdFiles()
            .Where(p =>
            {
                var t = File.ReadAllText(p);
                return t.Contains("FixedFixtureUtc", StringComparison.Ordinal)
                    || t.Contains("FixtureUtc =", StringComparison.Ordinal);
            })
            .Select(p => Path.GetRelativePath(RepoRoot(), p).Replace('\\', '/'))
            .ToArray();
        hits.Should().BeEmpty(Ns + "|fixture-utc-symbol-leak: " + string.Join(",", hits));
    }

    [Fact]
    public void No_Production_Source_Contains_Charter_Fixed_Utc_String_Literal()
    {
        // The literal string "2026-05-04T12:00:00Z" must not appear in prod.
        // Numeric construction `new(2026, 5, 4, ...)` for production canon
        // (CinemaOsSubdomainProbes.DeterministicProbeBootUtc) is allowed
        // because it isn't a fixture; the rename + comment make that clear.
        var needle = "\"2026-05-04T12:00:00Z\"";
        var hits = FindContaining(needle);
        hits.Should().BeEmpty(Ns + "|fixed-utc-literal-in-src: " + string.Join(",", hits));
    }

    [Fact]
    public void No_Production_Source_References_Charter_Master_Seed_9999()
    {
        var hits = ProdFiles()
            .Where(p =>
            {
                var text = File.ReadAllText(p);
                // word-boundary 9999 — avoid matching e.g. "199999".
                return System.Text.RegularExpressions.Regex.IsMatch(text, @"\b9999\b");
            })
            .Select(p => Path.GetRelativePath(RepoRoot(), p).Replace('\\', '/'))
            .ToArray();
        hits.Should().BeEmpty(Ns + "|master-seed-9999-in-src: " + string.Join(",", hits));
    }

    [Theory]
    [InlineData("beat_i4_")]
    [InlineData("beat_ctve6")]
    [InlineData("beat-i2")]
    public void No_Production_Source_References_Deprecated_Beat_Fixture_Id(string beatId)
    {
        var hits = FindContaining(beatId);
        hits.Should().BeEmpty(Ns + "|beat-fixture-leak[" + beatId + "]: " + string.Join(",", hits));
    }

    [Fact]
    public void Test_Fixtures_Folder_Holds_The_Moved_Constant()
    {
        // Sanity: the constant must live somewhere accessible to tests.
        var path = Path.Combine(RepoRoot(), "tests", "IntegrationTests", "Fixtures", "IntentTestFixtures.cs");
        File.Exists(path).Should().BeTrue(Ns + "|intent-test-fixtures-missing");
        File.ReadAllText(path).Should().Contain("\"2026-05-04T12:00:00Z\"",
            Ns + "|fixed-utc-literal-missing-from-test-fixtures");
    }

    [Fact]
    public void Probe_Boot_Timestamp_Renamed_To_Be_Non_Fixture()
    {
        // After P1.4, the probe class no longer calls its boot UTC "FixedUtc".
        var path = Path.Combine(RepoRoot(), "src", "OrchestratorService", "Stages", "CinemaOsSubdomainProbes.cs");
        var text = File.ReadAllText(path);
        text.Should().Contain("DeterministicProbeBootUtc",
            Ns + "|probe-boot-utc-rename-missing");
        text.Should().NotContain("FixedUtc",
            Ns + "|probe-still-uses-FixedUtc-name");
    }

    [Fact]
    public void Operator_Intent_Receipt_No_Longer_Exposes_FixedFixtureUtc()
    {
        var path = Path.Combine(RepoRoot(), "src", "SharedLibrary", "Intelligence", "Intent", "V1", "OperatorIntentReceipt.cs");
        File.ReadAllText(path).Should().NotContain("FixedFixtureUtc",
            Ns + "|operator-intent-still-leaks-fixed-fixture-utc");
    }

    [Fact]
    public void OperatorIntent_Tests_Use_Fixtures_Indirection_Not_Prod_Const()
    {
        var path = Path.Combine(RepoRoot(), "tests", "IntegrationTests", "Intent", "OperatorIntentTests.cs");
        var text = File.ReadAllText(path);
        text.Should().Contain("IntentTestFixtures.FixedUtc",
            Ns + "|intent-tests-not-using-fixtures-class");
        text.Should().NotContain("OperatorIntentReceipt.FixedFixtureUtc",
            Ns + "|intent-tests-still-reach-into-prod-const");
    }

    [Fact]
    public void No_Production_Source_Uses_Magic_Word_Charter_Triple_Outside_Approved_Sites()
    {
        // P1.5 — All live `ReceiptKeys.{D,E,N,Fixture}` and inline
        // `BigInteger(2753)` callsites have been migrated to IKeyProvider;
        // the only remaining occurrences of "2753" in src/ are doc-comment
        // mentions of the charter triple and the two approved sites
        // (ReceiptKeys.cs, CharterTripleKeyProvider.cs). Bound tightened
        // from ≤40 (pre-P1.5) to ≤22 (post-P1.5). Any new occurrence
        // requires a deliberate sub-plan call.
        var triple2753 = FindContaining("2753").Length;
        triple2753.Should().BeLessThanOrEqualTo(22,
            Ns + "|charter-triple-2753-footprint-expanded:" + triple2753);
    }
}
