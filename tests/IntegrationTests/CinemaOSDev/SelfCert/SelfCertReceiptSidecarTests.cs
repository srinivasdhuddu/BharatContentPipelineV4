// Bharat Cinema OS · Stage-1 Development · E0.5.S6 tests — Sidecar IO.

using System;
using System.Collections.Immutable;
using System.IO;
using System.Numerics;
using SharedLibrary.Intelligence.Lab.SelfCert;

namespace IntegrationTests.CinemaOSDev.SelfCert;

[Trait("Phase", "Dev-S6")]
public sealed class SelfCertReceiptSidecarTests
{
    // Charter fixture triple.
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static SelfCertReceipt SignedSample(string mp4Sha)
    {
        var perAxis = ImmutableArray.Create(
            new SelfCertVerdict(SelfCertAxis.VideoMotionEnergy, 0.9, 0.2, "Pass",
                "cinema.dev.selfcert.fixture|axis=video.motionEnergy"));
        var unsigned = SelfCertReceiptAssembler.Assemble(
            "job-1", "stage-2", 42L, perAxis,
            new SelfCertAggregateResult(SelfCertAxis.AggregatePass, null, "DEADBEEF",
                "cinema.dev.selfcert.aggregate|verdict=Pass|fails=0"),
            mp4Sha);
        return SelfCertReceiptSigner.Sign(unsigned, D, E, N);
    }

    private static string WriteTempMp4(byte[] content)
    {
        var path = Path.Combine(Path.GetTempPath(),
            $"sidecar-{Guid.NewGuid():N}.mp4");
        File.WriteAllBytes(path, content);
        return path;
    }

    private static void Cleanup(string mp4Path)
    {
        try { File.Delete(mp4Path); } catch { /* swallow */ }
        try { File.Delete(SelfCertReceiptSidecar.SidecarPath(mp4Path)); } catch { /* swallow */ }
    }

    [Fact]
    public void SidecarPath_Appends_Suffix()
    {
        var p = SelfCertReceiptSidecar.SidecarPath("foo/bar/clip.mp4");
        Assert.Equal("foo/bar/clip.mp4.selfcert.json", p);
    }

    [Fact]
    public void Write_Then_Read_Then_Verify_True()
    {
        var mp4 = WriteTempMp4(new byte[] { 1, 2, 3, 4, 5 });
        try
        {
            var mp4Sha = Mp4ContentHash.ComputeSha256Hex(mp4);
            var signed = SignedSample(mp4Sha);

            var sidecar = SelfCertReceiptSidecar.Write(signed, mp4);
            Assert.True(File.Exists(sidecar));

            var roundtrip = SelfCertReceiptSidecar.Read(mp4);
            Assert.Equal(signed.SignatureHex, roundtrip.SignatureHex);
            Assert.Equal(signed.ContentHashBlake2b, roundtrip.ContentHashBlake2b);
            Assert.Equal(signed.FinalVerdict, roundtrip.FinalVerdict);

            Assert.True(SelfCertReceiptSidecar.Verify(mp4, E, N));
        }
        finally { Cleanup(mp4); }
    }

    [Fact]
    public void Write_Refuses_Unsigned_Receipt()
    {
        var mp4 = WriteTempMp4(new byte[] { 1, 2 });
        try
        {
            var unsigned = SelfCertReceiptAssembler.Assemble(
                "j", "s", 1L,
                ImmutableArray.Create(new SelfCertVerdict(
                    SelfCertAxis.VideoMotionEnergy, 0.9, 0.2, "Pass", "x")),
                new SelfCertAggregateResult(SelfCertAxis.AggregatePass, null, "AA", "y"),
                "BB");
            Assert.Throws<InvalidOperationException>(
                () => SelfCertReceiptSidecar.Write(unsigned, mp4));
        }
        finally { Cleanup(mp4); }
    }

    [Fact]
    public void Write_Refuses_To_Overwrite_Without_Force()
    {
        var mp4 = WriteTempMp4(new byte[] { 1 });
        try
        {
            var signed = SignedSample(Mp4ContentHash.ComputeSha256Hex(mp4));
            SelfCertReceiptSidecar.Write(signed, mp4);
            Assert.Throws<IOException>(
                () => SelfCertReceiptSidecar.Write(signed, mp4));
            // overwrite=true succeeds.
            SelfCertReceiptSidecar.Write(signed, mp4, overwrite: true);
        }
        finally { Cleanup(mp4); }
    }

    [Fact]
    public void Verify_False_When_Sidecar_Missing()
    {
        var mp4 = WriteTempMp4(new byte[] { 1 });
        try { Assert.False(SelfCertReceiptSidecar.Verify(mp4, E, N)); }
        finally { Cleanup(mp4); }
    }

    [Fact]
    public void Verify_False_When_Mp4_Bytes_Mutated()
    {
        var mp4 = WriteTempMp4(new byte[] { 1, 2, 3, 4 });
        try
        {
            var signed = SignedSample(Mp4ContentHash.ComputeSha256Hex(mp4));
            SelfCertReceiptSidecar.Write(signed, mp4);
            Assert.True(SelfCertReceiptSidecar.Verify(mp4, E, N));

            File.WriteAllBytes(mp4, new byte[] { 1, 2, 3, 99 });
            Assert.False(SelfCertReceiptSidecar.Verify(mp4, E, N));
        }
        finally { Cleanup(mp4); }
    }

    [Fact]
    public void Verify_False_When_Sidecar_Json_Tampered()
    {
        var mp4 = WriteTempMp4(new byte[] { 7, 7, 7 });
        try
        {
            var signed = SignedSample(Mp4ContentHash.ComputeSha256Hex(mp4));
            var sidecar = SelfCertReceiptSidecar.Write(signed, mp4);

            // Flip one byte inside the sidecar JSON: corrupt the
            // assembler Ns marker (guaranteed to be present in Reason).
            var bytes = File.ReadAllBytes(sidecar);
            int idx = System.Text.Encoding.UTF8.GetString(bytes).IndexOf("selfcert.assembler", StringComparison.Ordinal);
            Assert.True(idx >= 0, "assembler Ns marker not found in sidecar JSON");
            bytes[idx] = (byte)'X'; // 's' -> 'X'
            File.WriteAllBytes(sidecar, bytes);

            Assert.False(SelfCertReceiptSidecar.Verify(mp4, E, N));
        }
        finally { Cleanup(mp4); }
    }

    [Fact]
    public void Verify_False_When_Sidecar_Bound_To_Different_Mp4()
    {
        var mp4 = WriteTempMp4(new byte[] { 10, 11, 12 });
        try
        {
            // Sign for a *different* mp4 hash so the binding mismatches.
            var signed = SignedSample("00112233445566778899AABBCCDDEEFF");
            SelfCertReceiptSidecar.Write(signed, mp4);
            Assert.False(SelfCertReceiptSidecar.Verify(mp4, E, N));
        }
        finally { Cleanup(mp4); }
    }
}
