using System;
using System.Collections.Generic;
using System.Globalization;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record ReedSolomonEncoded(byte[] Codeword, int K, int N, string Reason);

public sealed record ReedSolomonDecoded(
    byte[] Message,
    int ErrorsCorrected,
    bool DecodeSuccess,
    string Reason);

/// <summary>Reed-Solomon (n,k) systematic encoder/decoder over GF(2^8) with
/// primitive polynomial 0x11D and generator alpha = 2.
/// Encoding: codeword = m(x)*x^{nsym} mod g(x), g(x) = product_{i=0..nsym-1}(x - alpha^i).
/// Decoding: syndromes S_i = r(alpha^i); Berlekamp-Massey for error locator
/// Lambda(x); Chien search for roots; error evaluator Omega(x) = S(x) Lambda(x)
/// mod x^{nsym}; Forney formula yields error magnitudes via product-form
/// derivative Lambda'(X_i^{-1}) = product_{j != i} (1 - X_j X_i^{-1}).
/// Corrects up to t = nsym/2 byte errors.</summary>
public static class ReedSolomonGf256
{
    private const string Ns = "VL.cog.rs256";
    private const int Primitive = 0x11D;

    private static readonly byte[] Exp = new byte[512];
    private static readonly byte[] Log = new byte[256];

    static ReedSolomonGf256()
    {
        int x = 1;
        for (int i = 0; i < 255; i++)
        {
            Exp[i] = (byte)x;
            Log[x] = (byte)i;
            x <<= 1;
            if ((x & 0x100) != 0) x ^= Primitive;
        }
        for (int i = 255; i < 512; i++) Exp[i] = Exp[i - 255];
    }

    private static byte GfMul(byte a, byte b)
    {
        if (a == 0 || b == 0) return 0;
        return Exp[Log[a] + Log[b]];
    }

    private static byte GfDiv(byte a, byte b)
    {
        if (b == 0) throw new DivideByZeroException();
        if (a == 0) return 0;
        int diff = Log[a] - Log[b];
        if (diff < 0) diff += 255;
        return Exp[diff];
    }

    private static byte GfPow(byte a, int n)
    {
        if (a == 0) return 0;
        int e = (Log[a] * n) % 255;
        if (e < 0) e += 255;
        return Exp[e];
    }

    private static byte GfInverse(byte a) => Exp[255 - Log[a]];

    // Polynomial conventions: index 0 holds the highest-degree coefficient.
    private static byte[] PolyScale(byte[] p, byte x)
    {
        var r = new byte[p.Length];
        for (int i = 0; i < p.Length; i++) r[i] = GfMul(p[i], x);
        return r;
    }

    private static byte[] PolyAdd(byte[] p, byte[] q)
    {
        int len = Math.Max(p.Length, q.Length);
        var r = new byte[len];
        for (int i = 0; i < p.Length; i++) r[len - p.Length + i] ^= p[i];
        for (int i = 0; i < q.Length; i++) r[len - q.Length + i] ^= q[i];
        return r;
    }

    private static byte[] PolyMul(byte[] p, byte[] q)
    {
        var r = new byte[p.Length + q.Length - 1];
        for (int i = 0; i < p.Length; i++)
        {
            if (p[i] == 0) continue;
            for (int j = 0; j < q.Length; j++)
                r[i + j] ^= GfMul(p[i], q[j]);
        }
        return r;
    }

    private static byte PolyEval(byte[] p, byte x)
    {
        byte y = p[0];
        for (int i = 1; i < p.Length; i++) y = (byte)(GfMul(y, x) ^ p[i]);
        return y;
    }

    private static byte[] Generator(int nsym)
    {
        byte[] g = { 1 };
        for (int i = 0; i < nsym; i++)
            g = PolyMul(g, new byte[] { 1, Exp[i] });
        return g;
    }

    public static ReedSolomonEncoded Encode(byte[] message, int nsym)
    {
        if (message is null) throw new ArgumentNullException(nameof(message));
        if (nsym <= 0) throw new ArgumentOutOfRangeException(nameof(nsym));
        if (message.Length + nsym > 255)
            throw new ArgumentException("n must be <= 255", nameof(message));

        var g = Generator(nsym);
        var buf = new byte[message.Length + nsym];
        Array.Copy(message, buf, message.Length);
        for (int i = 0; i < message.Length; i++)
        {
            byte coef = buf[i];
            if (coef == 0) continue;
            for (int j = 1; j < g.Length; j++)
                buf[i + j] ^= GfMul(g[j], coef);
            buf[i] = coef;
        }
        var codeword = new byte[message.Length + nsym];
        Array.Copy(message, codeword, message.Length);
        Array.Copy(buf, message.Length, codeword, message.Length, nsym);

        string reason = string.Format(CultureInfo.InvariantCulture,
            "{0} encode k={1}, n={2}, nsym={3}",
            Ns, message.Length, codeword.Length, nsym);
        return new ReedSolomonEncoded(codeword, message.Length, codeword.Length, reason);
    }

    public static ReedSolomonDecoded Decode(byte[] codeword, int nsym)
    {
        if (codeword is null) throw new ArgumentNullException(nameof(codeword));
        if (nsym <= 0) throw new ArgumentOutOfRangeException(nameof(nsym));
        if (codeword.Length <= nsym)
            throw new ArgumentException("codeword too short", nameof(codeword));

        int n = codeword.Length;
        int k = n - nsym;
        var r = (byte[])codeword.Clone();

        // Syndromes (high-to-low convention; PolyEval treats r as a polynomial
        // with r[0] as the highest-degree coefficient). synd[0] = 0 sentinel
        // matches Wikiversity reference layout for BM indexing.
        var synd = new byte[nsym + 1];
        bool zero = true;
        for (int i = 0; i < nsym; i++)
        {
            byte v = PolyEval(r, Exp[i]);
            synd[i + 1] = v;
            if (v != 0) zero = false;
        }
        if (zero)
        {
            var msg0 = new byte[k];
            Array.Copy(r, msg0, k);
            return new ReedSolomonDecoded(msg0, 0, true,
                $"{Ns} decode: syndrome zero, no errors");
        }

        // Berlekamp-Massey for error locator polynomial Lambda(x).
        byte[] errLoc = { 1 };
        byte[] oldLoc = { 1 };
        for (int i = 0; i < nsym; i++)
        {
            int K = i + 1; // synd_shift = 1 (synd has leading 0 sentinel)
            byte delta = synd[K];
            for (int j = 1; j < errLoc.Length; j++)
                delta ^= GfMul(errLoc[errLoc.Length - 1 - j], synd[K - j]);
            // old_loc = old_loc + [0]   (shift left, increase degree by one)
            var oldLocShift = new byte[oldLoc.Length + 1];
            Array.Copy(oldLoc, oldLocShift, oldLoc.Length);
            oldLoc = oldLocShift;
            if (delta != 0)
            {
                if (oldLoc.Length > errLoc.Length)
                {
                    var newLoc = PolyScale(oldLoc, delta);
                    oldLoc = PolyScale(errLoc, GfInverse(delta));
                    errLoc = newLoc;
                }
                errLoc = PolyAdd(errLoc, PolyScale(oldLoc, delta));
            }
        }
        int leading = 0;
        while (leading < errLoc.Length && errLoc[leading] == 0) leading++;
        if (leading > 0)
        {
            var t = new byte[errLoc.Length - leading];
            Array.Copy(errLoc, leading, t, 0, t.Length);
            errLoc = t;
        }
        int errs = errLoc.Length - 1;
        if (errs * 2 > nsym || errs == 0)
            return new ReedSolomonDecoded(Array.Empty<byte>(), 0, false,
                $"{Ns} decode: too many errors (errs={errs}, nsym={nsym})");

        // Chien search: for each codeword index j (high-to-low), the locator
        // value is X_j = alpha^{n-1-j}, so Lambda has a root at X_j^{-1} =
        // alpha^{-(n-1-j)}. We evaluate Lambda at that point — this convention
        // works for arbitrary n (including shortened codes with n < 255).
        var errPos = new List<int>();
        for (int j = 0; j < n; j++)
        {
            int exp = ((255 - (n - 1 - j)) % 255 + 255) % 255;
            if (PolyEval(errLoc, Exp[exp]) == 0)
                errPos.Add(j);
        }
        if (errPos.Count != errs)
            return new ReedSolomonDecoded(Array.Empty<byte>(), 0, false,
                $"{Ns} decode: roots {errPos.Count} != errs {errs}");

        // Error evaluator Omega(x) = (S_rev(x) * Lambda(x)) mod x^{errs+1}, where
        // S_rev is the FULL reversal of synd including the leading zero (length
        // nsym+1) — matching Wikiversity's `synd[::-1]`. Truncation keeps the
        // trailing (errs+1) coefficients of the high-to-low product.
        var sRev = new byte[nsym + 1];
        for (int i = 0; i <= nsym; i++) sRev[i] = synd[nsym - i];
        var product = PolyMul(sRev, errLoc);
        int keep = errs + 1;
        var omega = product.Length <= keep ? product : product[^keep..];

        // Forney: for each error position p_i with X_i = alpha^{n-1-p_i},
        //   y = X_i * Omega(X_i^{-1})
        //   denom = product_{j != i} (1 + X_j * X_i^{-1})    (-1 == 1 in GF(2^m))
        //   magnitude = y / denom; correct r[p_i] ^= magnitude.
        var X = new byte[errs];
        for (int i = 0; i < errs; i++) X[i] = GfPow(2, n - 1 - errPos[i]);

        for (int i = 0; i < errs; i++)
        {
            byte Xi = X[i];
            byte XiInv = GfInverse(Xi);
            byte y = PolyEval(omega, XiInv);
            y = GfMul(Xi, y);

            byte denom = 1;
            for (int j = 0; j < errs; j++)
            {
                if (j == i) continue;
                byte term = (byte)(1 ^ GfMul(X[j], XiInv));
                denom = GfMul(denom, term);
            }
            if (denom == 0)
                return new ReedSolomonDecoded(Array.Empty<byte>(), 0, false,
                    $"{Ns} decode: Forney denominator zero");
            byte mag = GfDiv(y, denom);
            r[errPos[i]] ^= mag;
        }

        // Re-verify syndromes.
        for (int i = 0; i < nsym; i++)
            if (PolyEval(r, Exp[i]) != 0)
                return new ReedSolomonDecoded(Array.Empty<byte>(), 0, false,
                    $"{Ns} decode: residual syndrome non-zero");

        var msg = new byte[k];
        Array.Copy(r, msg, k);
        return new ReedSolomonDecoded(msg, errs, true,
            $"{Ns} decode: corrected {errs} byte error(s)");
    }
}
