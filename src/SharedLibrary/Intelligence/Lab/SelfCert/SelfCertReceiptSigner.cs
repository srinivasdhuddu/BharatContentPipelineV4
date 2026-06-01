// Bharat Cinema OS · Stage-1 Development · E0.5.S1 — Self-Cert
// receipt canonical serializer + signer + verifier. Mirrors
// SharedLibrary.Slideshow.RecipeSigner so that one verifier code
// path is shared across the product.
//
// Charter rules honoured:
//   #4 determinism: canonical JSON is byte-equal across runs
//      (PropertyNamingPolicy=null, no whitespace, invariant culture).
//   #5 reason-trace: every helper exposes a Ns that's echoed in
//      verdict strings.
//   #7 pure static, no instance state.
//   #9 signed artefacts: Blake2b-256 of canonical bytes → textbook
//      RSA primitive (RsaModularSign) → SignatureHex. Test triple
//      D=2753, E=17, N=3233.
//   #12 honest scope: textbook RSA is identical to the kernel's
//                     Innovation-Lock primitive — it is studied-RSA,
//                     not production PKCS#1; that choice is shared
//                     across every signed artefact in the system.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Lab.SelfCert;

public static class SelfCertReceiptSigner
{
    private const string Ns = "cinema.dev.selfcert.receipt";

    /// <summary>
    /// Canonical JSON bytes of a receipt with ContentHashBlake2b +
    /// SignatureHex stripped to empty. Deterministic across runs,
    /// OSes, and cultures.
    /// </summary>
    public static byte[] CanonicalJson(SelfCertReceipt receipt)
    {
        var stripped = receipt with { ContentHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            // Skipped / Frozen axes carry NaN scores by design
            // (S4 narrative + S2 face-presence skipped path). Allow
            // named-literal serialization so the canonical bytes are
            // stable across runs without the signer rejecting a
            // legitimate receipt.
            NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals,
        };
        using var ms = new MemoryStream();
        using (var writer = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false, SkipValidation = false }))
        {
            JsonSerializer.Serialize(writer, stripped, opts);
        }
        return ms.ToArray();
    }

    /// <summary>
    /// Sign a receipt: Blake2b-256 over CanonicalJson, then textbook
    /// RSA over the digest. Returns a new receipt with hash + sig
    /// populated.
    /// </summary>
    public static SelfCertReceipt Sign(SelfCertReceipt receipt, BigInteger d, BigInteger e, BigInteger n)
    {
        byte[] bytes = CanonicalJson(receipt);
        var hash = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);

        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        string sigHex = sig.ToString("X", CultureInfo.InvariantCulture);

        return receipt with { ContentHashBlake2b = hashHex, SignatureHex = sigHex };
    }

    /// <summary>
    /// Verify a signed receipt: recompute Blake2b-256 over canonical
    /// bytes, compare to stored hash, then verify textbook RSA.
    /// </summary>
    public static bool Verify(SelfCertReceipt receipt, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrEmpty(receipt.ContentHashBlake2b)) return false;
        if (string.IsNullOrEmpty(receipt.SignatureHex)) return false;

        byte[] bytes = CanonicalJson(receipt);
        var hash = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);
        if (!string.Equals(hashHex, receipt.ContentHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;

        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + receipt.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        var recovered = BigInteger.ModPow(sig, eExp, n);
        return recovered == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
