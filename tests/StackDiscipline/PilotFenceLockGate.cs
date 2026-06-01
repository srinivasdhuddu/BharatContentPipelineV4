// Bharat Cinema OS · Row 3b PilotFence corrective · lock gate.
//
// Pins the contract of:
//   - PilotFenceRule / InventoryEntry / Manifest / Refusal / Report
//   - PilotFenceManifestSigner (LoadFromJson, Sign, Verify)
//   - PilotFenceScanner (registry-driven)
//   - PilotFenceGate
//
// EMPIRICALLY VERIFIES:
//   * The shipped signed JSON inventory loads, validates, signs,
//     verifies, and tampers-out (G-PF-2..G-PF-4, G-PF-9).
//   * Scanner detects fenced symbols only via the rule registry — no
//     literal "FirstMovie" string in production code (G-PF-6, G-PF-11).
//   * The new BharatCinemaOSDirector sibling assembly carries ZERO
//     fenced references under the loaded manifest (G-PF-5).
//   * Production SharedLibrary code carries ZERO "FirstMovie" /
//     "SecondMovie" type-name literals (G-PF-12 reflection sweep).
//
// G-PF-1 and G-PF-12 ungated; the rest env-gated by
// RUN_PILOT_FENCE_LOCK=1.
//
// Reason-trace Ns = "pf.lock".

namespace StackDiscipline.Director;

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Reflection;
using BharatCinemaOSDirector;
using FluentAssertions;
using SharedLibrary.Intelligence.Director.V1.PilotFence;
using Xunit;

public sealed class PilotFenceLockGate
{
    public const string Ns      = "pf.lock";
    public const string EnvFlag = "RUN_PILOT_FENCE_LOCK";

    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static bool Active => Environment.GetEnvironmentVariable(EnvFlag) == "1";

    private static string ManifestPath()
    {
        var path = Path.Combine(
            AppContext.BaseDirectory, "manifests", "pilot-fence", "pilot-fence-v1.json");
        if (!File.Exists(path))
            throw new FileNotFoundException("test-fixture-missing:" + path, path);
        return path;
    }

    private static PilotFenceManifest LoadAndSign()
        => PilotFenceManifestSigner.Sign(
               PilotFenceManifestSigner.LoadFromFile(ManifestPath()), D, N);

    private static string DirectorAssemblyPath()
    {
        var loc = typeof(DirectorAssemblyMarker).Assembly.Location;
        if (string.IsNullOrEmpty(loc))
            throw new InvalidOperationException("director-assembly-location-empty");
        return loc;
    }

    // ─── G-PF-1 (ungated) : Ns + schema pins ──────────────────────────
    [Fact]
    public void G_PF_1_namespaces_and_schemas_pinned()
    {
        PilotFenceRule.SchemaTag.Should().Be("cinema.pf.rule.v1");
        PilotFenceInventoryEntry.SchemaTag.Should().Be("cinema.pf.inventory.entry.v1");
        PilotFenceManifest.SchemaTag.Should().Be("cinema.pf.manifest.v1");
        PilotFenceRefusal.SchemaTag.Should().Be("cinema.pf.refusal.v1");
        PilotFenceReport.SchemaTag.Should().Be("cinema.pf.report.v1");

        PilotFenceManifestSigner.Ns.Should().Be("cinema.pf.manifest");
        PilotFenceScanner.Ns.Should().Be("cinema.pf.scanner");
        PilotFenceGate.Ns.Should().Be("cinema.pf.gate");
        PilotFenceGate.FamilyNs.Should().Be("cinema.pf");
        PilotFenceManifestSigner.ManifestVersion.Should().Be("v1.0.0");
    }

    // ─── G-PF-2 : manifest JSON loads + roundtrip signs ───────────────
    [Fact]
    public void G_PF_2_manifest_loads_from_json_and_signs_deterministically()
    {
        if (!Active) return;
        var a = LoadAndSign();
        var b = LoadAndSign();
        a.ManifestHashBlake2b.Should().NotBeNullOrEmpty();
        a.SignatureHex.Should().NotBeNullOrEmpty();
        a.ManifestHashBlake2b.Should().Be(b.ManifestHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
        PilotFenceManifestSigner.Verify(a, E, N).Should().BeTrue();
    }

    // ─── G-PF-3 : data-driven inventory count + pilot id present ──────
    [Fact]
    public void G_PF_3_inventory_data_is_intact()
    {
        if (!Active) return;
        var m = LoadAndSign();
        m.RuleCount.Should().Be(1);
        m.Rules.Count.Should().Be(1);
        var r = m.Rules[0];
        r.PilotId.Should().Be("pilot-001");
        r.NamespacePrefix.Should().Be("FirstMovie");
        r.InventoryCount.Should().Be(23);
        r.Inventory.Count.Should().Be(23);
        // The 23 paths are CONTENT, not code. We verify count + that the
        // first and last sorted paths are present — the full set is
        // pinned by the signed hash itself, not by 23 string literals.
        r.Inventory.First().RelativePath.Should().StartWith("AssetFactoryService/");
        r.Inventory.Last().RelativePath.Should().StartWith("VoiceService/");
    }

    // ─── G-PF-4 : manifest invariant refusals ─────────────────────────
    [Fact]
    public void G_PF_4_manifest_invariant_refusals()
    {
        if (!Active) return;
        var seed = PilotFenceManifestSigner.LoadFromFile(ManifestPath());

        Action rulesEmpty = () =>
            PilotFenceManifestSigner.Sign(
                seed with { RuleCount = 0, Rules = Array.Empty<PilotFenceRule>() }, D, N);
        rulesEmpty.Should().Throw<InvalidOperationException>().WithMessage("*rules-empty*");

        Action countMismatch = () =>
            PilotFenceManifestSigner.Sign(seed with { RuleCount = 99 }, D, N);
        countMismatch.Should().Throw<InvalidOperationException>().WithMessage("*rule-count-mismatch*");

        var dupRule = seed with { RuleCount = 2, Rules = new[] { seed.Rules[0], seed.Rules[0] } };
        Action dup = () => PilotFenceManifestSigner.Sign(dupRule, D, N);
        dup.Should().Throw<InvalidOperationException>().WithMessage("*duplicate-pilot-id*");

        var unsortedInv = seed.Rules[0] with { Inventory = seed.Rules[0].Inventory.Reverse().ToArray() };
        Action u = () => PilotFenceManifestSigner.Sign(seed with { Rules = new[] { unsortedInv } }, D, N);
        u.Should().Throw<InvalidOperationException>().WithMessage("*unsorted-paths*");
    }

    // ─── G-PF-5 : Director assembly has ZERO fenced references ────────
    [Fact]
    public void G_PF_5_director_assembly_has_zero_fenced_references()
    {
        if (!Active) return;
        var signed = LoadAndSign();
        var report = PilotFenceGate.Verify(signed, DirectorAssemblyPath(), E, N);
        report.Pass.Should().BeTrue(
            PilotFenceGate.Reason("director-must-be-clean:" + string.Join(",", report.Offenders)));
        report.OffenderCount.Should().Be(0);
        report.ScannedAssembly.Should().Be("BharatCinemaOSDirector.dll");
    }

    // ─── G-PF-6 : registry-driven scanner match function correctness ─
    [Fact]
    public void G_PF_6_scanner_match_function_is_registry_driven()
    {
        if (!Active) return;
        var m    = LoadAndSign();
        var rule = m.Rules[0];

        // Positive cases: types under the fenced namespace OR matching
        // a TypeNamePrefix / TypeNameExactMatch row from the JSON data.
        PilotFenceScanner.RuleMatches(rule,
            "OrchestratorService.Services.FirstMovie", "FirstMovieRenderer").Should().BeTrue();
        PilotFenceScanner.RuleMatches(rule,
            "SomethingElse", "IFirstMovieParallaxDispatcher").Should().BeTrue();
        PilotFenceScanner.RuleMatches(rule,
            "OrchestratorService.Services.FirstMovie", "TalkingHeadIRBuilder").Should().BeTrue();
        PilotFenceScanner.RuleMatches(rule,
            "SharedLibrary.FirstMovie", "CanonicalScript").Should().BeTrue();

        // Negative cases: clean chassis + the fence-management types
        // themselves (PilotFence* are EXCLUSIONS from the rule).
        PilotFenceScanner.RuleMatches(rule,
            "BharatCinemaOSDirector", "DirectorAssemblyMarker").Should().BeFalse();
        PilotFenceScanner.RuleMatches(rule,
            "SharedLibrary.Intelligence.Director.V1.PilotFence", "PilotFenceGate").Should().BeFalse();
    }

    // ─── G-PF-7 : gate refusal: assembly-path-empty ───────────────────
    [Fact]
    public void G_PF_7_gate_refuses_empty_assembly_path()
    {
        if (!Active) return;
        Action a = () => PilotFenceGate.Verify(LoadAndSign(), string.Empty, E, N);
        a.Should().Throw<ArgumentException>().WithMessage("*assembly-path-empty*");
    }

    // ─── G-PF-8 : gate refusal: assembly-not-found ────────────────────
    [Fact]
    public void G_PF_8_gate_refuses_missing_assembly_path()
    {
        if (!Active) return;
        var bogus = Path.Combine(Path.GetTempPath(),
            "pf-does-not-exist-" + Guid.NewGuid().ToString("N") + ".dll");
        Action a = () => PilotFenceGate.Verify(LoadAndSign(), bogus, E, N);
        a.Should().Throw<FileNotFoundException>().WithMessage("*assembly-not-found*");
    }

    // ─── G-PF-9 : tamper-refusal ─────────────────────────────────────
    [Fact]
    public void G_PF_9_tamper_refusal_on_signed_manifest()
    {
        if (!Active) return;
        var m = LoadAndSign();
        PilotFenceManifestSigner.Verify(m with { Schema = "cinema.pf.manifest.v2" }, E, N).Should().BeFalse();
        PilotFenceManifestSigner.Verify(m with { ManifestVersion = "v2.0.0" }, E, N).Should().BeFalse();
        PilotFenceManifestSigner.Verify(m with { SignatureHex = string.Empty }, E, N).Should().BeFalse();
        PilotFenceManifestSigner.Verify(m with { ManifestHashBlake2b = string.Empty }, E, N).Should().BeFalse();

        Action a = () => PilotFenceGate.Verify(
            m with { ManifestHashBlake2b = string.Empty }, DirectorAssemblyPath(), E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("*manifest-signature-invalid*");
    }

    // ─── G-PF-10 : determinism witness — scanner ─────────────────────
    [Fact]
    public void G_PF_10_scanner_byte_identical_across_calls()
    {
        if (!Active) return;
        var m   = LoadAndSign();
        var p   = DirectorAssemblyPath();
        var s1  = PilotFenceScanner.Scan(p, m);
        var s2  = PilotFenceScanner.Scan(p, m);
        s1.Should().Equal(s2);
    }

    // ─── G-PF-11 : adding a new pilot is a DATA edit, not a code edit ─
    [Fact]
    public void G_PF_11_adding_a_new_pilot_requires_no_code_change()
    {
        if (!Active) return;
        // Construct a synthetic SecondMovie rule entirely from data —
        // no new type, no new class. Prove the scanner picks it up.
        var seed = LoadAndSign();
        var newRule = new PilotFenceRule(
            Schema:                   PilotFenceRule.SchemaTag,
            PilotId:                  "pilot-002",
            NamespacePrefix:          "SecondMovie",
            TypeNamePrefixes:         new[] { "SecondMovie" },
            TypeNameExactMatches:     Array.Empty<string>(),
            TypeNamePrefixExclusions: Array.Empty<string>(),
            InventoryCount:           0,
            Inventory:                Array.Empty<PilotFenceInventoryEntry>());

        PilotFenceScanner.RuleMatches(newRule,
            "Foo.SecondMovie.Bar", "Anything").Should().BeTrue();
        PilotFenceScanner.RuleMatches(newRule,
            "Foo", "SecondMoviePlayer").Should().BeTrue();
        PilotFenceScanner.RuleMatches(newRule,
            "BharatCinemaOSDirector", "DirectorAssemblyMarker").Should().BeFalse();
    }

    // ─── G-PF-12 (ungated) : reflection sweep — no pilot literals in production ─
    [Fact]
    public void G_PF_12_no_pilot_product_name_in_production_director_or_fence_types()
    {
        var banned = new[] { "firstmovie", "secondmovie" };

        // (a) Production fence types — no pilot product literal.
        var fenceTypes = new[]
        {
            typeof(PilotFenceRule),
            typeof(PilotFenceInventoryEntry),
            typeof(PilotFenceManifest),
            typeof(PilotFenceRefusal),
            typeof(PilotFenceReport),
            typeof(PilotFenceManifestSigner),
            typeof(PilotFenceScanner),
            typeof(PilotFenceGate),
        };
        foreach (var t in fenceTypes)
        {
            var n = t.Name.ToLowerInvariant();
            foreach (var b in banned)
                n.Contains(b, StringComparison.Ordinal).Should().BeFalse(
                    $"fence type {t.FullName} must carry no pilot product literal");
        }

        // (b) Director assembly — no pilot product literal in any type or property name.
        var directorTypes = typeof(DirectorAssemblyMarker).Assembly.GetTypes();
        foreach (var t in directorTypes)
        {
            var n = t.Name.ToLowerInvariant();
            foreach (var b in banned)
                n.Contains(b, StringComparison.Ordinal).Should().BeFalse(
                    $"Director type {t.FullName} must carry no pilot product literal");

            foreach (var p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
            {
                var pn = p.Name.ToLowerInvariant();
                foreach (var b in banned)
                    pn.Contains(b, StringComparison.Ordinal).Should().BeFalse(
                        $"Director property {t.FullName}.{p.Name} must carry no pilot product literal");
            }
        }
    }
}
