using System;
using System.Numerics;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record DhKexResult(
    BigInteger SharedSecret,
    bool Agreement,
    string Reason);

/// <summary>
/// Finite-field Diffie-Hellman key exchange over the multiplicative
/// group Z_p^*. Given prime p, generator g, and two private exponents
/// a, b in [1, p-2], compute public values A = g^a mod p, B = g^b mod p
/// and the shared secret K = B^a = A^b = g^{ab} mod p. Confirms both
/// sides arrive at the same value. This primitive is the textbook DH;
/// production deployments must use safe primes / RFC 7919 groups and
/// constant-time exponentiation.
/// </summary>
public static class DiffieHellmanKex
{
    private const string Ns = "VL.cog.dh";

    public static BigInteger PublicValue(BigInteger generator, BigInteger privateKey, BigInteger prime)
    {
        if (prime <= 2) throw new ArgumentOutOfRangeException(nameof(prime));
        if (generator <= 1 || generator >= prime) throw new ArgumentOutOfRangeException(nameof(generator));
        if (privateKey < 1 || privateKey >= prime - 1) throw new ArgumentOutOfRangeException(nameof(privateKey));
        return BigInteger.ModPow(generator, privateKey, prime);
    }

    public static DhKexResult Exchange(BigInteger generator, BigInteger privA, BigInteger privB, BigInteger prime)
    {
        if (prime <= 2) throw new ArgumentOutOfRangeException(nameof(prime));
        if (generator <= 1 || generator >= prime) throw new ArgumentOutOfRangeException(nameof(generator));
        if (privA < 1 || privA >= prime - 1) throw new ArgumentOutOfRangeException(nameof(privA));
        if (privB < 1 || privB >= prime - 1) throw new ArgumentOutOfRangeException(nameof(privB));
        var pubA = BigInteger.ModPow(generator, privA, prime);
        var pubB = BigInteger.ModPow(generator, privB, prime);
        var sA = BigInteger.ModPow(pubB, privA, prime);
        var sB = BigInteger.ModPow(pubA, privB, prime);
        bool agree = sA == sB;
        return new DhKexResult(sA, agree, $"{Ns} bits={prime.GetByteCount() * 8}, agree={agree}");
    }
}
