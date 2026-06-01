using System;
using System.Collections.Generic;
using SharedLibrary.Idempotency;
using Xunit;

namespace IntegrationTests.Idempotency;

/// <summary>
/// LEVEL3 Phase 17 — IdempotencyCache contracts.
///
/// Pure stateless surface; cache itself owns thread-safety and TTL.
/// </summary>
public class IdempotencyCacheTests
{
    [Fact]
    public void Same_Body_Returns_Same_Cached_Body()
    {
        var c = new IdempotencyCache();
        var key = "hdr:demo";
        Assert.Null(c.Get(key));
        c.Put(key, "{\"r\":1}");
        Assert.Equal("{\"r\":1}", c.Get(key));
        Assert.Equal("{\"r\":1}", c.Get(key));
    }

    [Fact]
    public void Different_Body_Yields_Different_Slot()
    {
        var c = new IdempotencyCache();
        c.Put("hdr:a", "A");
        c.Put("hdr:b", "B");
        Assert.Equal("A", c.Get("hdr:a"));
        Assert.Equal("B", c.Get("hdr:b"));
    }

    [Fact]
    public void Expired_Entry_Returns_Null_And_Is_Evicted()
    {
        var now = new DateTime(2026, 5, 4, 12, 0, 0, DateTimeKind.Utc);
        var clock = now;
        var c = new IdempotencyCache(() => clock, TimeSpan.FromHours(1));
        c.Put("k", "VAL");
        Assert.Equal("VAL", c.Get("k"));
        clock = now.AddHours(2);
        Assert.Null(c.Get("k"));
        Assert.Equal(0, c.Count);
    }

    [Fact]
    public void ResolveKey_Prefers_Explicit_Header()
    {
        var k = IdempotencyCache.ResolveKey("CLIENT-1", new byte[] { 1, 2, 3 });
        Assert.Equal("hdr:CLIENT-1", k);
    }

    [Fact]
    public void ResolveKey_Hashes_Body_When_Header_Blank()
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes("{\"a\":1}");
        var k1 = IdempotencyCache.ResolveKey(null, bytes);
        var k2 = IdempotencyCache.ResolveKey("", bytes);
        var k3 = IdempotencyCache.ResolveKey("   ", bytes);
        Assert.StartsWith("body:", k1);
        Assert.Equal(k1, k2);
        Assert.Equal(k1, k3);
        // Different body ⇒ different key.
        var kOther = IdempotencyCache.ResolveKey(null, System.Text.Encoding.UTF8.GetBytes("{\"a\":2}"));
        Assert.NotEqual(k1, kOther);
    }

    [Fact]
    public void CanonicalJson_Is_CamelCase_And_Deterministic()
    {
        var a = IdempotencyCache.CanonicalJson(new { Hello = "world", N = 42 });
        var b = IdempotencyCache.CanonicalJson(new { Hello = "world", N = 42 });
        Assert.Equal(a, b);
        var s = System.Text.Encoding.UTF8.GetString(a);
        Assert.Contains("\"hello\":\"world\"", s);
        Assert.Contains("\"n\":42", s);
    }

    [Fact]
    public void Default_Ttl_Is_24_Hours()
    {
        Assert.Equal(TimeSpan.FromHours(24), IdempotencyCache.DefaultTtl);
    }

    [Fact]
    public void Empty_Or_Null_Key_Returns_Null_From_Get()
    {
        var c = new IdempotencyCache();
        Assert.Null(c.Get(""));
        Assert.Null(c.Get(null!));
    }
}
