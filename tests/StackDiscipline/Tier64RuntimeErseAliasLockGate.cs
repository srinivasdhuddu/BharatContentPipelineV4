// Bharat Cinema OS · Tier 6.4-extension / Runtime.Erse.V1 strict-Ns alias lock gate.
// Env: RUN_TIER6_4_RUNTIME_ERSE_ALIAS_LOCK=1
// (Class name uses "RuntimeErseAlias" — no "live" substring.)

using System;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Erse.V1;
using SharedLibrary.Intelligence.Runtime.Erse.V1;
using Xunit;

namespace StackDiscipline.Tier64RuntimeErseAliasLockGate;

public sealed class Tier64RuntimeErseAliasLockGate
{
    private const string Ns = "runtime.erse.v1";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private const string InputHash = "abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789";
    private const string SeedHash  = "1111222233334444555566667777888899990000aaaabbbbccccddddeeeeffff";
    private static bool Active => Environment.GetEnvironmentVariable("RUN_TIER6_4_RUNTIME_ERSE_ALIAS_LOCK") == "1";

    private static ErseProposalBundle MakeBundle(int beatIndex = 0, string jobId = "job-tier-6.4") =>
        DeterministicErseProposer.BuildAndSign(jobId, beatIndex, SeedHash, D, E, N);

    [Fact] public void Schema_Pinned() =>
        RuntimeErseProposalAliasReceipt.SchemaTag.Should().Be("runtime.erse.v1.alias.v1");
    [Fact] public void Ns_Pinned() =>
        RuntimeErseProposalAlias.Ns.Should().Be(Ns);

    [Fact] public void Alias_Wrap_Verify_RoundTrip()
    {
        if (!Active) return;
        var bundle = MakeBundle();
        var a = RuntimeErseProposalAlias.Wrap(bundle, InputHash, D, E, N);
        RuntimeErseProposalAlias.Verify(a, E, N).Should().BeTrue();
        a.ProposalCount.Should().Be(4);
        a.InnerBundleHashBlake2b.Should().Be(bundle.BundleHashBlake2b);
        a.JobId.Should().Be(bundle.JobId);
        a.InputCanonicalHashBlake2b.Should().Be(InputHash);
    }

    [Fact] public void Alias_Determinism_Replay()
    {
        if (!Active) return;
        var b = MakeBundle(beatIndex: 7);
        var x = RuntimeErseProposalAlias.Wrap(b, InputHash, D, E, N);
        var y = RuntimeErseProposalAlias.Wrap(b, InputHash, D, E, N);
        x.AliasHashBlake2b.Should().Be(y.AliasHashBlake2b);
        x.SignatureHex.Should().Be(y.SignatureHex);
    }

    [Fact] public void Alias_Different_Input_Changes_Hash()
    {
        if (!Active) return;
        var b = MakeBundle();
        var alt = new string('B', 64);
        var x = RuntimeErseProposalAlias.Wrap(b, InputHash, D, E, N);
        var y = RuntimeErseProposalAlias.Wrap(b, alt,       D, E, N);
        x.AliasHashBlake2b.Should().NotBe(y.AliasHashBlake2b);
    }

    [Fact] public void Alias_Empty_InputHash_Refused()
    {
        if (!Active) return;
        var b = MakeBundle();
        var act = () => RuntimeErseProposalAlias.Wrap(b, "", D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage($"*{Ns}/input-canonical-hash-empty*");
    }

    [Fact] public void Alias_BadLength_InputHash_Refused()
    {
        if (!Active) return;
        var b = MakeBundle();
        var act = () => RuntimeErseProposalAlias.Wrap(b, "abcdef", D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage($"*{Ns}/input-canonical-hash-length*");
    }

    [Fact] public void Alias_Tamper_BeatIndex_Breaks_Verify()
    {
        if (!Active) return;
        var b = MakeBundle();
        var a = RuntimeErseProposalAlias.Wrap(b, InputHash, D, E, N);
        var bad = a with { BeatIndex = a.BeatIndex + 1 };
        RuntimeErseProposalAlias.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Alias_Tamper_InnerHash_Breaks_Verify()
    {
        if (!Active) return;
        var b = MakeBundle();
        var a = RuntimeErseProposalAlias.Wrap(b, InputHash, D, E, N);
        var bad = a with { InnerBundleHashBlake2b = new string('F', 64) };
        RuntimeErseProposalAlias.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Alias_Refuses_Unverified_Bundle()
    {
        if (!Active) return;
        var b = MakeBundle();
        var corrupt = b with { BundleHashBlake2b = new string('0', 64) };
        var act = () => RuntimeErseProposalAlias.Wrap(corrupt, InputHash, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage($"*{Ns}/bundle-unverified*");
    }

    [Fact] public void Alias_Proposal_Count_Matches_Bundle()
    {
        if (!Active) return;
        var b = MakeBundle();
        var a = RuntimeErseProposalAlias.Wrap(b, InputHash, D, E, N);
        a.ProposalCount.Should().Be(b.Proposals.Length);
    }
}
