// E6.A5 — LedgerVerifiedAssetGate tests (KAN-218).

using System;
using System.Collections.Immutable;
using System.IO;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Assets.V2;
using SharedLibrary.Intelligence.Assets.V2.Ingest;
using SharedLibrary.Intelligence.Assets.V2.Librarian;
using SharedLibrary.Intelligence.Assets.V2.Search;
using Xunit;

namespace IntegrationTests.AssetLibrary;

[Trait("Phase", "Real-A5")]
public class LedgerVerifiedAssetGateTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static AssetSearchSpec Spec(string name = "krishna_v1") => new(
        Kind: AssetKind3D.Rig,
        Bcp47: "hi-IN",
        Name: name,
        StyleHash: null,
        RequiredCues: ImmutableArray<string>.Empty,
        HardBlockedCues: ImmutableArray<string>.Empty);

    private static AssetCandidate Candidate(string name = "krishna_v1") => new(
        AssetId: Guid.NewGuid(),
        Kind: AssetKind3D.Rig,
        Name: name,
        Bcp47: "hi-IN",
        NativityFamilyPath: "universal/indic/indo-aryan/hi-IN",
        CulturalCues: ImmutableArray<string>.Empty,
        Revision: 1,
        StyleHash: "default",
        RelativePath: $"rig/{name}/v1/asset.bin");

    private static string WriteTempBytes(byte[] bytes)
    {
        var p = Path.Combine(Path.GetTempPath(), $"gate-{Guid.NewGuid():N}.bin");
        File.WriteAllBytes(p, bytes);
        return p;
    }

    private static void Cleanup(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
        try { if (File.Exists(path + AssetIngestPipeline.SidecarSuffix)) File.Delete(path + AssetIngestPipeline.SidecarSuffix); } catch { }
    }

    private static ResolutionTrace TraceOf(params ResolutionTraceEntry[] entries)
    {
        var resolved = 0; var generated = 0; var blocked = 0; var refused = 0;
        foreach (var e in entries)
        {
            switch (e)
            {
                case ResolutionTraceEntry.Resolved: resolved++; break;
                case ResolutionTraceEntry.Generated: generated++; break;
                case ResolutionTraceEntry.Blocked: blocked++; break;
                case ResolutionTraceEntry.FactoryRefused: refused++; break;
            }
        }
        return new ResolutionTrace(
            Entries: entries.ToImmutableArray(),
            ResolvedCount: resolved,
            GeneratedCount: generated,
            BlockedCount: blocked,
            FactoryRefusedCount: refused,
            Reason: "test-trace");
    }

    [Fact]
    public void Apply_EmptyTrace_ReturnsEmpty()
    {
        var trace = TraceOf();
        var gated = LedgerVerifiedAssetGate.Apply(trace, _ => null, E, N);
        gated.Entries.Should().BeEmpty();
        gated.ResolvedCount.Should().Be(0);
        gated.BlockedCount.Should().Be(0);
    }

    [Fact]
    public void Apply_NoSidecar_PassesThrough()
    {
        var resolved = new ResolutionTraceEntry.Resolved(Spec(), Candidate(), 80, 0, "test");
        var trace = TraceOf(resolved);
        var gated = LedgerVerifiedAssetGate.Apply(trace, _ => null, E, N);
        gated.ResolvedCount.Should().Be(1);
        gated.BlockedCount.Should().Be(0);
        gated.Entries[0].Should().BeOfType<ResolutionTraceEntry.Resolved>();
    }

    [Fact]
    public void Apply_ValidSidecar_KeepsResolvedAndStampsReason()
    {
        var path = WriteTempBytes(new byte[] { 1, 2, 3 });
        try
        {
            AssetIngestPipeline.Ingest(path, AssetKind3D.Rig, "src://x", "CC0-1.0", D, E, N);
            var resolved = new ResolutionTraceEntry.Resolved(Spec(), Candidate(), 80, 0, "test");
            var trace = TraceOf(resolved);
            var gated = LedgerVerifiedAssetGate.Apply(trace, _ => path, E, N);
            gated.ResolvedCount.Should().Be(1);
            gated.BlockedCount.Should().Be(0);
            gated.Entries[0].Should().BeOfType<ResolutionTraceEntry.Resolved>();
            gated.Entries[0].Reason.Should().Contain("ledger-verified");
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public void Apply_TamperedBytes_DemoteToBlocked()
    {
        var path = WriteTempBytes(new byte[] { 1, 2, 3 });
        try
        {
            AssetIngestPipeline.Ingest(path, AssetKind3D.Rig, "src://x", "CC0-1.0", D, E, N);
            // Tamper bytes
            File.WriteAllBytes(path, new byte[] { 9, 9, 9, 9 });

            var resolved = new ResolutionTraceEntry.Resolved(Spec(), Candidate(), 80, 0, "test");
            var trace = TraceOf(resolved);
            var gated = LedgerVerifiedAssetGate.Apply(trace, _ => path, E, N);

            gated.ResolvedCount.Should().Be(0);
            gated.BlockedCount.Should().Be(1);
            gated.Entries[0].Should().BeOfType<ResolutionTraceEntry.Blocked>();
            gated.Entries[0].Reason.Should().Contain("ledger-verify-failed");
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public void Apply_TamperedSidecar_DemoteToBlocked()
    {
        var path = WriteTempBytes(new byte[] { 4, 5, 6 });
        try
        {
            AssetIngestPipeline.Ingest(path, AssetKind3D.Rig, "src://x", "CC0-1.0", D, E, N);
            var sidecar = path + AssetIngestPipeline.SidecarSuffix;
            File.WriteAllText(sidecar, File.ReadAllText(sidecar).Replace("CC0-1.0", "CC0-1.1"));

            var resolved = new ResolutionTraceEntry.Resolved(Spec(), Candidate(), 80, 0, "test");
            var trace = TraceOf(resolved);
            var gated = LedgerVerifiedAssetGate.Apply(trace, _ => path, E, N);

            gated.BlockedCount.Should().Be(1);
            gated.Entries[0].Should().BeOfType<ResolutionTraceEntry.Blocked>();
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public void Apply_GeneratedEntry_DemotedOnTamper()
    {
        var path = WriteTempBytes(new byte[] { 7, 7 });
        try
        {
            AssetIngestPipeline.Ingest(path, AssetKind3D.Rig, "src://x", "CC0-1.0", D, E, N);
            File.WriteAllBytes(path, new byte[] { 8, 8, 8 });

            var gen = new ResolutionTraceEntry.Generated(Spec(), Candidate(), CreatedNewRow: true, Reason: "test-gen");
            var trace = TraceOf(gen);
            var gated = LedgerVerifiedAssetGate.Apply(trace, _ => path, E, N);

            gated.GeneratedCount.Should().Be(0);
            gated.BlockedCount.Should().Be(1);
            gated.Entries[0].Should().BeOfType<ResolutionTraceEntry.Blocked>();
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public void Apply_GeneratedEntry_ValidSidecar_KeptAndStamped()
    {
        var path = WriteTempBytes(new byte[] { 1, 1, 1 });
        try
        {
            AssetIngestPipeline.Ingest(path, AssetKind3D.Rig, "src://x", "CC0-1.0", D, E, N);
            var gen = new ResolutionTraceEntry.Generated(Spec(), Candidate(), CreatedNewRow: false, Reason: "test-gen");
            var trace = TraceOf(gen);
            var gated = LedgerVerifiedAssetGate.Apply(trace, _ => path, E, N);

            gated.GeneratedCount.Should().Be(1);
            gated.Entries[0].Should().BeOfType<ResolutionTraceEntry.Generated>();
            gated.Entries[0].Reason.Should().Contain("ledger-verified");
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public void Apply_BlockedEntry_PassesThrough()
    {
        var blocked = new ResolutionTraceEntry.Blocked(Spec(), "preexisting-block");
        var trace = TraceOf(blocked);
        var gated = LedgerVerifiedAssetGate.Apply(trace, _ => "ignored", E, N);
        gated.BlockedCount.Should().Be(1);
        gated.Entries[0].Should().BeSameAs(blocked);
    }

    [Fact]
    public void Apply_FactoryRefusedEntry_PassesThrough()
    {
        var fr = new ResolutionTraceEntry.FactoryRefused(Spec(), "gpu-offline");
        var trace = TraceOf(fr);
        var gated = LedgerVerifiedAssetGate.Apply(trace, _ => "ignored", E, N);
        gated.FactoryRefusedCount.Should().Be(1);
        gated.Entries[0].Should().BeSameAs(fr);
    }

    [Fact]
    public void Apply_MixedBatch_PreservesOrder_RecomputesCounts()
    {
        var goodPath = WriteTempBytes(new byte[] { 1 });
        var badPath  = WriteTempBytes(new byte[] { 2 });
        try
        {
            AssetIngestPipeline.Ingest(goodPath, AssetKind3D.Rig, "src://x", "CC0-1.0", D, E, N);
            AssetIngestPipeline.Ingest(badPath,  AssetKind3D.Rig, "src://x", "CC0-1.0", D, E, N);
            File.WriteAllBytes(badPath, new byte[] { 0xFF });

            var goodCand = Candidate("good");
            var badCand  = Candidate("bad");
            var resolvedGood = new ResolutionTraceEntry.Resolved(Spec("good"), goodCand, 80, 0, "good-r");
            var resolvedBad  = new ResolutionTraceEntry.Resolved(Spec("bad"),  badCand,  80, 0, "bad-r");
            var trace = TraceOf(resolvedGood, resolvedBad);

            var gated = LedgerVerifiedAssetGate.Apply(
                trace,
                c => c.Name == "good" ? goodPath : badPath,
                E, N);

            gated.Entries.Length.Should().Be(2);
            gated.Entries[0].Should().BeOfType<ResolutionTraceEntry.Resolved>();
            gated.Entries[1].Should().BeOfType<ResolutionTraceEntry.Blocked>();
            gated.ResolvedCount.Should().Be(1);
            gated.BlockedCount.Should().Be(1);
            gated.Reason.Should().Contain("demoted=1");
        }
        finally { Cleanup(goodPath); Cleanup(badPath); }
    }

    [Fact]
    public void Apply_NullTrace_Throws()
    {
        FluentActions.Invoking(() =>
            LedgerVerifiedAssetGate.Apply(null!, _ => null, E, N))
            .Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Apply_NullResolver_Throws()
    {
        var trace = TraceOf();
        FluentActions.Invoking(() =>
            LedgerVerifiedAssetGate.Apply(trace, null!, E, N))
            .Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Reason_Helper_PrefixesNs()
    {
        LedgerVerifiedAssetGate.Reason("ok").Should().Be("cinema.assets.real.gate|ok");
    }
}
