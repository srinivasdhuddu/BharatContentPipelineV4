// Bharat Cinema OS · E14.W3 — Discrete event signer.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.WorldSim.V1.Event;

public static class WorldEventSigner
{
    public const string Ns = "cinema.world.sim.event";

    public static WorldEvent Assemble(
        string runId,
        string eventId,
        int atTick,
        string kind,
        string targetEntityId,
        long moodDeltaMicro,
        string payloadHashBlake2b)
    {
        ArgumentNullException.ThrowIfNull(runId);
        ArgumentNullException.ThrowIfNull(eventId);
        ArgumentNullException.ThrowIfNull(kind);
        ArgumentNullException.ThrowIfNull(targetEntityId);
        ArgumentNullException.ThrowIfNull(payloadHashBlake2b);
        if (string.IsNullOrEmpty(runId)) throw new InvalidOperationException(Reason("run-id-empty"));
        if (string.IsNullOrEmpty(eventId)) throw new InvalidOperationException(Reason("event-id-empty"));
        if (string.IsNullOrEmpty(kind)) throw new InvalidOperationException(Reason("kind-empty"));
        if (string.IsNullOrEmpty(targetEntityId)) throw new InvalidOperationException(Reason("target-entity-id-empty"));
        if (atTick < 0) throw new InvalidOperationException(Reason("at-tick-negative"));
        if (string.IsNullOrEmpty(payloadHashBlake2b)) throw new InvalidOperationException(Reason("payload-hash-empty"));

        return new WorldEvent(
            Schema: WorldEvent.SchemaTag,
            RunId: runId,
            EventId: eventId,
            AtTick: atTick,
            Kind: kind,
            TargetEntityId: targetEntityId,
            MoodDeltaMicro: moodDeltaMicro,
            PayloadHashBlake2b: payloadHashBlake2b,
            ReceiptHashBlake2b: "",
            SignatureHex: "");
    }

    public static byte[] CanonicalJson(WorldEvent ev)
    {
        ArgumentNullException.ThrowIfNull(ev);
        var stripped = ev with { ReceiptHashBlake2b = "", SignatureHex = "" };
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

    public static WorldEvent Sign(WorldEvent ev, BigInteger d, BigInteger e, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(ev);
        var bytes = CanonicalJson(ev);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return ev with
        {
            ReceiptHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(WorldEvent ev, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(ev);
        if (string.IsNullOrEmpty(ev.ReceiptHashBlake2b)) return false;
        if (string.IsNullOrEmpty(ev.SignatureHex)) return false;
        var bytes = CanonicalJson(ev);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), ev.ReceiptHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + ev.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
