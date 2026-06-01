// Bharat Cinema OS · Master Plan Row 4 (POC 30-second real render) · Stage-1 signer.
//
// Pure-static deterministic signer for Poc30sReceipt. Canonical JSON
// (hash + signature stripped) -> Blake2b-256 -> textbook RSA NES.
// Mirrors CharacterRegistrySigner / PilotFenceManifestSigner.
//
// Pilot-AGNOSTIC. No pilot product literal anywhere.
//
// Reason-trace Ns = "cinema.poc30s.receipt".

namespace SharedLibrary.Intelligence.Poc30s.V1;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

public static class Poc30sReceiptSigner
{
    public const string Ns             = "cinema.poc30s.receipt";
    public const string ReceiptVersion = "v1.0.0";

    public static string Reason(string detail) => $"{Ns}|{detail}";

    public static Poc30sReceipt Sign(Poc30sReceipt r, BigInteger d, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        ValidateInvariants(r);
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            ReceiptHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex       = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(Poc30sReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.ReceiptHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex))       return false;
        try { ValidateInvariants(r); } catch { return false; }
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ReceiptHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static void ValidateInvariants(Poc30sReceipt r)
    {
        if (string.IsNullOrWhiteSpace(r.PocId))                       throw new InvalidOperationException(Reason("poc-id-empty"));
        if (string.IsNullOrWhiteSpace(r.PerformancePlanHashBlake2b))  throw new InvalidOperationException(Reason("performance-plan-hash-empty"));
        if (string.IsNullOrWhiteSpace(r.FrameBundleHashBlake2b))      throw new InvalidOperationException(Reason("frame-bundle-hash-empty"));
        if (string.IsNullOrWhiteSpace(r.FinalMp4HashBlake2b))         throw new InvalidOperationException(Reason("final-mp4-hash-empty"));
        if (r.DurationSeconds < 30)                                   throw new InvalidOperationException(Reason("duration-below-floor"));
        if (r.FrameCount < r.DurationSeconds * r.Fps)                 throw new InvalidOperationException(Reason("frame-count-below-floor"));
        if (r.Width  < 1280)                                          throw new InvalidOperationException(Reason("width-below-floor"));
        if (r.Height < 720)                                           throw new InvalidOperationException(Reason("height-below-floor"));
        if (r.Fps    < 24)                                            throw new InvalidOperationException(Reason("fps-below-floor"));
        var allowed = new HashSet<string>(StringComparer.Ordinal)
        {
            Poc30sReceipt.VerdictPending,
            Poc30sReceipt.VerdictAccepted,
            Poc30sReceipt.VerdictNotAccepted,
        };
        if (!allowed.Contains(r.BrotherVerdict))
            throw new InvalidOperationException(Reason("brother-verdict-invalid:" + r.BrotherVerdict));
        if (r.BrotherVerdict == Poc30sReceipt.VerdictNotAccepted
            && string.IsNullOrWhiteSpace(r.BrotherVerdictReason))
            throw new InvalidOperationException(Reason("brother-verdict-reason-required-when-not-accepted"));
    }

    public static byte[] CanonicalJson(Poc30sReceipt r)
    {
        var stripped = r with
        {
            ReceiptHashBlake2b = string.Empty,
            SignatureHex       = string.Empty,
        };
        var opts = new JsonSerializerOptions
        {
            WriteIndented        = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy  = null,
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }
}
