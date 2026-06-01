// Bharat Cinema OS · N4 sub-step N4.1 · CulturalFidelityLicenseSigner.
//
// NES pattern. Ns "cinema.nativity.license". Charter triple
// D=2753, E=17, N=3233 for fixtures. Canonical JSON → Blake2b-256
// → textbook RSA. LicenseHash + SignatureHex emptied before
// canonical hash.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Nativity.V1.Budget;

public static class CulturalFidelityLicenseSigner
{
    public const string Ns = "cinema.nativity.license";

    public const int MinFidelityBp = 0;
    public const int MaxFidelityBp = 10000;

    public static CulturalFidelityLicense Assemble(string nativityLaneTag, int licensedFidelityBp)
    {
        if (string.IsNullOrWhiteSpace(nativityLaneTag))
            throw new InvalidOperationException(Reason("nativity-lane-empty"));
        if (!NativityLaneExtensions.TryParse(nativityLaneTag, out _))
            throw new InvalidOperationException(Reason("nativity-lane-unknown:" + nativityLaneTag));
        if (licensedFidelityBp < MinFidelityBp || licensedFidelityBp > MaxFidelityBp)
            throw new InvalidOperationException(Reason("licensed-fidelity-out-of-range"));

        return new CulturalFidelityLicense(
            Schema:             CulturalFidelityLicense.SchemaTag,
            NativityLaneTag:    nativityLaneTag,
            LicensedFidelityBp: licensedFidelityBp,
            LicenseHashBlake2b: "",
            SignatureHex:       "");
    }

    private static byte[] CanonicalJson(CulturalFidelityLicense r)
    {
        var stripped = r with { LicenseHashBlake2b = "", SignatureHex = "" };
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

    public static CulturalFidelityLicense Sign(CulturalFidelityLicense r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            LicenseHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex       = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(CulturalFidelityLicense r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.LicenseHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex))       return false;
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.LicenseHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
