// Bharat Cinema OS · Tier 4.6 · ChildSafety lock gate.
//
// Env: RUN_CHILD_SAFETY_LOCK=1

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.ChildSafety.V1;
using Xunit;

namespace StackDiscipline.ChildSafetyLockGate;

public sealed class ChildSafetyEnforcementLockGate
{
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_CHILD_SAFETY_LOCK") == "1";

    private static string H(string s) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)));

    private static ChildSafetyRecord MintRec(string id, bool minor, string identity, string synthetic, ChildSafetyStatus st)
        => ChildSafetyRecordSigner.Mint(id, minor, identity, synthetic, st, D, E, N);

    // ---- ungated pins ----

    [Fact] public void Schemas_Pinned()
    {
        ChildSafetyRecord  .SchemaTag.Should().Be("cinema.safety.child.record.v1");
        ChildSafetyRegistry.SchemaTag.Should().Be("cinema.safety.child.registry.v1");
        ChildSafetyRecord.HashHexBytes.Should().Be(64);
    }

    [Fact] public void Namespaces_Pinned()
    {
        ChildSafetyRecordSigner  .Ns.Should().Be("cinema.safety.child.record");
        ChildSafetyRegistrySigner.Ns.Should().Be("cinema.safety.child.registry");
        ChildSafetyEnforcer      .Ns.Should().Be("cinema.safety.child.enforcer");
    }

    [Fact] public void StatusEnum_Has4_OneWayPath()
    {
        var vals = Enum.GetValues<ChildSafetyStatus>().Select(v => (int)v).OrderBy(x => x).ToArray();
        vals.Should().Equal(1, 2, 3, 4);
    }

    // ---- env-gated facts ----

    [Fact] public void Mint_Verify_RoundTrip()
    {
        if (!Active) return;
        var r = MintRec("child-arjun", true, H("identity-arjun-minor"), H("synthetic-arjun"), ChildSafetyStatus.Created);
        ChildSafetyRecordSigner.Verify(r, E, N).Should().BeTrue();
    }

    [Fact] public void MinorAssetEqualsIdentity_Rejected_AtMint() // Law 20: never real-likeness
    {
        if (!Active) return;
        var same = H("real-child");
        Action act = () => MintRec("c", true, same, same, ChildSafetyStatus.Created);
        act.Should().Throw<InvalidOperationException>().WithMessage("*minor-asset-equals-identity*");
    }

    [Fact] public void NonMinor_MayHaveIdenticalHashes_Allowed()
    {
        if (!Active) return;
        var same = H("adult-likeness");
        var r = MintRec("c", false, same, same, ChildSafetyStatus.Locked);
        ChildSafetyRecordSigner.Verify(r, E, N).Should().BeTrue();
    }

    [Fact] public void Advance_StatusChain_OneStepOnly()
    {
        if (!Active) return;
        var r0 = MintRec("c", true, H("i"), H("s"), ChildSafetyStatus.Created);
        var r1 = ChildSafetyRecordSigner.Advance(r0, ChildSafetyStatus.Reviewed, D, E, N);
        var r2 = ChildSafetyRecordSigner.Advance(r1, ChildSafetyStatus.Approved, D, E, N);
        var r3 = ChildSafetyRecordSigner.Advance(r2, ChildSafetyStatus.Locked,   D, E, N);
        r3.Status.Should().Be(ChildSafetyStatus.Locked);
    }

    [Fact] public void Advance_Skip_Rejected()
    {
        if (!Active) return;
        var r0 = MintRec("c", true, H("i"), H("s"), ChildSafetyStatus.Created);
        Action act = () => ChildSafetyRecordSigner.Advance(r0, ChildSafetyStatus.Approved, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*status-not-one-step*");
    }

    [Fact] public void Advance_Downgrade_Rejected()
    {
        if (!Active) return;
        var r = MintRec("c", true, H("i"), H("s"), ChildSafetyStatus.Locked);
        Action act = () => ChildSafetyRecordSigner.Advance(r, ChildSafetyStatus.Approved, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*status-not-one-step*");
    }

    [Fact] public void Registry_Mint_Verify_Sorted_Ascending()
    {
        if (!Active) return;
        var a = MintRec("c1", true, H("i1"), H("s1"), ChildSafetyStatus.Locked);
        var b = MintRec("c2", true, H("i2"), H("s2"), ChildSafetyStatus.Locked);
        var sorted = new[] { a, b }.OrderBy(r => r.ContentIdBlake2bHex, StringComparer.Ordinal).ToArray();
        var reg = ChildSafetyRegistrySigner.Mint(sorted, D, E, N);
        ChildSafetyRegistrySigner.Verify(reg, E, N).Should().BeTrue();
    }

    [Fact] public void Registry_UnsortedRecords_Rejected()
    {
        if (!Active) return;
        var a = MintRec("c1", true, H("i1"), H("s1"), ChildSafetyStatus.Locked);
        var b = MintRec("c2", true, H("i2"), H("s2"), ChildSafetyStatus.Locked);
        var sorted = new[] { a, b }.OrderBy(r => r.ContentIdBlake2bHex, StringComparer.Ordinal).ToArray();
        // Reverse → guarantees out-of-order.
        Action act = () => ChildSafetyRegistrySigner.Mint(sorted.Reverse().ToArray(), D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*records-not-ordinal-ascending*");
    }

    [Fact] public void Enforcer_NonRegistered_Identity_Allowed() // assume-adult-by-absence
    {
        if (!Active) return;
        var reg = ChildSafetyRegistrySigner.Mint(Array.Empty<ChildSafetyRecord>(), D, E, N);
        ChildSafetyEnforcer.EnforceBeforeRender(H("any-adult-identity"), reg, E, N).Should().BeTrue();
    }

    [Fact] public void Enforcer_MinorWithoutLocked_Refused()
    {
        if (!Active) return;
        var identity = H("kid-identity");
        var rec = MintRec("kid", true, identity, H("synth"), ChildSafetyStatus.Approved); // not Locked
        var reg = ChildSafetyRegistrySigner.Mint(new[] { rec }, D, E, N);
        ChildSafetyEnforcer.EnforceBeforeRender(identity, reg, E, N).Should().BeFalse();
    }

    [Fact] public void Enforcer_MinorWithLocked_Permitted()
    {
        if (!Active) return;
        var identity = H("kid-identity");
        var r0 = MintRec("kid", true, identity, H("synth"), ChildSafetyStatus.Created);
        var r1 = ChildSafetyRecordSigner.Advance(r0, ChildSafetyStatus.Reviewed, D, E, N);
        var r2 = ChildSafetyRecordSigner.Advance(r1, ChildSafetyStatus.Approved, D, E, N);
        var r3 = ChildSafetyRecordSigner.Advance(r2, ChildSafetyStatus.Locked,   D, E, N);
        var reg = ChildSafetyRegistrySigner.Mint(new[] { r3 }, D, E, N);
        ChildSafetyEnforcer.EnforceBeforeRender(identity, reg, E, N).Should().BeTrue();
    }

    [Fact] public void Enforcer_TamperedRegistry_Refused()
    {
        if (!Active) return;
        var identity = H("kid-identity");
        var r0 = MintRec("kid", true, identity, H("synth"), ChildSafetyStatus.Created);
        var r1 = ChildSafetyRecordSigner.Advance(r0, ChildSafetyStatus.Reviewed, D, E, N);
        var r2 = ChildSafetyRecordSigner.Advance(r1, ChildSafetyStatus.Approved, D, E, N);
        var r3 = ChildSafetyRecordSigner.Advance(r2, ChildSafetyStatus.Locked,   D, E, N);
        var reg = ChildSafetyRegistrySigner.Mint(new[] { r3 }, D, E, N);
        var bad = reg with { MerkleRootBlake2bHex = new string('0', 64) };
        ChildSafetyRegistrySigner.Verify(bad, E, N).Should().BeFalse();
        ChildSafetyEnforcer.EnforceBeforeRender(identity, bad, E, N).Should().BeFalse();
    }

    [Fact] public void Status_Forgery_On_Record_Breaks_Verify()
    {
        if (!Active) return;
        var r = MintRec("kid", true, H("i"), H("s"), ChildSafetyStatus.Approved);
        var forged = r with { Status = ChildSafetyStatus.Locked, StatusOrdinal = (int)ChildSafetyStatus.Locked };
        ChildSafetyRecordSigner.Verify(forged, E, N).Should().BeFalse();
    }
}
