using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class CrcPolynomialCheckerTests
{
    [Fact]
    public void Compute_ZeroData_ZeroRemainder()
    {
        var data = new byte[] { 0, 0, 0 };
        // CRC-3 with poly x^3+x+1 (0b011 lower bits), degree 3 -> 0
        uint crc = CrcPolynomialChecker.Compute(data, polynomial: 0b011, degree: 3);
        Assert.Equal(0u, crc);
    }

    [Fact]
    public void Validate_RoundTrip_Detects()
    {
        var data = new byte[] { 0xAB, 0xCD };
        uint poly = 0b011; // x^3+x+1
        int deg = 3;
        uint crc = CrcPolynomialChecker.Compute(data, poly, deg);
        var ok = CrcPolynomialChecker.Validate(data, poly, deg, crc);
        Assert.True(ok.IsValid);
        var bad = CrcPolynomialChecker.Validate(data, poly, deg, crc ^ 1);
        Assert.False(bad.IsValid);
    }

    [Fact]
    public void Compute_NonZeroData_NonZeroCrc()
    {
        uint crc = CrcPolynomialChecker.Compute(new byte[] { 0xFF }, polynomial: 0b011, degree: 3);
        Assert.NotEqual(0u, crc);
    }

    [Fact]
    public void Compute_Validates_Inputs()
    {
        Assert.Throws<ArgumentNullException>(() => CrcPolynomialChecker.Compute(null!, 1, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => CrcPolynomialChecker.Compute(new byte[1], 1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => CrcPolynomialChecker.Compute(new byte[1], 1, 33));
        Assert.Throws<ArgumentNullException>(() => CrcPolynomialChecker.Validate(null!, 1, 3, 0));
    }
}
