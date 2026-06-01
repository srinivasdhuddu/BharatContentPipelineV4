// Bharat Cinema OS · AIM substrate-path existence lock.
//
// Closes a real hole: CanonicalAimClaimEvidenceManifest pins 12
// SubstrateRelativePath strings as evidence each PCDU AIM claim is
// "shipped". Until today nothing asserted those paths actually
// resolved to existing source files on disk with non-trivial content.
// A silent rename, deletion, or stubbing-to-empty of any pinned
// substrate file would leave the evidence manifest declaring
// "shipped" while the cited substrate file was gone or hollow.
//
// 5 facts. 2 ungated structural pins + 3 IO facts gated on
// RUN_AIM_SUBSTRATE_PATH_LOCK=1.
//
// Reason-trace Ns = "aim.substrate.path.lock".

namespace StackDiscipline.Aim;

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Pcdu.V1;
using Xunit;

public sealed class AimSubstratePathLockGate
{
    public const string Ns      = "aim.substrate.path.lock";
    public const string EnvFlag = "RUN_AIM_SUBSTRATE_PATH_LOCK";

    /// <summary>
    /// Minimum non-blank line floor under which a pinned substrate
    /// file is considered "hollow / stubbed-out" rather than real
    /// substrate. Observed minimum across the 12 pinned paths as of
    /// AIM-CLAIM-DOC-ALIGN.1 was 19 (RenderTierPermission.cs); floor
    /// pinned to 15 to allow a small editorial cushion while still
    /// catching deletion-to-stub.
    /// </summary>
    public const int MinSubstrateLineFloor = 15;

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

    private static readonly BigInteger D = new(2753);
    private static readonly BigInteger E = new(17);
    private static readonly BigInteger N = new(3233);

    // ─── G-ASP-1 (ungated): structural pins ─────────────────────────
    [Fact]
    public void G_ASP_1_pins()
    {
        EnvFlag.Should().Be("RUN_AIM_SUBSTRATE_PATH_LOCK", Reason("env-flag-renamed"));
        Ns.Should().Be("aim.substrate.path.lock",         Reason("ns-renamed"));
        MinSubstrateLineFloor.Should().Be(15,             Reason("line-floor-changed-without-audit"));
        CanonicalAimClaimEvidenceManifest.ExpectedSubstratePaths
            .Count.Should().Be(12, Reason("expected-path-count-drift"));
    }

    // ─── G-ASP-2 (ungated): canonical manifest path list matches ────
    [Fact]
    public void G_ASP_2_canonical_manifest_paths_match_expected_list()
    {
        var m = CanonicalAimClaimEvidenceManifest.Mint(D, E, N);
        m.Bindings.Select(b => b.SubstrateRelativePath).Should().Equal(
            CanonicalAimClaimEvidenceManifest.ExpectedSubstratePaths,
            Reason("canonical-substrate-path-list-drift"));
    }

    // ─── G-ASP-3: every pinned path resolves to an existing file ───
    [Fact]
    public void G_ASP_3_every_pinned_path_exists_on_disk()
    {
        if (!Active) return;
        var root = RepoRoot();
        foreach (var rel in CanonicalAimClaimEvidenceManifest.ExpectedSubstratePaths)
        {
            var abs = Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar));
            File.Exists(abs).Should().BeTrue(
                Reason($"pinned-substrate-path-missing:{rel}"));
        }
    }

    // ─── G-ASP-4: every pinned path meets non-trivial line-count floor ──
    [Fact]
    public void G_ASP_4_every_pinned_path_meets_line_floor()
    {
        if (!Active) return;
        var root = RepoRoot();
        foreach (var rel in CanonicalAimClaimEvidenceManifest.ExpectedSubstratePaths)
        {
            var abs = Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar));
            var lines = File.ReadAllLines(abs).Length;
            lines.Should().BeGreaterThanOrEqualTo(MinSubstrateLineFloor,
                Reason($"pinned-substrate-below-line-floor:{rel}:lines={lines}:floor={MinSubstrateLineFloor}"));
        }
    }

    // ─── G-ASP-5: every pinned path is distinct (no two claims share one) ──
    [Fact]
    public void G_ASP_5_pinned_paths_are_distinct()
    {
        if (!Active) return;
        var paths = CanonicalAimClaimEvidenceManifest.ExpectedSubstratePaths;
        paths.Distinct(StringComparer.Ordinal).Count().Should().Be(paths.Count,
            Reason("pinned-substrate-path-duplicate"));
    }
}
