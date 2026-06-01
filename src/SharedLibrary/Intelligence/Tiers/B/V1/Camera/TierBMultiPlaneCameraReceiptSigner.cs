// Bharat Cinema OS Â· E2.B4 â€” Tier B multi-plane camera receipt signer.
//
// Pure-static. Chains the camera receipt to a signed Tier B depth
// receipt. Refuses every malformed plane/keyframe input. Microunits
// (long) keep canonical JSON determinism without floating point.

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Tiers.B.V1.Depth;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Tiers.B.V1.Camera;

public static class TierBMultiPlaneCameraReceiptSigner
{
    public const string Ns = "cinema.tier.b.real.camera";

    public static TierBMultiPlaneCameraReceipt Assemble(
        TierBDepthReceipt signedDepthReceipt,
        string shotId,
        ImmutableArray<TierBPlane> planes,
        ImmutableArray<TierBCameraKeyframe> keyframes,
        BigInteger eExp,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(signedDepthReceipt);
        ArgumentNullException.ThrowIfNull(shotId);

        if (!TierBDepthReceiptSigner.Verify(signedDepthReceipt, eExp, n))
            throw new InvalidOperationException(Reason("depth-receipt-unsigned"));

        if (planes.IsDefault) throw new InvalidOperationException(Reason("planes-default"));
        if (planes.Length == 0) throw new InvalidOperationException(Reason("planes-empty"));
        for (int i = 0; i < planes.Length; i++)
        {
            var p = planes[i];
            if (p.Index != i) throw new InvalidOperationException(Reason("plane-index-non-sequential"));
            if (p.DepthMin < 0 || p.DepthMax > 65535 || p.DepthMin > p.DepthMax)
                throw new InvalidOperationException(Reason("plane-depth-range-invalid"));
        }

        if (keyframes.IsDefault) throw new InvalidOperationException(Reason("keyframes-default"));
        if (keyframes.Length == 0) throw new InvalidOperationException(Reason("keyframes-empty"));
        for (int i = 1; i < keyframes.Length; i++)
        {
            if (keyframes[i].TMsec <= keyframes[i - 1].TMsec)
                throw new InvalidOperationException(Reason("keyframe-time-non-monotonic"));
        }

        return new TierBMultiPlaneCameraReceipt(
            Schema: TierBMultiPlaneCameraReceipt.SchemaTag,
            ShotId: shotId,
            DepthReceiptHashBlake2b: signedDepthReceipt.ReceiptHashBlake2b,
            Planes: planes,
            Keyframes: keyframes,
            ReceiptHashBlake2b: "",
            SignatureHex: "");
    }

    public static byte[] CanonicalJson(TierBMultiPlaneCameraReceipt receipt)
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

    public static TierBMultiPlaneCameraReceipt Sign(TierBMultiPlaneCameraReceipt receipt, BigInteger d, BigInteger e, BigInteger n)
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

    public static bool Verify(TierBMultiPlaneCameraReceipt receipt, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        if (string.IsNullOrEmpty(receipt.ReceiptHashBlake2b)) return false;
        if (string.IsNullOrEmpty(receipt.SignatureHex)) return false;
        if (receipt.Planes.IsDefault) return false;
        if (receipt.Keyframes.IsDefault) return false;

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
