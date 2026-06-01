using System;
using System.Numerics;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record RsaSignatureResult(
    BigInteger Signature,
    bool VerificationOk,
    string Reason);

/// <summary>
/// Textbook RSA signature primitive (no padding) operating on a
/// pre-hashed message represented as an integer m &lt; n. The signer
/// holds the private exponent d and modulus n; signature is
/// s = m^d mod n. Verification recovers m' = s^e mod n and compares.
/// This is the schoolbook/raw RSA primitive used solely for studying
/// the modular-exponentiation core; production usage requires a
/// padding scheme (PSS / PKCS#1 v1.5).
/// </summary>
public static class RsaModularSign
{
    private const string Ns = "VL.cog.rsa";

    public static BigInteger Sign(BigInteger message, BigInteger d, BigInteger n)
    {
        if (n <= 1) throw new ArgumentOutOfRangeException(nameof(n));
        if (d < 0) throw new ArgumentOutOfRangeException(nameof(d));
        if (message < 0 || message >= n) throw new ArgumentOutOfRangeException(nameof(message));
        return BigInteger.ModPow(message, d, n);
    }

    public static RsaSignatureResult SignAndVerify(BigInteger message, BigInteger d, BigInteger e, BigInteger n)
    {
        if (n <= 1) throw new ArgumentOutOfRangeException(nameof(n));
        if (e < 0) throw new ArgumentOutOfRangeException(nameof(e));
        if (d < 0) throw new ArgumentOutOfRangeException(nameof(d));
        if (message < 0 || message >= n) throw new ArgumentOutOfRangeException(nameof(message));
        var s = BigInteger.ModPow(message, d, n);
        var recovered = BigInteger.ModPow(s, e, n);
        bool ok = recovered == message;
        return new RsaSignatureResult(s, ok, $"{Ns} bits={n.GetByteCount() * 8}, ok={ok}");
    }
}
