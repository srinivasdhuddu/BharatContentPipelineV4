using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record Pbkdf2Report(
    byte[] DerivedKey,
    string DerivedKeyHex,
    int Iterations,
    int SaltLength,
    int KeyLength,
    string Reason);

public static class Pbkdf2HmacSha256
{
    private const string Ns = "VL.cog.pbkdf2";

    /// <summary>PBKDF2 (RFC 8018 / RFC 2898 sec. 5.2) with HMAC-SHA-256 as the PRF:
    /// DK = T_1 || T_2 || ... where T_i = U_1 XOR U_2 XOR ... XOR U_c,
    /// U_1 = PRF(P, S || INT(i)), U_j = PRF(P, U_{j-1}). Iteration count c is the
    /// work factor; OWASP 2023 recommends c &gt;= 600,000 for HMAC-SHA-256.</summary>
    public static Pbkdf2Report Derive(byte[] password, byte[] salt, int iterations, int keyLength)
    {
        if (password is null) throw new ArgumentNullException(nameof(password));
        if (salt is null) throw new ArgumentNullException(nameof(salt));
        if (iterations <= 0) throw new ArgumentOutOfRangeException(nameof(iterations));
        if (keyLength <= 0) throw new ArgumentOutOfRangeException(nameof(keyLength));

        var dk = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, keyLength);
        string hex = Convert.ToHexString(dk).ToLowerInvariant();
        string reason = string.Format(CultureInfo.InvariantCulture,
            "{0} c={1}, saltLen={2}, dkLen={3}",
            Ns, iterations, salt.Length, keyLength);
        return new Pbkdf2Report(dk, hex, iterations, salt.Length, keyLength, reason);
    }

    public static Pbkdf2Report DeriveUtf8(string password, byte[] salt, int iterations, int keyLength)
    {
        if (password is null) throw new ArgumentNullException(nameof(password));
        return Derive(Encoding.UTF8.GetBytes(password), salt, iterations, keyLength);
    }
}
