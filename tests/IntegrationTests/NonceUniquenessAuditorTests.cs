using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class NonceUniquenessAuditorTests
{
    [Fact]
    public void Audit_AllUnique_NoCollisions()
    {
        var uses = new[]
        {
            new NonceUse("n1", 1), new NonceUse("n2", 2), new NonceUse("n3", 3),
        };
        var r = NonceUniquenessAuditor.Audit(uses, window: 10);
        Assert.Equal(0, r.CollisionCount);
        Assert.Equal(3, r.UniqueCount);
        Assert.Contains("VL.cog.nonce", r.Reason);
    }

    [Fact]
    public void Audit_Collision_FlaggedWithCount()
    {
        var uses = new[]
        {
            new NonceUse("dup", 1), new NonceUse("dup", 5), new NonceUse("dup", 9),
            new NonceUse("uniq", 2),
        };
        var r = NonceUniquenessAuditor.Audit(uses, window: 100);
        Assert.Equal(1, r.CollisionCount);
        Assert.Equal(3, r.Collisions[0].Count);
        Assert.Equal(1, r.Collisions[0].FirstTs);
        Assert.Equal(9, r.Collisions[0].LastTs);
    }

    [Fact]
    public void Audit_InWindowReplaysCounted()
    {
        var uses = new[]
        {
            new NonceUse("a", 1), new NonceUse("a", 2),
            new NonceUse("b", 1), new NonceUse("b", 100),
        };
        var r = NonceUniquenessAuditor.Audit(uses, window: 5);
        Assert.Equal(2, r.CollisionCount);
        Assert.Equal(1, r.InWindowCount); // only "a" fits in window=5
    }

    [Fact]
    public void Audit_OrderedByDescendingCount()
    {
        var uses = new[]
        {
            new NonceUse("low", 1), new NonceUse("low", 2),
            new NonceUse("high", 3), new NonceUse("high", 4), new NonceUse("high", 5),
        };
        var r = NonceUniquenessAuditor.Audit(uses, window: 1000);
        Assert.Equal("high", r.Collisions[0].Nonce);
        Assert.Equal("low", r.Collisions[1].Nonce);
    }

    [Fact]
    public void Audit_UniqueCountCorrect()
    {
        var uses = new[]
        {
            new NonceUse("a", 1), new NonceUse("a", 2), new NonceUse("b", 3),
        };
        var r = NonceUniquenessAuditor.Audit(uses, window: 1);
        Assert.Equal(2, r.UniqueCount); // a and b
        Assert.Equal(3, r.UseCount);
    }

    [Fact]
    public void Audit_EmptyUses_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            NonceUniquenessAuditor.Audit(Array.Empty<NonceUse>(), window: 1));
    }

    [Fact]
    public void Audit_NullUses_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => NonceUniquenessAuditor.Audit(null!, window: 1));
    }

    [Fact]
    public void Audit_NegativeWindow_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            NonceUniquenessAuditor.Audit(new[] { new NonceUse("a", 0) }, window: -1));
    }

    [Fact]
    public void Audit_BlankNonce_Throws()
    {
        Assert.Throws<ArgumentException>(() => new NonceUse(" ", 1));
    }

    [Fact]
    public void Audit_NegativeTimestamp_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new NonceUse("a", -1));
    }
}
