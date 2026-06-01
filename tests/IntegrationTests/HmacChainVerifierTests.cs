using System;
using System.Collections.Generic;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class HmacChainVerifierTests
{
    private const string Key = "00112233445566778899aabbccddeeff";

    [Fact]
    public void Verify_BuiltChain_IsValid()
    {
        var chain = HmacChainVerifier.Build(Key, new[] { "a", "b", "c" });
        var r = HmacChainVerifier.Verify(Key, chain);
        Assert.True(r.Valid);
        Assert.Equal(-1, r.FirstBrokenIndex);
        Assert.Equal(3, r.EntryCount);
        Assert.Contains("VL.cog.hmac", r.Reason);
    }

    [Fact]
    public void Verify_TamperedPayload_BreaksAtIndex()
    {
        var chain = HmacChainVerifier.Build(Key, new[] { "a", "b", "c" });
        var tampered = new List<HmacLogEntry>(chain);
        tampered[1] = new HmacLogEntry(1, "EVIL", chain[1].Mac);

        var r = HmacChainVerifier.Verify(Key, tampered);

        Assert.False(r.Valid);
        Assert.Equal(1, r.FirstBrokenIndex);
    }

    [Fact]
    public void Verify_TamperedMac_BreaksAtIndex()
    {
        var chain = HmacChainVerifier.Build(Key, new[] { "a", "b" });
        var tampered = new List<HmacLogEntry>(chain);
        tampered[0] = new HmacLogEntry(0, chain[0].Payload, "00" + chain[0].Mac.Substring(2));

        var r = HmacChainVerifier.Verify(Key, tampered);

        Assert.False(r.Valid);
        Assert.Equal(0, r.FirstBrokenIndex);
    }

    [Fact]
    public void Verify_OutOfOrderIndex_BreaksAtIndex()
    {
        var chain = HmacChainVerifier.Build(Key, new[] { "a", "b" });
        var swapped = new List<HmacLogEntry> { chain[1], chain[0] };

        var r = HmacChainVerifier.Verify(Key, swapped);

        Assert.False(r.Valid);
        Assert.Equal(0, r.FirstBrokenIndex);
    }

    [Fact]
    public void Verify_DifferentKey_BreaksAtZero()
    {
        var chain = HmacChainVerifier.Build(Key, new[] { "a", "b" });
        var r = HmacChainVerifier.Verify("ff" + Key.Substring(2), chain);
        Assert.False(r.Valid);
        Assert.Equal(0, r.FirstBrokenIndex);
    }

    [Fact]
    public void Verify_NullEntries_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => HmacChainVerifier.Verify(Key, null!));
    }

    [Fact]
    public void Verify_EmptyEntries_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            HmacChainVerifier.Verify(Key, Array.Empty<HmacLogEntry>()));
    }

    [Fact]
    public void Build_InvalidKey_Throws()
    {
        Assert.Throws<ArgumentException>(() => HmacChainVerifier.Build("not-hex", new[] { "a" }));
        Assert.Throws<ArgumentException>(() => HmacChainVerifier.Build(string.Empty, new[] { "a" }));
    }

    [Fact]
    public void Build_NullPayloads_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => HmacChainVerifier.Build(Key, null!));
    }

    [Fact]
    public void Verify_LongChain_AllValid()
    {
        var payloads = new List<string>();
        for (var i = 0; i < 50; i++) payloads.Add($"event-{i}");
        var chain = HmacChainVerifier.Build(Key, payloads);
        var r = HmacChainVerifier.Verify(Key, chain);
        Assert.True(r.Valid);
    }
}
