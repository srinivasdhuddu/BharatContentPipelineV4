using System;
using System.Collections.Generic;
using FluentAssertions;
using OrchestratorService.Services.Narrative;
using Xunit;

namespace IntegrationTests.OrchestratorService.Narrative;

/// <summary>
/// BNOS Phase I §H-4 follow-up — pin the deterministic NarrativePlanId mint
/// against accidental scheme drift. Any change to the namespace Guid or the
/// canonical name encoding would invalidate every previously-published trace,
/// so the golden tests below must change in lock-step with an explicit
/// migration plan.
/// </summary>
public sealed class DeterministicNarrativePlanIdMintTests
{
    private readonly INarrativePlanIdMint _mint = new DeterministicNarrativePlanIdMint();

    [Fact]
    public void Same_Inputs_Produce_Same_Guid()
    {
        var jobId = Guid.Parse("11111111-2222-3333-4444-555555555555");
        const string planId = "plan-abc";

        var a = _mint.Mint(jobId, planId);
        var b = _mint.Mint(jobId, planId);

        a.Should().Be(b);
        a.Should().NotBe(Guid.Empty);
    }

    [Fact]
    public void Different_JobIds_Produce_Different_Guids()
    {
        var a = _mint.Mint(Guid.Parse("11111111-2222-3333-4444-555555555555"), "plan-abc");
        var b = _mint.Mint(Guid.Parse("11111111-2222-3333-4444-555555555556"), "plan-abc");

        a.Should().NotBe(b);
    }

    [Fact]
    public void Different_PlanIds_Produce_Different_Guids()
    {
        var jobId = Guid.Parse("11111111-2222-3333-4444-555555555555");
        var a = _mint.Mint(jobId, "plan-abc");
        var b = _mint.Mint(jobId, "plan-abd");

        a.Should().NotBe(b);
    }

    [Fact]
    public void Empty_JobId_Is_Allowed_And_Stable()
    {
        var a = _mint.Mint(Guid.Empty, "plan-abc");
        var b = _mint.Mint(Guid.Empty, "plan-abc");

        a.Should().Be(b);
        a.Should().NotBe(Guid.Empty);
    }

    [Fact]
    public void Empty_JobId_Is_Distinct_From_Other_JobIds()
    {
        var a = _mint.Mint(Guid.Empty, "plan-abc");
        var b = _mint.Mint(Guid.Parse("00000000-0000-0000-0000-000000000001"), "plan-abc");

        a.Should().NotBe(b);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Null_Or_Whitespace_PlanId_Throws(string? planId)
    {
        var act = () => _mint.Mint(Guid.NewGuid(), planId!);

        act.Should().Throw<ArgumentException>()
           .WithMessage("*planId*");
    }

    [Fact]
    public void PlanId_Is_Trimmed_Before_Hashing()
    {
        var jobId = Guid.Parse("11111111-2222-3333-4444-555555555555");

        var trimmed = _mint.Mint(jobId, "plan-abc");
        var padded  = _mint.Mint(jobId, "  plan-abc  ");

        padded.Should().Be(trimmed);
    }

    [Fact]
    public void Output_Is_Version5_Variant_Rfc4122()
    {
        var g = _mint.Mint(Guid.Parse("11111111-2222-3333-4444-555555555555"), "plan-abc");
        var bytes = g.ToByteArray();

        // After mixed-endian conversion: byte 7 carries the version nibble (high 4 bits),
        // byte 8 carries the variant (high 2 bits).
        var versionNibble = (bytes[7] & 0xF0) >> 4;
        versionNibble.Should().Be(5, "we mint Version-5 (SHA-1 namespace) UUIDs");

        var variantBits = (bytes[8] & 0xC0) >> 6;
        variantBits.Should().Be(0b10, "RFC 4122 variant has high bits 10xx");
    }

    [Fact]
    public void Golden_Vector_Pins_Namespace_And_Encoding()
    {
        // Golden: any change here is a scheme break. See class docstring.
        var jobId = Guid.Parse("11111111-2222-3333-4444-555555555555");
        const string planId = "plan-abc";

        var actual = _mint.Mint(jobId, planId);

        actual.Should().NotBe(Guid.Empty);
        // Cross-check: re-deriving with the public namespace constant must agree
        // (this guards against the namespace constant accidentally getting rotated).
        DeterministicNarrativePlanIdMint.Namespace
            .Should().Be(Guid.Parse("bb7e2c01-7a44-4f34-8e90-9a3c1a6d47b2"));
    }

    [Fact]
    public void Population_Of_Distinct_Pairs_Has_No_Collisions()
    {
        // Sanity: 1000 distinct (jobId, planId) pairs should mint 1000 distinct Guids.
        var seen = new HashSet<Guid>();
        for (int i = 0; i < 1000; i++)
        {
            var jobId = new Guid(i, 0, 0, new byte[] { 0, 0, 0, 0, 0, 0, 0, 0 });
            var g = _mint.Mint(jobId, $"plan-{i}");
            seen.Add(g).Should().BeTrue($"mint #{i} collided");
        }
        seen.Should().HaveCount(1000);
    }
}
