// Bharat Cinema OS · E14.W5 — Run timeline signer.
//
// Aggregates a contiguous chain of tick receipts into one signed
// timeline. The tick chain must be unbroken (tick[i+1].FromTick ==
// tick[i].ToTick). Merkle digest binds every tick's receipt hash.

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Intelligence.WorldSim.V1.Tick;

namespace SharedLibrary.Intelligence.WorldSim.V1.Run;

public static class WorldRunTimelineSigner
{
    public const string Ns = "cinema.world.sim.run";

    public static WorldRunTimelineReceipt Assemble(
        string runId,
        ImmutableArray<WorldTickReceipt> ticks,
        BigInteger e,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(runId);
        if (string.IsNullOrEmpty(runId)) throw new InvalidOperationException(Reason("run-id-empty"));
        if (ticks.IsDefault) throw new InvalidOperationException(Reason("ticks-default"));
        if (ticks.Length == 0) throw new InvalidOperationException(Reason("ticks-empty"));

        for (int i = 0; i < ticks.Length; i++)
        {
            var t = ticks[i];
            if (!WorldSimulator.VerifyReceipt(t, e, n))
                throw new InvalidOperationException(Reason("tick-unsigned"));
            if (!string.Equals(t.RunId, runId, StringComparison.Ordinal))
                throw new InvalidOperationException(Reason("tick-runid-mismatch"));
            if (t.FromTick > t.ToTick)
                throw new InvalidOperationException(Reason("tick-from-greater-than-to"));
            if (i > 0 && ticks[i - 1].ToTick != t.FromTick)
                throw new InvalidOperationException(Reason("tick-chain-broken"));
        }

        var merkle = Merkle(ticks);

        return new WorldRunTimelineReceipt(
            Schema: WorldRunTimelineReceipt.SchemaTag,
            RunId: runId,
            FromTick: ticks[0].FromTick,
            ToTick: ticks[^1].ToTick,
            TicksMerkleHashBlake2b: merkle,
            TickCount: ticks.Length,
            ReceiptHashBlake2b: "",
            SignatureHex: "");
    }

    public static string Merkle(ImmutableArray<WorldTickReceipt> ticks)
    {
        var sb = new StringBuilder();
        sb.Append("world-ticks:").Append(ticks.Length).Append('|');
        for (int i = 0; i < ticks.Length; i++)
        {
            if (i > 0) sb.Append('|');
            sb.Append(ticks[i].ReceiptHashBlake2b);
        }
        var bytes = Encoding.UTF8.GetBytes(sb.ToString());
        return Convert.ToHexString(Blake2bHash.Hash(bytes, 32).Digest);
    }

    public static byte[] CanonicalJson(WorldRunTimelineReceipt r)
    {
        var stripped = r with { ReceiptHashBlake2b = "", SignatureHex = "" };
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

    public static WorldRunTimelineReceipt Sign(WorldRunTimelineReceipt r, BigInteger d, BigInteger e, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            ReceiptHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(WorldRunTimelineReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.ReceiptHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ReceiptHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
