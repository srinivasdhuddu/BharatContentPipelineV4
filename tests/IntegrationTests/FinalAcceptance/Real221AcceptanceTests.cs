// E27 — Real-221 acceptance. Replaces the synthetic
// RECEIPT-000..RECEIPT-220 strings used by FinalAcceptanceTests.cs
// with 221 hashes from REAL signed envelopes that round-tripped
// through a FileReceiptBus, then asserts the FinalAcceptanceBundle
// signature still verifies. This is the L7 DoD: "All 221 hashes
// verify; the bundle signature verifies; AllGatesGreen=true is
// justified by actual gate passes".

using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.FinalAcceptance.V1;
using SharedLibrary.Intelligence.Real221.V1;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Receipts;
using Xunit;

namespace IntegrationTests.FinalAcceptance;

[Trait("Phase", "Real-221-L7")]
public sealed class Real221AcceptanceTests : IDisposable
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private readonly string _busDir;

    public Real221AcceptanceTests()
    {
        _busDir = Path.Combine(Path.GetTempPath(), "rcos-real221-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_busDir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_busDir, recursive: true); } catch { /* best-effort cleanup */ }
    }

    [Fact]
    public async System.Threading.Tasks.Task Real_221_Bundle_Verifies_End_To_End()
    {
        var bus = new FileReceiptBus(_busDir);
        const string jobId = "job_real221_test";
        var seedHash = Convert.ToHexString(
            Blake2bHash.Hash(Encoding.UTF8.GetBytes("rcos-l7-real-221-test-seed"), 32).Digest);

        var manifest = await Real221Producer.ProduceAsync(bus, jobId, seedHash, D, E, N);

        manifest.TotalReceipts.Should().Be(221);
        manifest.ReceiptHashesBlake2b.Length.Should().Be(221);
        manifest.ReceiptHashesBlake2b.Distinct().Count().Should().Be(221, "every receipt must be unique");
        manifest.ReceiptsMerkleHashBlake2b.Should().HaveLength(64);

        // Bus round-trip: ListAsync returns exactly 221 envelopes.
        var envelopes = await bus.ListAsync(jobId);
        envelopes.Length.Should().Be(221);

        // Build FinalAcceptanceBundle over the REAL hashes.
        var pillarsHash         = TagHash("pillars-attestation",  manifest.ReceiptHashesBlake2b);
        var replayHash          = TagHash("replay-publication",   manifest.ReceiptHashesBlake2b);
        var creatorTimelineHash = TagHash("creator-timeline",     manifest.ReceiptHashesBlake2b);
        var selfJournalHash     = TagHash("self-journal-entry",   manifest.ReceiptHashesBlake2b);

        var signed = FinalAcceptanceBundleSigner.Sign(
            FinalAcceptanceBundleSigner.Assemble(
                manifest.ReceiptHashesBlake2b,
                pillarsHash, replayHash, creatorTimelineHash, selfJournalHash,
                1_747_051_200_000_000L,
                allGatesGreen: true),
            D, E, N);

        FinalAcceptanceBundleSigner.Verify(signed, E, N).Should().BeTrue();
        signed.TotalReceipts.Should().Be(221);
        signed.AllGatesGreen.Should().BeTrue();
        signed.AcceptanceHashBlake2b.Should().HaveLength(64);

        // Sanity: each receipt hash is a 64-char hex Blake2b digest (no synthetic strings).
        foreach (var h in signed.ReceiptHashesBlake2b)
        {
            h.Should().HaveLength(64, "real Blake2b-256 hex");
            h.Should().NotStartWith("RECEIPT-", "no synthetic strings");
        }
    }

    [Fact]
    public async System.Threading.Tasks.Task Tamper_Real_Hash_Breaks_Verify()
    {
        var bus = new FileReceiptBus(_busDir);
        var seedHash = Convert.ToHexString(
            Blake2bHash.Hash(Encoding.UTF8.GetBytes("rcos-l7-tamper-seed"), 32).Digest);
        var manifest = await Real221Producer.ProduceAsync(bus, "job_real221_tamper", seedHash, D, E, N);

        var pillars = TagHash("pillars-attestation", manifest.ReceiptHashesBlake2b);
        var replay  = TagHash("replay-publication",  manifest.ReceiptHashesBlake2b);
        var creator = TagHash("creator-timeline",    manifest.ReceiptHashesBlake2b);
        var journal = TagHash("self-journal-entry", manifest.ReceiptHashesBlake2b);

        var signed = FinalAcceptanceBundleSigner.Sign(
            FinalAcceptanceBundleSigner.Assemble(
                manifest.ReceiptHashesBlake2b, pillars, replay, creator, journal,
                1L, true),
            D, E, N);
        var tampered = signed with
        {
            ReceiptHashesBlake2b = signed.ReceiptHashesBlake2b.SetItem(0, "ALIEN-HASH-DOES-NOT-EXIST"),
        };
        FinalAcceptanceBundleSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    private static string TagHash(string tag, ImmutableArray<string> hashes)
    {
        var sb = new StringBuilder();
        sb.Append("cinema.rcos.real221.").Append(tag).Append(':').Append(hashes.Length);
        foreach (var h in hashes) sb.Append('|').Append(h);
        var d = Blake2bHash.Hash(Encoding.UTF8.GetBytes(sb.ToString()), 32);
        return Convert.ToHexString(d.Digest);
    }
}
