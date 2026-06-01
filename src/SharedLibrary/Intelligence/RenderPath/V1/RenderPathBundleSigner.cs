// RCOS-L8.5 — RealtimeRenderPathBundle signer.
//
// PascalCase canonical JSON, Blake2b-256, textbook RSA charter triple.
// Refuses bundles that fail the realtime acceptance gate, miss the
// hero key/fill/rim trio, or carry an empty script hash.

using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Slideshow;

namespace SharedLibrary.Intelligence.RenderPath.V1;

public static class RenderPathBundleSigner
{
    public const string Ns = "cinema.rcos.renderpath";

    private static JsonSerializerOptions Opts() => new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = null,
        DictionaryKeyPolicy = null,
        NumberHandling = JsonNumberHandling.Strict,
        Converters = { new JsonStringEnumConverter() },
    };

    private static byte[] CanonicalJson(RealtimeRenderPathBundle r)
    {
        var stripped = r with { PathHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
            JsonSerializer.Serialize(w, stripped, Opts());
        return ms.ToArray();
    }

    public static RealtimeRenderPathBundle Sign(RealtimeRenderPathBundle r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (r is null) throw new ArgumentNullException(nameof(r));
        if (!string.Equals(r.Schema, RealtimeRenderPathBundle.SchemaTag, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("schema-mismatch"));
        if (!r.RealtimeAccepted)
            throw new InvalidOperationException(Reason("realtime-not-accepted"));
        if (!r.Budget.MeetsRealtime)
            throw new InvalidOperationException(Reason($"budget-exceeded:warm={r.Budget.WarmCacheFrameMillis}|target={r.Budget.TargetFrameMillis}"));
        if (r.Lights.IsDefault || r.Lights.Length == 0)
            throw new InvalidOperationException(Reason("lights-empty"));
        if (!r.Lights.Any(l => l.Role == HeroLightRole.Key))
            throw new InvalidOperationException(Reason("hero-key-missing"));
        if (!r.Lights.Any(l => l.Role == HeroLightRole.Fill))
            throw new InvalidOperationException(Reason("hero-fill-missing"));
        if (!r.Lights.Any(l => l.Role == HeroLightRole.Rim))
            throw new InvalidOperationException(Reason("hero-rim-missing"));
        if (string.IsNullOrWhiteSpace(r.RenderScriptHashBlake2b))
            throw new InvalidOperationException(Reason("script-hash-empty"));
        if (string.IsNullOrWhiteSpace(r.EnginePinVersion))
            throw new InvalidOperationException(Reason("engine-pin-empty"));

        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        var msg = new BigInteger(hash.Digest, true, true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            PathHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(RealtimeRenderPathBundle r, BigInteger eExp, BigInteger n)
    {
        if (r is null) return false;
        if (!string.Equals(r.Schema, RealtimeRenderPathBundle.SchemaTag, StringComparison.Ordinal)) return false;
        if (!r.RealtimeAccepted) return false;
        if (r.Budget is null || !r.Budget.MeetsRealtime) return false;
        if (r.Lights.IsDefault || r.Lights.Length == 0) return false;
        if (!r.Lights.Any(l => l.Role == HeroLightRole.Key)) return false;
        if (!r.Lights.Any(l => l.Role == HeroLightRole.Fill)) return false;
        if (!r.Lights.Any(l => l.Role == HeroLightRole.Rim)) return false;
        if (string.IsNullOrWhiteSpace(r.RenderScriptHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.PathHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;

        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.PathHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, true, true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
