// Bharat Cinema OS · Tier 2.13 · MemoryCoverageSigner.
//
// Pure-static signer for Vow-5 brother-memory coverage. Required-file
// manifest is pinned in source; Mint reads each file from disk under
// the supplied repoRoot, computes Blake2b-256, and refuses if any
// mandatory file is missing or empty. Charter RSA signing.
//
// Ns "cinema.brother.memory".

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.BrotherMemoryVow.V1;

public static class MemoryCoverageSigner
{
    public const string Ns = "cinema.brother.memory";

    public static readonly IReadOnlyList<(string Path, bool Mandatory)> RequiredManifest = new[]
    {
        ("src/MyBrotherMemory/EXECUTION_TRACKER_2026_05_28.md",         true),
        ("src/MyBrotherMemory/MASTER_LOCKED_PLAN_2026_05_23.md",        true),
        ("src/MyBrotherMemory/README.md",                               true),
        ("src/MyBrotherMemory/TASK_BROTHER_MEMORY_VOW5.md",              true),
        ("src/MyBrotherMemory/SUBSTRATE_COVERAGE_AUDIT_2026_05_28.md",  true),
        ("src/MyBrotherMemory/CurrentlyWorking.md",                     true),
        ("BharatCinemaOSAIM/AIM.md",                                    true),
    };

    public static MemoryCoverageReceipt Mint(string repoRoot, BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrWhiteSpace(repoRoot) || !Directory.Exists(repoRoot))
            throw new InvalidOperationException(Reason("repo-root-missing"));

        var entries = new List<MemoryCoverageEntry>(RequiredManifest.Count);
        foreach (var (rel, mandatory) in RequiredManifest)
        {
            var abs = Path.Combine(repoRoot, rel.Replace('/', Path.DirectorySeparatorChar));
            var exists = File.Exists(abs);
            long bytes = 0;
            var hashHex = "";
            if (exists)
            {
                var content = File.ReadAllBytes(abs);
                bytes = content.LongLength;
                hashHex = Convert.ToHexString(Blake2bHash.Hash(content, 32).Digest);
            }
            entries.Add(new MemoryCoverageEntry(
                RelativePath:       rel,
                IsMandatory:        mandatory,
                Exists:             exists,
                ByteCount:          bytes,
                ContentHashBlake2b: hashHex));
        }

        var mandatoryCount        = entries.Count(x => x.IsMandatory);
        var mandatoryPresent      = entries.Count(x => x.IsMandatory && x.Exists && x.ByteCount > 0);
        var presentCount          = entries.Count(x => x.Exists);

        if (mandatoryCount != MemoryCoverageReceipt.LockedMandatoryCount)
            throw new InvalidOperationException(Reason($"mandatory-count-drift|{mandatoryCount}"));
        if (entries.Count != MemoryCoverageReceipt.LockedRequiredCount)
            throw new InvalidOperationException(Reason($"required-count-drift|{entries.Count}"));
        if (mandatoryPresent != mandatoryCount)
        {
            var missing = entries.Where(x => x.IsMandatory && (!x.Exists || x.ByteCount == 0))
                                 .Select(x => x.RelativePath);
            throw new InvalidOperationException(Reason("mandatory-missing|" + string.Join(",", missing)));
        }

        var listKey = string.Join("|",
            entries.Select(x => $"{x.RelativePath}:{(x.IsMandatory ? "M" : "O")}:{x.ContentHashBlake2b}"));
        var listHash = Blake2bHash.Hash(Encoding.UTF8.GetBytes(listKey), 32);

        var draft = new MemoryCoverageReceipt(
            Schema:                MemoryCoverageReceipt.SchemaTag,
            Entries:               entries,
            RequiredCount:         entries.Count,
            PresentCount:          presentCount,
            MandatoryCount:        mandatoryCount,
            MandatoryPresentCount: mandatoryPresent,
            EntryListHashBlake2b:  Convert.ToHexString(listHash.Digest),
            ReceiptHashBlake2b:    "",
            SignatureHex:          "");

        var bytesBundle = CanonicalJson(draft);
        var hash = Blake2bHash.Hash(bytesBundle, 32);
        var msg  = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig  = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            ReceiptHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex       = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(MemoryCoverageReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (r.Schema != MemoryCoverageReceipt.SchemaTag) return false;
        if (r.RequiredCount  != MemoryCoverageReceipt.LockedRequiredCount)  return false;
        if (r.MandatoryCount != MemoryCoverageReceipt.LockedMandatoryCount) return false;
        if (r.MandatoryPresentCount != r.MandatoryCount) return false;
        if (r.Entries.Count != r.RequiredCount) return false;
        if (string.IsNullOrEmpty(r.EntryListHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.ReceiptHashBlake2b))   return false;
        if (string.IsNullOrEmpty(r.SignatureHex))         return false;

        var listKey = string.Join("|",
            r.Entries.Select(x => $"{x.RelativePath}:{(x.IsMandatory ? "M" : "O")}:{x.ContentHashBlake2b}"));
        var listHash = Blake2bHash.Hash(Encoding.UTF8.GetBytes(listKey), 32);
        if (!string.Equals(Convert.ToHexString(listHash.Digest), r.EntryListHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;

        var bytes = CanonicalJson(r);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ReceiptHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";

    private static byte[] CanonicalJson(MemoryCoverageReceipt r)
    {
        var stripped = r with { ReceiptHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped);
        return ms.ToArray();
    }
}
