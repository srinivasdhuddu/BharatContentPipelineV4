// Bharat Cinema OS · AIM-status honesty lock.
//
// Extends AIM-GATE-PRESENCE.1: that gate proved every pinned
// FalsifyingGateTestName class exists in the test assembly and has
// at least one [Fact]. It did NOT prove the class is non-trivial.
//
// A gate-class containing a single `[Fact] public void T() {}`
// would satisfy gate-presence and still inflate a "shipped"
// claim in CanonicalAimClaimEvidenceManifest. This gate closes
// that gap by asserting three honesty floors per pinned gate
// class — proving brother's "shipped" status is not a Potemkin
// village made of one trivial green test.
//
// Floors are calibrated against the WORST current gate class
// (BseInstrumentRenderLockGate: 145 lines, 10 facts, 17 asserts)
// with deliberate cushion:
//   MinFactCount       = 5
//   MinSourceLineFloor = 100
//   MinAssertionFloor  = 10
//
// 6 facts. 2 ungated structural pins + 4 IO/reflection facts gated
// on RUN_AIM_STATUS_HONESTY_LOCK=1.
//
// Reason-trace Ns = "aim.status.honesty.lock".

namespace StackDiscipline.PcduAim;

using System;
using System.IO;
using System.Linq;
using System.Reflection;
using FluentAssertions;
using SharedLibrary.Intelligence.Pcdu.V1;
using Xunit;

public sealed class AimStatusHonestyLockGate
{
    public const string Ns      = "aim.status.honesty.lock";
    public const string EnvFlag = "RUN_AIM_STATUS_HONESTY_LOCK";

    public const int MinFactCount       = 5;
    public const int MinSourceLineFloor = 100;
    public const int MinAssertionFloor  = 10;

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}/{detail}";

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        dir.Should().NotBeNull(Reason("repo-root-not-found"));
        return dir!.FullName;
    }

    private static string LocateGateSource(string root, string className)
    {
        var testsDir = Path.Combine(root, "tests");
        var hits = Directory.GetFiles(testsDir, $"{className}.cs", SearchOption.AllDirectories);
        hits.Length.Should().Be(1,
            Reason($"gate-class-source-not-resolvable-uniquely:{className}:hits={hits.Length}"));
        return hits[0];
    }

    // ─── G-ASH-1 (ungated): structural pins ─────────────────────────
    [Fact]
    public void G_ASH_1_pins()
    {
        EnvFlag.Should().Be("RUN_AIM_STATUS_HONESTY_LOCK", Reason("env-flag-renamed"));
        Ns.Should().Be("aim.status.honesty.lock",         Reason("ns-renamed"));
        MinFactCount.Should().Be(5,                       Reason("fact-floor-changed-without-audit"));
        MinSourceLineFloor.Should().Be(100,               Reason("line-floor-changed-without-audit"));
        MinAssertionFloor.Should().Be(10,                 Reason("assert-floor-changed-without-audit"));
    }

    // ─── G-ASH-2 (ungated): manifest pin count matches expectation ──
    [Fact]
    public void G_ASH_2_pinned_gate_names_count_is_twelve()
    {
        CanonicalAimClaimEvidenceManifest.ExpectedFalsifyingGateTestNames
            .Count.Should().Be(12, Reason("pinned-gate-name-count-drift"));
    }

    // ─── G-ASH-3: every pinned gate class is loadable via reflection ─
    [Fact]
    public void G_ASH_3_every_pinned_gate_class_loadable_in_test_assembly()
    {
        if (!Active) return;
        var asm   = Assembly.GetExecutingAssembly();
        var types = asm.GetTypes().Where(t => t.IsClass).ToList();
        foreach (var name in CanonicalAimClaimEvidenceManifest.ExpectedFalsifyingGateTestNames)
        {
            var match = types.SingleOrDefault(t => t.Name == name);
            match.Should().NotBeNull(Reason($"pinned-gate-class-not-loadable:{name}"));
        }
    }

    // ─── G-ASH-4: every pinned gate class has >= MinFactCount facts ──
    [Fact]
    public void G_ASH_4_every_pinned_gate_class_meets_fact_floor()
    {
        if (!Active) return;
        var asm   = Assembly.GetExecutingAssembly();
        var types = asm.GetTypes().Where(t => t.IsClass).ToList();
        foreach (var name in CanonicalAimClaimEvidenceManifest.ExpectedFalsifyingGateTestNames)
        {
            var match = types.Single(t => t.Name == name);
            var factCount = match.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Count(m => m.GetCustomAttributes(typeof(FactAttribute), inherit: false).Length > 0);
            factCount.Should().BeGreaterThanOrEqualTo(MinFactCount,
                Reason($"pinned-gate-class-below-fact-floor:{name}:facts={factCount}:floor={MinFactCount}"));
        }
    }

    // ─── G-ASH-5: every pinned gate class source >= MinSourceLineFloor ─
    [Fact]
    public void G_ASH_5_every_pinned_gate_source_meets_line_floor()
    {
        if (!Active) return;
        var root = RepoRoot();
        foreach (var name in CanonicalAimClaimEvidenceManifest.ExpectedFalsifyingGateTestNames)
        {
            var src   = LocateGateSource(root, name);
            var lines = File.ReadAllLines(src).Length;
            lines.Should().BeGreaterThanOrEqualTo(MinSourceLineFloor,
                Reason($"pinned-gate-source-below-line-floor:{name}:lines={lines}:floor={MinSourceLineFloor}"));
        }
    }

    // ─── G-ASH-6: every pinned gate source has >= MinAssertionFloor asserts ─
    //
    // Counts `.Should()` and `Assert.` occurrences. A class with
    // only trivial facts (e.g. `[Fact] public void T() {}`) will
    // be caught here even if it satisfies G-ASH-4's fact count.
    [Fact]
    public void G_ASH_6_every_pinned_gate_source_meets_assertion_floor()
    {
        if (!Active) return;
        var root = RepoRoot();
        foreach (var name in CanonicalAimClaimEvidenceManifest.ExpectedFalsifyingGateTestNames)
        {
            var src      = LocateGateSource(root, name);
            var contents = File.ReadAllText(src);
            var should   = CountOccurrences(contents, ".Should()");
            var asserts  = CountOccurrences(contents, "Assert.");
            var total    = should + asserts;
            total.Should().BeGreaterThanOrEqualTo(MinAssertionFloor,
                Reason($"pinned-gate-source-below-assertion-floor:{name}:asserts={total}:floor={MinAssertionFloor}"));
        }
    }

    private static int CountOccurrences(string haystack, string needle)
    {
        if (string.IsNullOrEmpty(needle)) return 0;
        var count = 0;
        var idx   = 0;
        while ((idx = haystack.IndexOf(needle, idx, StringComparison.Ordinal)) >= 0)
        {
            count++;
            idx += needle.Length;
        }
        return count;
    }
}
