// Bharat Cinema OS · E4.D4 — Tier-D filler placement receipt signer.
//
// Pure-static. Accepts a parallel panel/image array, verifies
// every signed image, checks panel↔image hash binding, sequential
// indices, positive durations and non-empty roles. Refusals are
// Ns-stamped.

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Tiers.D.V1.Image;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Tiers.D.V1.Filler;

public static class TierDFillerPlacementReceiptSigner
{
    public const string Ns = "cinema.tier.d.real.filler";

    public static TierDFillerPlacementReceipt Assemble(
        string shotId,
        ImmutableArray<TierDFillerPanel> panels,
        ImmutableArray<TierDImageReceipt> signedImages,
        BigInteger eExp,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(shotId);

        if (panels.IsDefault) throw new InvalidOperationException(Reason("panels-default"));
        if (panels.Length == 0) throw new InvalidOperationException(Reason("panels-empty"));
        if (signedImages.IsDefault) throw new InvalidOperationException(Reason("images-default"));
        if (signedImages.Length == 0) throw new InvalidOperationException(Reason("images-empty"));
        if (panels.Length != signedImages.Length)
            throw new InvalidOperationException(Reason("length-mismatch"));

        for (int i = 0; i < panels.Length; i++)
        {
            var p = panels[i];
            var img = signedImages[i];
            if (!TierDImageReceiptSigner.Verify(img, eExp, n))
                throw new InvalidOperationException(Reason("image-unsigned"));
            if (!string.Equals(p.ImageReceiptHashBlake2b, img.ReceiptHashBlake2b, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(Reason("panel-image-hash-mismatch"));
            if (p.Index != i)
                throw new InvalidOperationException(Reason("panel-index-non-sequential"));
            if (p.DurationMicroSec <= 0)
                throw new InvalidOperationException(Reason("duration-non-positive"));
            if (string.IsNullOrEmpty(p.RoleTag))
                throw new InvalidOperationException(Reason("role-empty"));
        }

        return new TierDFillerPlacementReceipt(
            Schema: TierDFillerPlacementReceipt.SchemaTag,
            ShotId: shotId,
            Panels: panels,
            ReceiptHashBlake2b: "",
            SignatureHex: "");
    }

    public static byte[] CanonicalJson(TierDFillerPlacementReceipt receipt)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        var stripped = receipt with { ReceiptHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            NumberHandling = JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var writer = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false, SkipValidation = false }))
        {
            JsonSerializer.Serialize(writer, stripped, opts);
        }
        return ms.ToArray();
    }

    public static TierDFillerPlacementReceipt Sign(TierDFillerPlacementReceipt receipt, BigInteger d, BigInteger e, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        var bytes = CanonicalJson(receipt);
        var hash = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        string sigHex = sig.ToString("X", CultureInfo.InvariantCulture);
        return receipt with { ReceiptHashBlake2b = hashHex, SignatureHex = sigHex };
    }

    public static bool Verify(TierDFillerPlacementReceipt receipt, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        if (receipt.Panels.IsDefault) return false;
        if (string.IsNullOrEmpty(receipt.ReceiptHashBlake2b)) return false;
        if (string.IsNullOrEmpty(receipt.SignatureHex)) return false;
        var bytes = CanonicalJson(receipt);
        var hash = Blake2bHash.Hash(bytes, 32);
        string hashHex = Convert.ToHexString(hash.Digest);
        if (!string.Equals(hashHex, receipt.ReceiptHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + receipt.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        var recovered = BigInteger.ModPow(sig, eExp, n);
        return recovered == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
