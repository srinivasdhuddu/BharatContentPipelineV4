// Bharat Cinema OS · E28 — live dashboard signers.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.UxLive.V1;

public static class LivePanelTickSigner
{
    public const string Ns = "cinema.ux.live.tick";

    public static LivePanelTick Assemble(string panelTag, long panelEpochCounter, long panelTickCounter, string panelStateHashBlake2b)
    {
        if (string.IsNullOrWhiteSpace(panelTag)) throw new InvalidOperationException(Reason("panel-tag-empty"));
        if (panelEpochCounter < 0) throw new InvalidOperationException(Reason("panel-epoch-negative"));
        if (panelTickCounter < 0) throw new InvalidOperationException(Reason("panel-tick-negative"));
        if (string.IsNullOrEmpty(panelStateHashBlake2b)) throw new InvalidOperationException(Reason("panel-state-hash-empty"));
        return new LivePanelTick(LivePanelTick.SchemaTag, panelTag, panelEpochCounter, panelTickCounter, panelStateHashBlake2b, "", "");
    }

    private static JsonSerializerOptions Opts() => new()
    {
        WriteIndented = false, PropertyNamingPolicy = null,
        DictionaryKeyPolicy = null, NumberHandling = JsonNumberHandling.Strict,
        Converters = { new JsonStringEnumConverter() },
    };

    private static byte[] CanonicalJson(LivePanelTick r)
    {
        var stripped = r with { TickHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms)) JsonSerializer.Serialize(w, stripped, Opts());
        return ms.ToArray();
    }

    public static LivePanelTick Sign(LivePanelTick r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        var msg = new BigInteger(hash.Digest, true, true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            TickHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(LivePanelTick r, BigInteger eExp, BigInteger n)
    {
        if (r is null || string.IsNullOrEmpty(r.TickHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.TickHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;
        var expected = new BigInteger(hash.Digest, true, true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

public static class LiveDashboardSnapshotSigner
{
    public const string Ns = "cinema.ux.live.snapshot";

    public static LiveDashboardSnapshot Assemble(string dashboardId, long snapshotAtMicros, ImmutableArray<LivePanelTick> panels)
    {
        if (string.IsNullOrWhiteSpace(dashboardId)) throw new InvalidOperationException(Reason("dashboard-id-empty"));
        if (snapshotAtMicros <= 0) throw new InvalidOperationException(Reason("snapshot-at-non-positive"));
        if (panels.IsDefault) throw new InvalidOperationException(Reason("panels-default"));
        if (panels.IsEmpty) throw new InvalidOperationException(Reason("panels-empty"));

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var p in panels)
        {
            if (string.IsNullOrEmpty(p.TickHashBlake2b) || string.IsNullOrEmpty(p.SignatureHex))
                throw new InvalidOperationException(Reason("panel-unsigned"));
            if (!seen.Add(p.PanelTag)) throw new InvalidOperationException(Reason("panel-tag-duplicate"));
        }

        var sb = new StringBuilder();
        sb.Append("cinema.ux.live.snapshot.merkle:").Append(panels.Length).Append('|');
        for (int i = 0; i < panels.Length; i++)
        {
            if (i > 0) sb.Append('|');
            sb.Append(panels[i].TickHashBlake2b);
        }
        var merkle = Blake2bHash.Hash(Encoding.UTF8.GetBytes(sb.ToString()), 32);

        return new LiveDashboardSnapshot(
            LiveDashboardSnapshot.SchemaTag,
            dashboardId, snapshotAtMicros, panels,
            Convert.ToHexString(merkle.Digest), "", "");
    }

    private static JsonSerializerOptions Opts() => new()
    {
        WriteIndented = false, PropertyNamingPolicy = null,
        DictionaryKeyPolicy = null, NumberHandling = JsonNumberHandling.Strict,
        Converters = { new JsonStringEnumConverter() },
    };

    private static byte[] CanonicalJson(LiveDashboardSnapshot r)
    {
        var stripped = r with { SnapshotHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms)) JsonSerializer.Serialize(w, stripped, Opts());
        return ms.ToArray();
    }

    public static LiveDashboardSnapshot Sign(LiveDashboardSnapshot r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        var msg = new BigInteger(hash.Digest, true, true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            SnapshotHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(LiveDashboardSnapshot r, BigInteger eExp, BigInteger n)
    {
        if (r is null || string.IsNullOrEmpty(r.SnapshotHashBlake2b) || string.IsNullOrEmpty(r.SignatureHex)) return false;
        var hash = Blake2bHash.Hash(CanonicalJson(r), 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.SnapshotHashBlake2b, StringComparison.OrdinalIgnoreCase)) return false;
        var expected = new BigInteger(hash.Digest, true, true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig)) return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
