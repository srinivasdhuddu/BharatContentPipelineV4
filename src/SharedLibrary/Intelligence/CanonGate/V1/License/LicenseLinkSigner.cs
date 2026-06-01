// Bharat Cinema OS · E20.G2 — License link signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.CanonGate.V1.License;

public static class LicenseLinkSigner
{
    public const string Ns = "cinema.gate.canon.license";

    public static LicenseLink Assemble(
        string assetId,
        string issuerTag,
        string parentLicenseHashBlake2b,
        string licenseHashBlake2b)
    {
        if (string.IsNullOrWhiteSpace(assetId)) throw new InvalidOperationException(Reason("asset-id-empty"));
        if (string.IsNullOrWhiteSpace(issuerTag)) throw new InvalidOperationException(Reason("issuer-empty"));
        if (string.IsNullOrWhiteSpace(licenseHashBlake2b)) throw new InvalidOperationException(Reason("license-hash-empty"));
        return new LicenseLink(
            Schema: LicenseLink.SchemaTag,
            AssetId: assetId,
            IssuerTag: issuerTag,
            ParentLicenseHashBlake2b: parentLicenseHashBlake2b ?? "",
            LicenseHashBlake2b: licenseHashBlake2b,
            LinkHashBlake2b: "",
            SignatureHex: "");
    }

    public static byte[] CanonicalJson(LicenseLink l)
    {
        ArgumentNullException.ThrowIfNull(l);
        var stripped = l with { LinkHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            NumberHandling = JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    public static LicenseLink Sign(LicenseLink l, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(l);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return l with
        {
            LinkHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(LicenseLink l, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(l);
        if (string.IsNullOrEmpty(l.LinkHashBlake2b)) return false;
        if (string.IsNullOrEmpty(l.SignatureHex)) return false;
        var bytes = CanonicalJson(l);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), l.LinkHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + l.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
