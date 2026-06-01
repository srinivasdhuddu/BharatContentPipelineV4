// Bharat Cinema OS · Tier 2.23 · HardExclusionSigner.
//
// Pure-static. Mints + verifies HardExclusionManifest. Refuses
// violations whose ordinal is outside the locked 6..9 range; refuses
// empty/whitespace file paths or snippets; refuses non-positive line
// numbers. Manifest is acceptable even with zero violations — that's
// the green target. Charter RSA fixture (D=2753 E=17 N=3233).
// Ns "cinema.stack.law6.hex".

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.StackSsot.V1.HardExclusion;

public static class HardExclusionSigner
{
    public const string Ns = "cinema.stack.law6.hex";

    public const int RuleOrdinalMin = 6;
    public const int RuleOrdinalMax = 9;

    public static HardExclusionManifest Mint(
        string scanRootRelative,
        IReadOnlyList<HardExclusionViolation> violations,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrEmpty(scanRootRelative))
            throw new InvalidOperationException(Reason("scan-root-empty"));
        ArgumentNullException.ThrowIfNull(violations);

        for (var i = 0; i < violations.Count; i++)
        {
            var v = violations[i] ?? throw new InvalidOperationException(Reason($"violation-null|pos-{i}"));
            if (v.CategoryOrdinal < RuleOrdinalMin || v.CategoryOrdinal > RuleOrdinalMax)
                throw new InvalidOperationException(Reason($"category-ordinal-out-of-range|pos-{i}|got-{v.CategoryOrdinal}"));
            if ((int)v.Category != v.CategoryOrdinal)
                throw new InvalidOperationException(Reason($"category-ordinal-mismatch|pos-{i}"));
            if (string.IsNullOrWhiteSpace(v.FilePath))
                throw new InvalidOperationException(Reason($"file-path-empty|pos-{i}"));
            if (v.LineNumber <= 0)
                throw new InvalidOperationException(Reason($"line-non-positive|pos-{i}"));
            if (string.IsNullOrWhiteSpace(v.ViolatingSnippet))
                throw new InvalidOperationException(Reason($"snippet-empty|pos-{i}"));
        }

        var listKey  = string.Join("|", violations.Select(v =>
            $"{v.CategoryOrdinal}:{v.FilePath}:{v.LineNumber.ToString(CultureInfo.InvariantCulture)}:{v.ViolatingSnippet}"));
        var listHash = Blake2bHash.Hash(Encoding.UTF8.GetBytes(listKey), 32);

        var draft = new HardExclusionManifest(
            Schema:                   HardExclusionManifest.SchemaTag,
            ScanRootRelative:         scanRootRelative,
            FixedUtcIso:              HardExclusionManifest.FixedUtcIsoLock,
            Violations:               violations,
            ViolationCount:           violations.Count,
            ViolationListHashBlake2b: Convert.ToHexString(listHash.Digest),
            ManifestHashBlake2b:      "",
            SignatureHex:             "");

        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            ManifestHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex        = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(HardExclusionManifest m, BigInteger eExp, BigInteger n)
    {
        if (m is null) return false;
        if (m.Schema != HardExclusionManifest.SchemaTag) return false;
        if (m.FixedUtcIso != HardExclusionManifest.FixedUtcIsoLock) return false;
        if (m.Violations is null) return false;
        if (m.ViolationCount != m.Violations.Count) return false;
        if (string.IsNullOrEmpty(m.ManifestHashBlake2b)) return false;
        if (string.IsNullOrEmpty(m.SignatureHex)) return false;

        foreach (var v in m.Violations)
        {
            if (v is null) return false;
            if (v.CategoryOrdinal < RuleOrdinalMin || v.CategoryOrdinal > RuleOrdinalMax) return false;
            if ((int)v.Category != v.CategoryOrdinal) return false;
        }

        var listKey  = string.Join("|", m.Violations.Select(v =>
            $"{v.CategoryOrdinal}:{v.FilePath}:{v.LineNumber.ToString(CultureInfo.InvariantCulture)}:{v.ViolatingSnippet}"));
        var listHash = Blake2bHash.Hash(Encoding.UTF8.GetBytes(listKey), 32);
        if (!string.Equals(Convert.ToHexString(listHash.Digest), m.ViolationListHashBlake2b, StringComparison.Ordinal)) return false;

        var draft = m with { ManifestHashBlake2b = "", SignatureHex = "" };
        var bytes = CanonicalJson(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), m.ManifestHashBlake2b, StringComparison.Ordinal)) return false;

        if (!BigInteger.TryParse(m.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        var msg      = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var verified = BigInteger.ModPow(sig, eExp, n);
        return msg == verified;
    }

    private static byte[] CanonicalJson(HardExclusionManifest m)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema",               m.Schema);
            w.WriteString("scan_root",            m.ScanRootRelative);
            w.WriteString("fixed_utc_iso",        m.FixedUtcIso);
            w.WriteNumber("violation_count",      m.ViolationCount);
            w.WriteString("violation_list_hash",  m.ViolationListHashBlake2b);
            w.WriteStartArray("violations");
            foreach (var v in m.Violations)
            {
                w.WriteStartObject();
                w.WriteNumber("category_ordinal", v.CategoryOrdinal);
                w.WriteString("file_path",        v.FilePath);
                w.WriteNumber("line_number",      v.LineNumber);
                w.WriteString("snippet",          v.ViolatingSnippet);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    private static string Reason(string detail) => $"{Ns}/{detail}";
}
