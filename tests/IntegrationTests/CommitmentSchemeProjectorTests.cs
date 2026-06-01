using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class CommitmentSchemeProjectorTests
{
    // 32 hex chars = 16 bytes = the "hiding" floor.
    private const string Strong = "00112233445566778899aabbccddeeff";
    private const string Weak = "0011"; // only 2 bytes

    [Fact]
    public void Verify_ValidCommitment_BoundAndHiding()
    {
        var c = CommitmentSchemeProjector.Commit("hello", Strong);
        var r = CommitmentSchemeProjector.Verify("hello", Strong, c);
        Assert.True(r.Bound);
        Assert.True(r.Hiding);
        Assert.Contains("VL.cog.commit", r.Reason);
    }

    [Fact]
    public void Verify_TamperedValue_NotBound()
    {
        var c = CommitmentSchemeProjector.Commit("hello", Strong);
        var r = CommitmentSchemeProjector.Verify("evil", Strong, c);
        Assert.False(r.Bound);
    }

    [Fact]
    public void Verify_TamperedNonce_NotBound()
    {
        var c = CommitmentSchemeProjector.Commit("hello", Strong);
        var r = CommitmentSchemeProjector.Verify("hello", "ff" + Strong.Substring(2), c);
        Assert.False(r.Bound);
    }

    [Fact]
    public void Verify_WeakNonce_NotHiding()
    {
        var c = CommitmentSchemeProjector.Commit("hello", Weak);
        var r = CommitmentSchemeProjector.Verify("hello", Weak, c);
        Assert.True(r.Bound);
        Assert.False(r.Hiding);
    }

    [Fact]
    public void Commit_DeterministicAcrossCalls()
    {
        var c1 = CommitmentSchemeProjector.Commit("v", Strong);
        var c2 = CommitmentSchemeProjector.Commit("v", Strong);
        Assert.Equal(c1, c2);
    }

    [Fact]
    public void Commit_NonceChangesCommitment()
    {
        var c1 = CommitmentSchemeProjector.Commit("v", Strong);
        var c2 = CommitmentSchemeProjector.Commit("v", "ff" + Strong.Substring(2));
        Assert.NotEqual(c1, c2);
    }

    [Fact]
    public void Verify_NullValue_Throws()
    {
        Assert.Throws<ArgumentNullException>(() =>
            CommitmentSchemeProjector.Verify(null!, Strong, "00"));
    }

    [Fact]
    public void Verify_BlankNonce_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            CommitmentSchemeProjector.Verify("v", " ", "00"));
    }

    [Fact]
    public void Verify_BlankCommitment_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            CommitmentSchemeProjector.Verify("v", Strong, " "));
    }

    [Fact]
    public void Verify_MalformedNonce_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            CommitmentSchemeProjector.Verify("v", "not-hex", "00"));
    }
}
