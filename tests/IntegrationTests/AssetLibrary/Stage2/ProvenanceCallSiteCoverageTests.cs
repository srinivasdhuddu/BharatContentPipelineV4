// ALS2-5 — Provenance call-site coverage gate.
//
// Charter rule for ALS2-5: every Register / IAssetRegistry.Add call site
// in src/AssetIntelligenceService/ MUST be paired with a provenance write
// via RegistrationDispatcher (or be an interface-implementation in an
// EF-store impl file, where Add is the IAssetRegistry method body itself).
//
// Implementation: text-based syntax walk over the production code.  We
// deliberately avoid a Roslyn dependency — the invariant is simple enough
// that a scoped regex over the .cs files of one service plus a tight
// allow-list of impl files is sufficient and stays test-runtime cheap.
//
// What this test enforces
// -----------------------
// Scope:        every .cs file under src/AssetIntelligenceService/.
// Forbidden:    a literal `AssetRegistrar.Register(` invocation OR a
//               `<receiver>.Add(<sha>, <candidate>)` invocation against
//               IAssetRegistry, anywhere outside the dispatcher itself
//               and the EF-store impl files.
// Allowed:      occurrences inside:
//                 • RegistrationDispatcher.cs (the wrapper itself)
//                 • EfV2Stores.cs              (IAssetRegistry.Add impl body)
//                 • EfAssetRegistryStore.cs    (legacy V1 store impl)
// Required:     every Register/Add call site is within ±5 lines of a
//               ProvenanceRecorder.Record( call OR is calling
//               RegistrationDispatcher.RegisterFromFactoryWithProvenance(
//               or RegistrationDispatcher.RegisterFromScannerWithProvenance(.
//
// Honest call-out
// ---------------
// SharedLibrary primitives (FindOrGenerate.Run, PredictiveDrainer.Drain)
// ARE NOT in scope for this gate.  They are kernel primitives consumed by
// dispatchers; today they are exercised only by AL6/AL8 unit tests, never
// from src/.  If they are ever wired into production code they MUST go
// through RegistrationDispatcher OR be replaced.  This intent is recorded
// in [docs/ASSET_LIBRARY_STAGE2_LOCK_PLAN.md].

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using FluentAssertions;
using Xunit;

namespace IntegrationTests.AssetLibrary.Stage2;

public sealed class ProvenanceCallSiteCoverageTests
{
    // Files where Register/Add appears legitimately because the file IS
    // the dispatcher wrapper or IS the IAssetRegistry implementation body.
    private static readonly string[] AllowedFiles =
    {
        "RegistrationDispatcher.cs",
        "EfV2Stores.cs",
        "EfAssetRegistryStore.cs",
    };

    private static readonly Regex RegisterCall = new(
        @"AssetRegistrar\.Register\s*\(",
        RegexOptions.Compiled);

    // V2 IAssetRegistry.Add(sha, candidate) — two-arg form distinguishes
    // it from V1 IAssetRegistryStore.Add(record).  Legacy V1 store has its
    // own provenance discipline (out of ALS2-5 scope; AssetFactoryService).
    private static readonly Regex RegistryAddCall = new(
        @"\bregistry\.Add\s*\(",
        RegexOptions.Compiled);

    private static readonly Regex ProvenanceRecordCall = new(
        @"ProvenanceRecorder\.Record\s*\(",
        RegexOptions.Compiled);

    private static readonly Regex DispatcherWrapperCall = new(
        @"RegistrationDispatcher\.Register(FromFactory|FromScanner)WithProvenance\s*\(",
        RegexOptions.Compiled);

    // ALS2-7 — hand-staged AssetCandidate construction outside the
    // librarian must be paired with a strict-mode refusal so the primitive
    // can refuse it under ASSET_LIBRARY_STRICT=1.
    private static readonly Regex HandStagedCandidateCtor = new(
        @"new\s+AssetCandidate\s*\(",
        RegexOptions.Compiled);

    private static readonly Regex StrictRefusalCall = new(
        @"AssetLibraryStrictMode\.RefuseIfStrict(Explicit)?\s*\(",
        RegexOptions.Compiled);

    // Files where `new AssetCandidate(` appears legitimately because the
    // candidate immediately flows into the librarian / EF map and never
    // crosses the dispatcher seam.  Forward-guard: any NEW site outside
    // this list must pair with AssetLibraryStrictMode.RefuseIfStrict.
    private static readonly string[] HandStagedAllowedFiles =
    {
        "AssetLibraryV2RegistrySeeder.cs", // routes through RegistrationDispatcher
        "EfV2Stores.cs",                   // EF row → record materialiser (Map())
    };

    [Fact]
    public void Every_Register_Or_Add_CallSite_Pairs_With_Provenance()
    {
        var serviceRoot = Path.Combine(FindRepoRoot(), "src", "AssetIntelligenceService");
        Directory.Exists(serviceRoot).Should().BeTrue($"AssetIntelligenceService source root must exist at {serviceRoot}");

        var orphans = new List<string>();
        foreach (var file in Directory.EnumerateFiles(serviceRoot, "*.cs", SearchOption.AllDirectories))
        {
            var name = Path.GetFileName(file);
            if (Array.Exists(AllowedFiles, a => string.Equals(a, name, StringComparison.OrdinalIgnoreCase)))
                continue;

            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                if (line.TrimStart().StartsWith("//")) continue;

                var hit = RegisterCall.IsMatch(line) || RegistryAddCall.IsMatch(line);
                if (!hit) continue;

                if (IsPairedWithinFiveLines(lines, i, ProvenanceRecordCall) ||
                    IsPairedWithinFiveLines(lines, i, DispatcherWrapperCall))
                {
                    continue;
                }

                orphans.Add($"{file}:{i + 1}: {line.Trim()}");
            }
        }

        orphans.Should().BeEmpty(
            "every Register/Add call site in AssetIntelligenceService must be paired with " +
            "ProvenanceRecorder.Record(...) within 5 lines OR routed through " +
            "RegistrationDispatcher.RegisterFrom(Factory|Scanner)WithProvenance(...). " +
            "Orphans found:\n  " + string.Join("\n  ", orphans));
    }

    [Fact]
    public void Dispatcher_Itself_Pairs_Register_With_Provenance()
    {
        var path = Path.Combine(FindRepoRoot(),
            "src", "AssetIntelligenceService", "Services", "Provenance", "RegistrationDispatcher.cs");
        File.Exists(path).Should().BeTrue();

        var text = File.ReadAllText(path);
        RegisterCall.IsMatch(text).Should().BeTrue("the dispatcher must call AssetRegistrar.Register");
        ProvenanceRecordCall.IsMatch(text).Should().BeTrue("the dispatcher must call ProvenanceRecorder.Record");
        text.Should().Contain("Ns = \"asset.provenance.dispatch\"",
            "reason-trace namespace must be echoed by the dispatcher");
    }

    [Fact]
    public void Seeder_Routes_Through_Dispatcher_Not_Direct_Add()
    {
        var path = Path.Combine(FindRepoRoot(),
            "src", "AssetIntelligenceService", "Services", "AssetLibraryV2RegistrySeeder.cs");
        File.Exists(path).Should().BeTrue();

        var text = File.ReadAllText(path);
        DispatcherWrapperCall.IsMatch(text).Should().BeTrue(
            "seeder must route through RegistrationDispatcher.RegisterFromScannerWithProvenance");
        var nonCommentLines = File.ReadAllLines(path)
            .Where(l => !l.TrimStart().StartsWith("//"));
        nonCommentLines.Any(l => RegistryAddCall.IsMatch(l)).Should().BeFalse(
            "seeder must not call registry.Add directly any more");
    }

    // ALS2-7 — forward-guard: any new `new AssetCandidate(` site outside the
    // allow-list (seeder + EF map) MUST be paired ±5 lines with
    // AssetLibraryStrictMode.RefuseIfStrict[Explicit](...).  This locks the
    // strict-mode primitive into the call-site discipline so that when
    // Tier-C C5..C7 land real reels, the dispatcher patch that follows
    // cannot accidentally introduce a silent hand-staged path.
    [Fact]
    public void HandStaged_AssetCandidate_Construction_Pairs_With_StrictMode_Refusal()
    {
        var serviceRoot = Path.Combine(FindRepoRoot(), "src", "AssetIntelligenceService");
        Directory.Exists(serviceRoot).Should().BeTrue();

        var orphans = new List<string>();
        foreach (var file in Directory.EnumerateFiles(serviceRoot, "*.cs", SearchOption.AllDirectories))
        {
            var name = Path.GetFileName(file);
            if (Array.Exists(HandStagedAllowedFiles, a => string.Equals(a, name, StringComparison.OrdinalIgnoreCase)))
                continue;

            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                if (line.TrimStart().StartsWith("//")) continue;
                if (!HandStagedCandidateCtor.IsMatch(line)) continue;

                if (IsPairedWithinFiveLines(lines, i, StrictRefusalCall)) continue;

                orphans.Add($"{file}:{i + 1}: {line.Trim()}");
            }
        }

        orphans.Should().BeEmpty(
            "every `new AssetCandidate(` site in AssetIntelligenceService outside the " +
            "allow-list (seeder + EF map) must be paired ±5 lines with " +
            "AssetLibraryStrictMode.RefuseIfStrict[Explicit](...). Orphans:\n  " +
            string.Join("\n  ", orphans));
    }

    private static bool IsPairedWithinFiveLines(string[] lines, int hitIndex, Regex pattern)
    {
        var lo = Math.Max(0, hitIndex - 5);
        var hi = Math.Min(lines.Length - 1, hitIndex + 5);
        for (var j = lo; j <= hi; j++)
            if (pattern.IsMatch(lines[j])) return true;
        return false;
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        return dir?.FullName ?? AppContext.BaseDirectory;
    }
}
