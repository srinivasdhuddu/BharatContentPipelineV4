// E20.G3 — Canon watermark primitive (KAN-301).

using System;
using System.Numerics;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.CanonGate.V1.Watermark;
using Xunit;

namespace IntegrationTests.CanonGate;

[Trait("Phase", "Real-CanonGate-G3")]
public sealed class CanonWatermarkTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static readonly byte[] OutputBytes = Encoding.UTF8.GetBytes("krishna-scene-frame-1");

    private static WatermarkReceipt Signed() =>
        CanonWatermarkSigner.Sign(
            CanonWatermarkSigner.Assemble(OutputBytes, "job-001", 42L), D, E, N);

    [Fact]
    public void Signed_Verifies()
    {
        var r = Signed();
        CanonWatermarkSigner.Verify(r, E, N).Should().BeTrue();
        r.Schema.Should().Be(WatermarkReceipt.SchemaTag);
        r.WatermarkHashBlake2b.Should().NotBeEmpty();
        r.OutputHashBlake2b.Should().NotBeEmpty();
    }

    [Fact]
    public void Refuses_Output_Bytes_Empty()
    {
        Action a = () => CanonWatermarkSigner.Assemble(Array.Empty<byte>(), "job", 0);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.gate.canon.watermark|output-bytes-empty");
    }

    [Fact]
    public void Refuses_JobId_Empty()
    {
        Action a = () => CanonWatermarkSigner.Assemble(OutputBytes, "", 0);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.gate.canon.watermark|job-id-empty");
    }

    [Fact]
    public void Refuses_Seed_Negative()
    {
        Action a = () => CanonWatermarkSigner.Assemble(OutputBytes, "job", -1);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.gate.canon.watermark|seed-negative");
    }

    [Fact]
    public void Determinism_Identical_Inputs_Identical_Watermark()
    {
        var a = CanonWatermarkSigner.Compute(OutputBytes, "job-001", 42L);
        var b = CanonWatermarkSigner.Compute(OutputBytes, "job-001", 42L);
        a.Should().Equal(b);
    }

    [Fact]
    public void Different_Seed_Different_Watermark()
    {
        var a = CanonWatermarkSigner.Compute(OutputBytes, "job-001", 42L);
        var b = CanonWatermarkSigner.Compute(OutputBytes, "job-001", 43L);
        a.Should().NotEqual(b);
    }

    [Fact]
    public void Different_Output_Different_Watermark()
    {
        var a = CanonWatermarkSigner.Compute(OutputBytes, "job-001", 42L);
        var b = CanonWatermarkSigner.Compute(Encoding.UTF8.GetBytes("other-bytes"), "job-001", 42L);
        a.Should().NotEqual(b);
    }

    [Fact]
    public void Different_JobId_Different_Watermark()
    {
        var a = CanonWatermarkSigner.Compute(OutputBytes, "job-001", 42L);
        var b = CanonWatermarkSigner.Compute(OutputBytes, "job-002", 42L);
        a.Should().NotEqual(b);
    }

    [Fact]
    public void Tamper_Breaks_Verify()
    {
        var r = Signed();
        CanonWatermarkSigner.Verify(r with { Seed = 99L }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Unsigned_Verify_False()
    {
        var r = Signed();
        CanonWatermarkSigner.Verify(r with { SignatureHex = "" }, E, N).Should().BeFalse();
    }
}
