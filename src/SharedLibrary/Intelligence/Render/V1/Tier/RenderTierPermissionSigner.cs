// Bharat Cinema OS · N1 sub-step N1.3 · RenderTierPermission signer.
//
// Pure-static NES signer mirroring CounterfactualRenderReceiptSigner
// + UpcPerformancePlanSigner. Ns "cinema.render.tier". Charter RSA
// triple D=2753, E=17, N=3233 for fixtures. Canonical JSON →
// Blake2b-256 → textbook RSA. PermissionHash + SignatureHex emptied
// before canonical hash.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Render.V1.Tier;

public static class RenderTierPermissionSigner
{
    public const string Ns = "cinema.render.tier";

    public static RenderTierPermission Assemble(
        string tier,
        string triggerPhrase,
        string unlockedAtUtcIso,
        string filmId)
    {
        if (string.IsNullOrWhiteSpace(tier))
            throw new InvalidOperationException(Reason("tier-empty"));
        if (!RenderTier.IsKnown(tier))
            throw new InvalidOperationException(Reason("tier-unknown"));
        if (!RenderTier.RequiresPermission(tier))
            throw new InvalidOperationException(Reason("tier-needs-no-permission"));
        if (string.IsNullOrWhiteSpace(filmId))
            throw new InvalidOperationException(Reason("film-id-empty"));
        if (string.IsNullOrWhiteSpace(triggerPhrase))
            throw new InvalidOperationException(Reason("trigger-phrase-empty"));
        if (string.IsNullOrWhiteSpace(unlockedAtUtcIso))
            throw new InvalidOperationException(Reason("unlocked-at-utc-empty"));

        // Verbatim-discipline: trigger phrase must exactly match the
        // brother-locked canonical phrase for the (tier, filmId)
        // tuple. No paraphrase. No case-fold.
        var expected = RenderTierGate.ExpectedTriggerPhrase(tier, filmId);
        if (!string.Equals(triggerPhrase, expected, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("trigger-phrase-mismatch"));

        return new RenderTierPermission(
            Schema:                RenderTierPermission.SchemaTag,
            Tier:                  tier,
            TriggerPhrase:         triggerPhrase,
            UnlockedAtUtcIso:      unlockedAtUtcIso,
            FilmId:                filmId,
            PermissionHashBlake2b: "",
            SignatureHex:          "");
    }

    private static byte[] CanonicalJson(RenderTierPermission r)
    {
        var stripped = r with { PermissionHashBlake2b = "", SignatureHex = "" };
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

    public static RenderTierPermission Sign(RenderTierPermission r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            PermissionHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex          = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(RenderTierPermission r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.PermissionHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex))          return false;
        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.PermissionHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
