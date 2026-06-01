// Bharat Cinema OS - ProceduralAssetEngine - AssetRequest signer.
// Canonical JSON -> Blake2b-256 -> textbook RSA. Charter fixture
// triple (D=2753, E=17, N=3233). Reason-trace Ns = rcos.pae.request.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Pae.V1;

public static class AssetRequestSigner
{
    public const string Ns = "rcos.pae.request";

    public static AssetRequest Assemble(
        string jobId,
        ArchetypeKind archetype,
        string role,
        string nativityCode,
        string styleHash,
        long seed,
        string utcIso)
    {
        if (string.IsNullOrWhiteSpace(jobId)) throw new InvalidOperationException(Reason("job-id-empty"));
        if (!Enum.IsDefined(archetype)) throw new InvalidOperationException(Reason("archetype-undefined"));
        if (string.IsNullOrWhiteSpace(role)) throw new InvalidOperationException(Reason("role-empty"));
        if (string.IsNullOrWhiteSpace(nativityCode)) throw new InvalidOperationException(Reason("nativity-code-empty"));
        if (string.IsNullOrWhiteSpace(styleHash)) throw new InvalidOperationException(Reason("style-hash-empty"));
        if (string.IsNullOrWhiteSpace(utcIso)) throw new InvalidOperationException(Reason("utc-empty"));

        return new AssetRequest(
            JobId: jobId,
            Archetype: archetype,
            Role: role,
            NativityCode: nativityCode,
            StyleHash: styleHash,
            Seed: seed,
            UtcIso: utcIso,
            RequestHashBlake2b: "",
            SignatureHex: "");
    }

    private static byte[] CanonicalJson(AssetRequest r)
    {
        var stripped = r with { RequestHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            NumberHandling = JsonNumberHandling.Strict,
            Converters = { new JsonStringEnumConverter() },
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    public static AssetRequest Sign(AssetRequest r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            RequestHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(AssetRequest r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.RequestHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.RequestHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
