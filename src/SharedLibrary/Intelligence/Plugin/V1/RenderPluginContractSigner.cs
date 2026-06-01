// Bharat Cinema OS · E26 — plugin manifest + contract signers.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Plugin.V1;

public static class RenderPluginManifestSigner
{
    public const string Ns = "cinema.plugin.manifest";

    public static RenderPluginManifest Assemble(
        string pluginId, string pluginName, string renderTierTag,
        string version, string capabilitiesHashBlake2b, string kernelCompatTag)
    {
        if (string.IsNullOrWhiteSpace(pluginId)) throw new InvalidOperationException(Reason("plugin-id-empty"));
        if (string.IsNullOrWhiteSpace(pluginName)) throw new InvalidOperationException(Reason("plugin-name-empty"));
        if (string.IsNullOrWhiteSpace(renderTierTag)) throw new InvalidOperationException(Reason("render-tier-tag-empty"));
        if (string.IsNullOrWhiteSpace(version)) throw new InvalidOperationException(Reason("version-empty"));
        if (string.IsNullOrEmpty(capabilitiesHashBlake2b)) throw new InvalidOperationException(Reason("capabilities-hash-empty"));
        if (string.IsNullOrWhiteSpace(kernelCompatTag)) throw new InvalidOperationException(Reason("kernel-compat-tag-empty"));

        return new RenderPluginManifest(
            RenderPluginManifest.SchemaTag,
            pluginId, pluginName, renderTierTag, version,
            capabilitiesHashBlake2b, kernelCompatTag,
            "", "");
    }

    private static JsonSerializerOptions Opts() => new()
    {
        WriteIndented = false, PropertyNamingPolicy = null,
        DictionaryKeyPolicy = null, NumberHandling = JsonNumberHandling.Strict,
        Converters = { new JsonStringEnumConverter() },
    };

    private static byte[] CanonicalJson(RenderPluginManifest r)
    {
        var stripped = r with { ManifestHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms)) JsonSerializer.Serialize(w, stripped, Opts());
        return ms.ToArray();
    }

    public static RenderPluginManifest Sign(RenderPluginManifest r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        var msg = new BigInteger(hash.Digest, true, true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            ManifestHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(RenderPluginManifest r, BigInteger eExp, BigInteger n)
    {
        if (r is null || string.IsNullOrEmpty(r.ManifestHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ManifestHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;
        var expected = new BigInteger(hash.Digest, true, true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

public static class RenderPluginContractSigner
{
    public const string Ns = "cinema.plugin.contract";

    public static RenderPluginContract Assemble(RenderPluginManifest manifest, string acceptedKernelCompatTag)
    {
        if (manifest is null) throw new InvalidOperationException(Reason("manifest-null"));
        if (string.IsNullOrEmpty(manifest.ManifestHashBlake2b) || string.IsNullOrEmpty(manifest.SignatureHex))
            throw new InvalidOperationException(Reason("manifest-unsigned"));
        if (string.IsNullOrWhiteSpace(acceptedKernelCompatTag))
            throw new InvalidOperationException(Reason("accepted-kernel-compat-empty"));
        if (!string.Equals(manifest.KernelCompatTag, acceptedKernelCompatTag, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("kernel-compat-mismatch"));

        return new RenderPluginContract(
            RenderPluginContract.SchemaTag,
            manifest.PluginId,
            manifest.ManifestHashBlake2b,
            acceptedKernelCompatTag,
            "", "");
    }

    private static JsonSerializerOptions Opts() => new()
    {
        WriteIndented = false, PropertyNamingPolicy = null,
        DictionaryKeyPolicy = null, NumberHandling = JsonNumberHandling.Strict,
        Converters = { new JsonStringEnumConverter() },
    };

    private static byte[] CanonicalJson(RenderPluginContract r)
    {
        var stripped = r with { ContractHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms)) JsonSerializer.Serialize(w, stripped, Opts());
        return ms.ToArray();
    }

    public static RenderPluginContract Sign(RenderPluginContract r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        var msg = new BigInteger(hash.Digest, true, true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            ContractHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(RenderPluginContract r, BigInteger eExp, BigInteger n)
    {
        if (r is null || string.IsNullOrEmpty(r.ContractHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ContractHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;
        var expected = new BigInteger(hash.Digest, true, true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
