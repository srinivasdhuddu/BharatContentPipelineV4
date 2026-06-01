// Bharat Cinema OS · E10.M2 — Matrix seed bundle signer + expander.
// AXIS-FIX 2026-05-12: story=13 categories, nativity=17 language lanes.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Matrix221.V1.Cell;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Matrix221.V1.Bundle;

public static class MatrixSeedBundleSigner
{
    public const string Ns = "cinema.matrix.221.bundle";

    public static MatrixSeedBundle Assemble(long masterSeedMicro, ImmutableArray<string> storyAxes, ImmutableArray<string> nativityAxes)
    {
        if (masterSeedMicro <= 0) throw new InvalidOperationException(Reason("master-seed-non-positive"));
        if (storyAxes.IsDefault) throw new InvalidOperationException(Reason("story-axes-default"));
        if (storyAxes.Length == 0) throw new InvalidOperationException(Reason("story-axes-empty"));
        if (nativityAxes.IsDefault) throw new InvalidOperationException(Reason("nativity-axes-default"));
        if (nativityAxes.Length == 0) throw new InvalidOperationException(Reason("nativity-axes-empty"));
        if (storyAxes.Length != MatrixSeedBundle.RequiredStoryCount) throw new InvalidOperationException(Reason("story-count-not-13"));
        if (nativityAxes.Length != MatrixSeedBundle.RequiredNativityCount) throw new InvalidOperationException(Reason("nativity-count-not-17"));

        var sSet = new HashSet<string>(StringComparer.Ordinal);
        foreach (var s in storyAxes)
        {
            if (string.IsNullOrWhiteSpace(s)) throw new InvalidOperationException(Reason("story-axis-empty"));
            if (!sSet.Add(s)) throw new InvalidOperationException(Reason("story-axis-duplicate"));
        }
        var nSet = new HashSet<string>(StringComparer.Ordinal);
        foreach (var t in nativityAxes)
        {
            if (string.IsNullOrWhiteSpace(t)) throw new InvalidOperationException(Reason("nativity-axis-empty"));
            if (!nSet.Add(t)) throw new InvalidOperationException(Reason("nativity-axis-duplicate"));
        }

        return new MatrixSeedBundle(MatrixSeedBundle.SchemaTag, masterSeedMicro, storyAxes, nativityAxes, "", "");
    }

    public static byte[] CanonicalJson(MatrixSeedBundle b)
    {
        ArgumentNullException.ThrowIfNull(b);
        var stripped = b with { BundleHashBlake2b = "", SignatureHex = "" };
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

    public static MatrixSeedBundle Sign(MatrixSeedBundle b, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(b);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return b with
        {
            BundleHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(MatrixSeedBundle b, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(b);
        if (b.StoryAxes.IsDefault || b.NativityAxes.IsDefault) return false;
        if (string.IsNullOrEmpty(b.BundleHashBlake2b)) return false;
        if (string.IsNullOrEmpty(b.SignatureHex)) return false;
        var bytes = CanonicalJson(b);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), b.BundleHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + b.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

public static class MatrixSeedBundleExpander
{
    public const string Ns = "cinema.matrix.221.bundle.expand";

    public static ImmutableArray<MatrixCell> Expand(MatrixSeedBundle bundle, BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        if (!MatrixSeedBundleSigner.Verify(bundle, eExp, n)) throw new InvalidOperationException(Reason("bundle-unsigned"));
        var b = ImmutableArray.CreateBuilder<MatrixCell>(MatrixSeedBundle.RequiredCellCount);
        foreach (var story in bundle.StoryAxes)
        {
            foreach (var nativity in bundle.NativityAxes)
            {
                var seed = DeriveSeed(bundle.MasterSeedMicro, story, nativity);
                var cell = MatrixCellSigner.Sign(MatrixCellSigner.Assemble(story, nativity, seed), d, eExp, n);
                b.Add(cell);
            }
        }
        return b.ToImmutable();
    }

    private static long DeriveSeed(long masterSeed, string story, string nativity)
    {
        var payload = Encoding.UTF8.GetBytes(
            string.Format(CultureInfo.InvariantCulture, "matrix.221.seed:{0}:{1}:{2}", masterSeed, story, nativity));
        var hash = Blake2bHash.Hash(payload, 32);
        long acc = 0;
        for (var i = 0; i < 8; i++) acc = (acc << 8) | hash.Digest[i];
        if (acc == long.MinValue) acc = 1L;
        if (acc < 0) acc = -acc;
        if (acc == 0) acc = 1L;
        return acc;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
