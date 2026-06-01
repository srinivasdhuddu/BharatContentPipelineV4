// Bharat Cinema OS · E20.G2 — License chain signer.

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.CanonGate.V1.License;

public static class LicenseChainSigner
{
    public const string Ns = "cinema.gate.canon.licensechain";

    public static LicenseChain Assemble(string assetId, ImmutableArray<LicenseLink> links, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrWhiteSpace(assetId)) throw new InvalidOperationException(Reason("asset-id-empty"));
        if (links.IsDefault) throw new InvalidOperationException(Reason("links-default"));
        if (links.Length == 0) throw new InvalidOperationException(Reason("links-empty"));
        for (var i = 0; i < links.Length; i++)
        {
            var l = links[i];
            if (!LicenseLinkSigner.Verify(l, eExp, n))
                throw new InvalidOperationException(Reason("link-unsigned"));
            if (!string.Equals(l.AssetId, assetId, StringComparison.Ordinal))
                throw new InvalidOperationException(Reason("asset-id-mismatch"));
            if (i == 0)
            {
                if (!string.IsNullOrEmpty(l.ParentLicenseHashBlake2b))
                    throw new InvalidOperationException(Reason("genesis-parent-not-empty"));
            }
            else
            {
                if (!string.Equals(l.ParentLicenseHashBlake2b, links[i - 1].LicenseHashBlake2b, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException(Reason("chain-broken"));
            }
        }
        return new LicenseChain(
            Schema: LicenseChain.SchemaTag,
            AssetId: assetId,
            Links: links,
            ChainHashBlake2b: "",
            SignatureHex: "");
    }

    public static byte[] CanonicalJson(LicenseChain c)
    {
        ArgumentNullException.ThrowIfNull(c);
        var stripped = c with { ChainHashBlake2b = "", SignatureHex = "" };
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

    public static LicenseChain Sign(LicenseChain c, BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(c);
        var bytes = CanonicalJson(c);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return c with
        {
            ChainHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(LicenseChain c, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(c);
        if (string.IsNullOrEmpty(c.ChainHashBlake2b)) return false;
        if (string.IsNullOrEmpty(c.SignatureHex)) return false;
        if (c.Links.IsDefault) return false;
        var bytes = CanonicalJson(c);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), c.ChainHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + c.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
