// Bharat Cinema OS · E5.H4 — Tier-E rig receipt signer.
//
// Pure-static. Chains the rig receipt to a signed Tier-E scene
// request and an HDRI environment. HDRI mandatory for Cycles.

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Tiers.E.V1.Scene;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Tiers.E.V1.Rig;

public static class TierERigReceiptSigner
{
    public const string Ns = "cinema.tier.e.real.rig";

    public static TierERigReceipt Assemble(
        TierESceneRequest signedSceneRequest,
        string shotId,
        ImmutableArray<TierELight> lights,
        TierECameraRig camera,
        TierEHdriEnv hdri,
        BigInteger eExp,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(signedSceneRequest);
        ArgumentNullException.ThrowIfNull(shotId);
        ArgumentNullException.ThrowIfNull(camera);
        ArgumentNullException.ThrowIfNull(hdri);

        if (!TierESceneRequestSigner.Verify(signedSceneRequest, eExp, n))
            throw new InvalidOperationException(Reason("scene-request-unsigned"));

        if (lights.IsDefault) throw new InvalidOperationException(Reason("lights-default"));
        if (lights.Length == 0) throw new InvalidOperationException(Reason("lights-empty"));
        for (int i = 0; i < lights.Length; i++)
        {
            var l = lights[i];
            if (l.Index != i) throw new InvalidOperationException(Reason("light-index-non-sequential"));
            if (l.ColorR < 0 || l.ColorR > 65535
                || l.ColorG < 0 || l.ColorG > 65535
                || l.ColorB < 0 || l.ColorB > 65535)
                throw new InvalidOperationException(Reason("light-color-out-of-range"));
            if (l.IntensityMicro < 0)
                throw new InvalidOperationException(Reason("light-intensity-negative"));
        }

        if (camera.FovDegMicro <= 0)
            throw new InvalidOperationException(Reason("camera-fov-non-positive"));

        if (string.IsNullOrEmpty(hdri.HdriTag))
            throw new InvalidOperationException(Reason("hdri-tag-empty"));

        return new TierERigReceipt(
            Schema: TierERigReceipt.SchemaTag,
            SceneRequestHashBlake2b: signedSceneRequest.RequestHashBlake2b,
            ShotId: shotId,
            Lights: lights,
            Camera: camera,
            Hdri: hdri,
            ReceiptHashBlake2b: "",
            SignatureHex: "");
    }

    public static byte[] CanonicalJson(TierERigReceipt receipt)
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

    public static TierERigReceipt Sign(TierERigReceipt receipt, BigInteger d, BigInteger e, BigInteger n)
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

    public static bool Verify(TierERigReceipt receipt, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        if (string.IsNullOrEmpty(receipt.ReceiptHashBlake2b)) return false;
        if (string.IsNullOrEmpty(receipt.SignatureHex)) return false;
        if (receipt.Lights.IsDefault) return false;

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
