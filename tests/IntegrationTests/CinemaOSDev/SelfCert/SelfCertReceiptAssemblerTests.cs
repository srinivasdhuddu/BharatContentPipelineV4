// Bharat Cinema OS · Stage-1 Development · E0.5.S6 tests — Assembler.

using System;
using System.Collections.Immutable;
using SharedLibrary.Intelligence.Lab.SelfCert;

namespace IntegrationTests.CinemaOSDev.SelfCert;

[Trait("Phase", "Dev-S6")]
public sealed class SelfCertReceiptAssemblerTests
{
    private static SelfCertVerdict V(string axis, string verdict = "Pass", double score = 0.9)
        => new(axis, score, 0.5, verdict, $"cinema.dev.selfcert.fixture|axis={axis}");

    private static ImmutableArray<SelfCertVerdict> SamplePerAxis() => ImmutableArray.Create(
        V(SelfCertAxis.VideoMotionEnergy),
        V(SelfCertAxis.AudioLufs),
        V(SelfCertAxis.NarrativeHook));

    private static SelfCertAggregateResult PassResult()
        => new(SelfCertAxis.AggregatePass, null, "DEADBEEF", "cinema.dev.selfcert.aggregate|verdict=Pass|fails=0");

    private static SelfCertAggregateResult RegenResult(int attempt = 1, int max = 2)
        => new(SelfCertAxis.AggregateRegenAxis, SelfCertAxis.VideoMotionEnergy,
               "CAFEBABE",
               $"cinema.dev.selfcert.aggregate|verdict=AggregateRegenAxis|axis=video.motionEnergy|attempt={attempt}/{max}");

    [Fact]
    public void Assemble_Sets_Schema_And_Verdict()
    {
        var r = SelfCertReceiptAssembler.Assemble(
            jobId: "job-1", stageId: "stage-2", seed: 42L,
            perAxis: SamplePerAxis(),
            aggregate: PassResult(),
            mp4Sha256Hex: "ABCDEF");

        Assert.Equal(SelfCertReceipt.SchemaTag, r.Schema);
        Assert.Equal("job-1", r.JobId);
        Assert.Equal("stage-2", r.StageId);
        Assert.Equal(42L, r.Seed);
        Assert.Equal(SelfCertAxis.AggregatePass, r.FinalVerdict);
        Assert.Equal("ABCDEF", r.Mp4Sha256Hex);
        Assert.Equal(3, r.PerAxis.Length);
        Assert.Equal("", r.ContentHashBlake2b);
        Assert.Equal("", r.SignatureHex);
        Assert.Contains(SelfCertReceiptAssembler.Ns, r.Reason);
        Assert.Contains("agg=", r.Reason);
    }

    [Fact]
    public void Pass_Verdict_RegenAttempts_Is_Zero()
    {
        var r = SelfCertReceiptAssembler.Assemble(
            "j", "s", 1L, SamplePerAxis(), PassResult(), "AA");
        Assert.Equal(0, r.RegenAttempts);
    }

    [Fact]
    public void RegenAxis_Verdict_RegenAttempts_Parsed_From_Reason()
    {
        var r = SelfCertReceiptAssembler.Assemble(
            "j", "s", 1L, SamplePerAxis(), RegenResult(attempt: 1, max: 2), "AA");
        Assert.Equal(1, r.RegenAttempts);

        var r2 = SelfCertReceiptAssembler.Assemble(
            "j", "s", 1L, SamplePerAxis(), RegenResult(attempt: 2, max: 2), "AA");
        Assert.Equal(2, r2.RegenAttempts);
    }

    [Fact]
    public void Same_Inputs_Produce_Byte_Equal_Receipts()
    {
        var a = SelfCertReceiptAssembler.Assemble("j", "s", 7L, SamplePerAxis(), PassResult(), "AA");
        var b = SelfCertReceiptAssembler.Assemble("j", "s", 7L, SamplePerAxis(), PassResult(), "AA");
        // ImmutableArray<T> uses reference equality so we compare canonical
        // JSON bytes (which is what the signer hashes anyway).
        Assert.Equal(
            SelfCertReceiptSigner.CanonicalJson(a),
            SelfCertReceiptSigner.CanonicalJson(b));
    }

    [Fact]
    public void Null_Inputs_Throw()
    {
        Assert.Throws<ArgumentNullException>(
            () => SelfCertReceiptAssembler.Assemble(null!, "s", 1L, SamplePerAxis(), PassResult(), "AA"));
        Assert.Throws<ArgumentNullException>(
            () => SelfCertReceiptAssembler.Assemble("j", null!, 1L, SamplePerAxis(), PassResult(), "AA"));
        Assert.Throws<ArgumentNullException>(
            () => SelfCertReceiptAssembler.Assemble("j", "s", 1L, SamplePerAxis(), null!, "AA"));
        Assert.Throws<ArgumentNullException>(
            () => SelfCertReceiptAssembler.Assemble("j", "s", 1L, SamplePerAxis(), PassResult(), null!));
        Assert.Throws<ArgumentNullException>(
            () => SelfCertReceiptAssembler.Assemble("j", "s", 1L, default, PassResult(), "AA"));
    }
}
