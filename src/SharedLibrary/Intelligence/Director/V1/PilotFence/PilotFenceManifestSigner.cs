// Bharat Cinema OS · PilotFence substrate · PF-6 (signer + loader).
//
// Pure-static deterministic signer for PilotFenceManifest. Canonical
// JSON (hash + signature stripped) -> Blake2b-256 -> textbook RSA.
// Mirrors CharacterRegistrySigner / ForbiddenLiteralManifestSigner.
//
// Pilot-AGNOSTIC: this file knows NOTHING about the original pilot /
// SecondMovie / any concrete pilot. It only knows how to:
//   - LoadFromJson(jsonText)      ← read a signed-rule-set artefact
//   - Sign(manifest, d, n)        ← attach Blake2b+RSA seal
//   - Verify(manifest, e, n)      ← validate seal
// The list of fenced files lives in JSON data, not in source code.
//
// Reason-trace Ns = "cinema.pf.manifest".

namespace SharedLibrary.Intelligence.Director.V1.PilotFence;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

public static class PilotFenceManifestSigner
{
    public const string Ns              = "cinema.pf.manifest";
    public const string ManifestVersion = "v1.0.0";

    public static string Reason(string detail) => $"{Ns}|{detail}";

    public static PilotFenceManifest LoadFromJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            throw new ArgumentException(Reason("json-empty"), nameof(json));
        try
        {
            var m = JsonSerializer.Deserialize<PilotFenceManifest>(json, JsonOpts())
                    ?? throw new InvalidOperationException(Reason("json-deserialize-null"));
            return m;
        }
        catch (JsonException jx)
        {
            throw new InvalidOperationException(Reason("json-malformed:" + jx.Message), jx);
        }
    }

    public static PilotFenceManifest LoadFromFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException(Reason("path-empty"), nameof(path));
        if (!File.Exists(path))
            throw new FileNotFoundException(Reason("file-not-found"), path);
        return LoadFromJson(File.ReadAllText(path));
    }

    public static PilotFenceManifest Sign(PilotFenceManifest m, BigInteger d, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(m);
        ValidateInvariants(m);
        var bytes = CanonicalJson(m);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return m with
        {
            ManifestHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex        = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(PilotFenceManifest m, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(m);
        if (string.IsNullOrEmpty(m.ManifestHashBlake2b)) return false;
        if (string.IsNullOrEmpty(m.SignatureHex))        return false;
        try { ValidateInvariants(m); } catch { return false; }
        var bytes = CanonicalJson(m);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), m.ManifestHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + m.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    // ─── Invariants (pilot-agnostic) ──────────────────────────────────
    // * Rules sorted Ordinal by PilotId, unique PilotIds.
    // * Each rule: InventoryCount matches Inventory.Count; entries
    //   sorted Ordinal by RelativePath, unique paths.
    // * Each rule: NamespacePrefix non-empty; PilotId non-empty.
    public static void ValidateInvariants(PilotFenceManifest m)
    {
        if (m.Rules is null)          throw new InvalidOperationException(Reason("rules-null"));
        if (m.Rules.Count == 0)       throw new InvalidOperationException(Reason("rules-empty"));
        if (m.Rules.Count != m.RuleCount)
            throw new InvalidOperationException(Reason("rule-count-mismatch"));

        var pilotsSeen = new HashSet<string>(StringComparer.Ordinal);
        string? prevPilot = null;
        foreach (var r in m.Rules)
        {
            if (string.IsNullOrWhiteSpace(r.PilotId))
                throw new InvalidOperationException(Reason("pilot-id-empty"));
            if (string.IsNullOrWhiteSpace(r.NamespacePrefix))
                throw new InvalidOperationException(Reason("namespace-prefix-empty"));
            if (!pilotsSeen.Add(r.PilotId))
                throw new InvalidOperationException(Reason("duplicate-pilot-id"));
            if (prevPilot is not null && StringComparer.Ordinal.Compare(prevPilot, r.PilotId) >= 0)
                throw new InvalidOperationException(Reason("unsorted-pilots"));
            prevPilot = r.PilotId;

            if (r.Inventory is null)
                throw new InvalidOperationException(Reason("inventory-null"));
            if (r.Inventory.Count != r.InventoryCount)
                throw new InvalidOperationException(Reason("inventory-count-mismatch"));

            var pathsSeen = new HashSet<string>(StringComparer.Ordinal);
            string? prevPath = null;
            foreach (var e in r.Inventory)
            {
                if (string.IsNullOrWhiteSpace(e.RelativePath))
                    throw new InvalidOperationException(Reason("entry-path-empty"));
                if (!pathsSeen.Add(e.RelativePath))
                    throw new InvalidOperationException(Reason("duplicate-path"));
                if (prevPath is not null && StringComparer.Ordinal.Compare(prevPath, e.RelativePath) >= 0)
                    throw new InvalidOperationException(Reason("unsorted-paths"));
                prevPath = e.RelativePath;
            }
        }
    }

    public static byte[] CanonicalJson(PilotFenceManifest m)
    {
        var stripped = m with
        {
            ManifestHashBlake2b = string.Empty,
            SignatureHex        = string.Empty,
        };
        var opts = JsonOpts();
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    private static JsonSerializerOptions JsonOpts() => new()
    {
        WriteIndented        = false,
        PropertyNamingPolicy = null,
        DictionaryKeyPolicy  = null,
    };
}
