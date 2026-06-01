// Bharat Cinema OS - Epic L2 - MotifLibrarySigner.
// Pure-static. Canonical-JSON / Blake2b-256 / textbook RSA.
// Ns "cinema.esp.motiflib".

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Esp.V1;

public static class MotifLibrarySigner
{
    public const string Ns = "cinema.esp.motiflib";

    public static MotifLibraryReceipt Assemble(string libraryId, IReadOnlyList<MotifEntry> entries)
    {
        if (string.IsNullOrWhiteSpace(libraryId)) throw new InvalidOperationException(Reason("library-id-empty"));
        ArgumentNullException.ThrowIfNull(entries);
        if (entries.Count == 0) throw new InvalidOperationException(Reason("entries-empty"));

        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < entries.Count; i++)
        {
            var e = entries[i];
            ArgumentNullException.ThrowIfNull(e);
            if (string.IsNullOrWhiteSpace(e.StoryAxisTag)) throw new InvalidOperationException(Reason($"story-axis-empty|index={i}"));
            if (string.IsNullOrWhiteSpace(e.NativityAxisTag)) throw new InvalidOperationException(Reason($"nativity-axis-empty|index={i}"));
            if (!(e.FundamentalHz >= 20.0 && e.FundamentalHz <= 8000.0))
                throw new InvalidOperationException(Reason($"fundamental-hz-out-of-range|index={i}|hz={e.FundamentalHz.ToString("F3", CultureInfo.InvariantCulture)}"));
            ArgumentNullException.ThrowIfNull(e.ScaleDegreeCents);
            if (e.ScaleDegreeCents.Count == 0) throw new InvalidOperationException(Reason($"scale-empty|index={i}"));
            for (int k = 0; k < e.ScaleDegreeCents.Count; k++)
            {
                int c = e.ScaleDegreeCents[k];
                if (c < -2400 || c > 2400)
                    throw new InvalidOperationException(Reason($"scale-cents-out-of-range|index={i}|k={k}|cents={c}"));
            }
            string key = e.StoryAxisTag + "|" + e.NativityAxisTag;
            if (!seen.Add(key))
                throw new InvalidOperationException(Reason($"duplicate-axis-pair|index={i}|key={key}"));
        }

        return new MotifLibraryReceipt(
            Schema: MotifLibraryReceipt.SchemaTag,
            LibraryId: libraryId,
            Entries: entries,
            MotifLibraryHashBlake2b: "",
            SignatureHex: "");
    }

    public static bool TryLookup(MotifLibraryReceipt lib, string storyAxisTag, string nativityAxisTag, out MotifEntry entry)
    {
        ArgumentNullException.ThrowIfNull(lib);
        for (int i = 0; i < lib.Entries.Count; i++)
        {
            var e = lib.Entries[i];
            if (string.Equals(e.StoryAxisTag, storyAxisTag, StringComparison.Ordinal)
                && string.Equals(e.NativityAxisTag, nativityAxisTag, StringComparison.Ordinal))
            {
                entry = e;
                return true;
            }
        }
        entry = default!;
        return false;
    }

    private static byte[] CanonicalJson(MotifLibraryReceipt r)
    {
        var stripped = r with { MotifLibraryHashBlake2b = "", SignatureHex = "" };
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

    public static MotifLibraryReceipt Sign(MotifLibraryReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            MotifLibraryHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(MotifLibraryReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.MotifLibraryHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.MotifLibraryHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
