// Bharat Cinema OS · Stage-1 Development · E0.5.S6 tests — Mp4ContentHash.

using System;
using System.IO;
using SharedLibrary.Intelligence.Lab.SelfCert;

namespace IntegrationTests.CinemaOSDev.SelfCert;

[Trait("Phase", "Dev-S6")]
public sealed class Mp4ContentHashTests
{
    [Fact]
    public void Empty_Bytes_Hash_Matches_Known_Sha256()
    {
        // SHA-256("") = e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855
        Assert.Equal(
            "E3B0C44298FC1C149AFBF4C8996FB92427AE41E4649B934CA495991B7852B855",
            Mp4ContentHash.ComputeSha256Hex(Array.Empty<byte>()));
    }

    [Fact]
    public void Same_Bytes_Same_Hex()
    {
        var bytes = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 };
        var a = Mp4ContentHash.ComputeSha256Hex(bytes);
        var b = Mp4ContentHash.ComputeSha256Hex(bytes);
        Assert.Equal(a, b);
        Assert.Equal(64, a.Length);
    }

    [Fact]
    public void One_Bit_Flip_Changes_Hex()
    {
        var a = new byte[] { 1, 2, 3, 4 };
        var b = new byte[] { 1, 2, 3, 5 };
        Assert.NotEqual(
            Mp4ContentHash.ComputeSha256Hex(a),
            Mp4ContentHash.ComputeSha256Hex(b));
    }

    [Fact]
    public void File_And_Bytes_Overloads_Agree()
    {
        var bytes = new byte[] { 9, 8, 7, 6, 5, 4, 3, 2, 1 };
        var temp = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(temp, bytes);
            Assert.Equal(
                Mp4ContentHash.ComputeSha256Hex(bytes),
                Mp4ContentHash.ComputeSha256Hex(temp));
        }
        finally { File.Delete(temp); }
    }

    [Fact]
    public void Null_Path_Throws()
    {
        Assert.Throws<ArgumentNullException>(
            () => Mp4ContentHash.ComputeSha256Hex((string)null!));
    }
}
