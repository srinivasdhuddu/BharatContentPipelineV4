using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record HmacLogEntry(int Index, string Payload, string Mac)
{
    public string Payload { get; } = Payload ?? throw new ArgumentNullException(nameof(Payload));
    public string Mac { get; } = string.IsNullOrWhiteSpace(Mac)
        ? throw new ArgumentException("Mac required.", nameof(Mac)) : Mac;
}

public sealed record HmacChainReport(
    int EntryCount,
    bool Valid,
    int FirstBrokenIndex,
    string Reason);

public static class HmacChainVerifier
{
    private const string Ns = "VL.cog.hmac";

    /// <summary>
    /// Verifies an append-only log where mac_i = HMAC-SHA256(key, mac_{i-1} || payload_i)
    /// (mac_{-1} is the empty string). Any tamper to a payload or out-of-order entry breaks
    /// validation at the first damaged index.
    /// </summary>
    public static HmacChainReport Verify(string keyHex, IReadOnlyList<HmacLogEntry> entries)
    {
        if (string.IsNullOrWhiteSpace(keyHex))
            throw new ArgumentException("keyHex required.", nameof(keyHex));
        if (entries is null) throw new ArgumentNullException(nameof(entries));
        if (entries.Count == 0)
            throw new ArgumentException("At least 1 entry required.", nameof(entries));

        byte[] key;
        try { key = Convert.FromHexString(keyHex); }
        catch (FormatException) { throw new ArgumentException("keyHex must be valid hex.", nameof(keyHex)); }

        var prev = string.Empty;
        for (var i = 0; i < entries.Count; i++)
        {
            var e = entries[i];
            if (e.Index != i)
                return new HmacChainReport(entries.Count, false, i,
                    $"{Ns}: index gap at {i} (got {e.Index})");

            var msg = Encoding.UTF8.GetBytes(prev + e.Payload);
            var expected = Convert.ToHexString(HMACSHA256.HashData(key, msg)).ToLowerInvariant();
            if (!string.Equals(expected, e.Mac, StringComparison.OrdinalIgnoreCase))
                return new HmacChainReport(entries.Count, false, i,
                    $"{Ns}: chain broken at index {i}");

            prev = expected;
        }

        return new HmacChainReport(entries.Count, true, -1, $"{Ns}: chain of {entries.Count} entries valid");
    }

    /// <summary>
    /// Helper to construct a valid chain (used by tests and producers).
    /// </summary>
    public static IReadOnlyList<HmacLogEntry> Build(string keyHex, IReadOnlyList<string> payloads)
    {
        if (string.IsNullOrWhiteSpace(keyHex))
            throw new ArgumentException("keyHex required.", nameof(keyHex));
        if (payloads is null) throw new ArgumentNullException(nameof(payloads));

        byte[] key;
        try { key = Convert.FromHexString(keyHex); }
        catch (FormatException) { throw new ArgumentException("keyHex must be valid hex.", nameof(keyHex)); }

        var prev = string.Empty;
        var list = new List<HmacLogEntry>(payloads.Count);
        for (var i = 0; i < payloads.Count; i++)
        {
            var p = payloads[i] ?? throw new ArgumentException("Payload required.", nameof(payloads));
            var mac = Convert.ToHexString(
                HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(prev + p))).ToLowerInvariant();
            list.Add(new HmacLogEntry(i, p, mac));
            prev = mac;
        }
        return list;
    }
}
