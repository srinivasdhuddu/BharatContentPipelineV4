// Bharat Cinema OS - Phase M2 - T7AssetBundle.
//
// Pure-static kernel that signs a T7AssetBundleReceipt over the
// locked-cell asset surface. Caller supplies the asset bytes
// (charter tests use stubs; M3 / live engine supply real
// .glb/.blend bytes). The kernel records ONLY path + size + hash;
// binaries never enter the receipt or the git tree.
//
// Validation order:
//   (1) Entry count exactly RequiredEntryCount (3).
//   (2) Per-entry: kind in allow-list, path non-empty, path under
//       RequiredPathPrefix, bytes non-empty.
//   (3) Each required kind appears exactly once.
//   (4) Canonicalise entries (sorted Ordinal by kind ascending).
//   (5) Compute Blake2b-256 over canonical entries-joined string.
//   (6) Build receipt, sign textbook RSA.
//
// Vow 8 honesty (D-ASSET): this surface does NOT verify the
// assets are professional 3D art; it only proves the manifest
// is signed + cross-bound to the locked cell + has the three
// required slots filled. Asset quality is a runtime concern of
// M3..M7 and is judged by brother's UAT at M9.
//
// Reason-trace Ns = "cinema.asset.t7".

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Asset.V1;

public sealed class T7AssetBundleFailedException : Exception
{
    public string Stage { get; }
    public T7AssetBundleFailedException(string stage, string reason)
        : base(reason)
    {
        Stage = stage;
    }
}

public static class T7AssetBundle
{
    public const string Ns = "cinema.asset.t7";

    private static readonly IReadOnlyList<string> RequiredKinds = new[]
    {
        T7AssetEntry.KindArjuna,
        T7AssetEntry.KindKrishna,
        T7AssetEntry.KindKurukshetra,
    };

    private static readonly HashSet<string> AllowedKinds = new(RequiredKinds, StringComparer.Ordinal);

    /// <summary>
    /// Pure kernel. Hashes the supplied per-entry bytes, builds a
    /// canonical entry list, signs the bundle. Throws
    /// <see cref="T7AssetBundleFailedException"/> with a named
    /// stage on any failure; never silent fallback.
    /// </summary>
    public static T7AssetBundleReceipt Bundle(
        IReadOnlyList<(string Kind, string RelativePath, byte[] Bytes)> inputs,
        BigInteger d,
        BigInteger eExp,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(inputs);

        if (inputs.Count != T7AssetBundleReceipt.RequiredEntryCount)
            throw new T7AssetBundleFailedException(
                T7AssetBundleReceipt.StageEntryCount,
                Reason($"entry-count-mismatch|expected={T7AssetBundleReceipt.RequiredEntryCount}|observed={inputs.Count}"));

        var seenKinds = new HashSet<string>(StringComparer.Ordinal);
        var working = new List<T7AssetEntry>(inputs.Count);
        for (int i = 0; i < inputs.Count; i++)
        {
            var (kind, relPath, bytes) = inputs[i];
            if (string.IsNullOrWhiteSpace(kind))
                throw new T7AssetBundleFailedException(
                    T7AssetBundleReceipt.StageEntryKind,
                    Reason($"entry-kind-empty|index={i.ToString(CultureInfo.InvariantCulture)}"));
            if (!AllowedKinds.Contains(kind))
                throw new T7AssetBundleFailedException(
                    T7AssetBundleReceipt.StageEntryKind,
                    Reason($"entry-kind-unknown|index={i.ToString(CultureInfo.InvariantCulture)}|kind={kind}"));
            if (!seenKinds.Add(kind))
                throw new T7AssetBundleFailedException(
                    T7AssetBundleReceipt.StageDuplicateKind,
                    Reason($"entry-kind-duplicate|index={i.ToString(CultureInfo.InvariantCulture)}|kind={kind}"));
            if (string.IsNullOrWhiteSpace(relPath))
                throw new T7AssetBundleFailedException(
                    T7AssetBundleReceipt.StageEntryPath,
                    Reason($"entry-path-empty|index={i.ToString(CultureInfo.InvariantCulture)}|kind={kind}"));
            if (!relPath.StartsWith(T7AssetBundleReceipt.RequiredPathPrefix, StringComparison.Ordinal))
                throw new T7AssetBundleFailedException(
                    T7AssetBundleReceipt.StageEntryPath,
                    Reason($"entry-path-outside-prefix|kind={kind}|path={relPath}|required-prefix={T7AssetBundleReceipt.RequiredPathPrefix}"));
            if (bytes is null || bytes.Length == 0)
                throw new T7AssetBundleFailedException(
                    T7AssetBundleReceipt.StageEntryBytes,
                    Reason($"entry-bytes-empty|kind={kind}|path={relPath}"));

            var hash = Convert.ToHexString(Blake2bHash.Hash(bytes, 32).Digest);
            working.Add(new T7AssetEntry(
                Kind: kind,
                RelativePath: relPath,
                SizeBytes: bytes.LongLength,
                HashBlake2b: hash));
        }

        // Required-kind coverage (defensive; entry-count + unique
        // kinds + allow-list already imply this, but stage out
        // explicitly so reason-trace is precise).
        foreach (var required in RequiredKinds)
        {
            if (!seenKinds.Contains(required))
                throw new T7AssetBundleFailedException(
                    T7AssetBundleReceipt.StageMissingKind,
                    Reason($"required-kind-missing|kind={required}"));
        }

        // Canonical order = Ordinal-ascending by kind.
        var sorted = working
            .OrderBy(e => e.Kind, StringComparer.Ordinal)
            .ToImmutableArray();

        var canonicalEntries = string.Join(
            "|",
            sorted.Select(e =>
                $"{e.Kind};{e.RelativePath};{e.SizeBytes.ToString(CultureInfo.InvariantCulture)};{e.HashBlake2b}"));

        var draft = new T7AssetBundleReceipt(
            Schema: T7AssetBundleReceipt.SchemaTag,
            StoryAxisTag: T7AssetBundleReceipt.BundleStoryAxisTag,
            NativityAxisTag: T7AssetBundleReceipt.BundleNativityAxisTag,
            FormatAxisTag: T7AssetBundleReceipt.BundleFormatAxisTag,
            Entries: sorted,
            EntriesCanonical: canonicalEntries,
            BundleHashBlake2b: "",
            Reason: Reason($"bundled|entries={sorted.Length.ToString(CultureInfo.InvariantCulture)}"),
            SignatureHex: "");

        return Sign(draft, d, eExp, n);
    }

    private static byte[] CanonicalJson(T7AssetBundleReceipt r)
    {
        var stripped = r with { BundleHashBlake2b = "", SignatureHex = "" };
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

    public static T7AssetBundleReceipt Sign(
        T7AssetBundleReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            BundleHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(T7AssetBundleReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.BundleHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.BundleHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
