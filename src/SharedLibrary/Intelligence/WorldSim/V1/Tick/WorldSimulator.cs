// Bharat Cinema OS · E14.W4 — World simulator tick.
//
// Pure-static. One discrete time-step:
//   - age every entity by 1_000_000 micro (one tick).
//   - apply mood deltas and memory appends from events targeting it.
//   - rotate weather deterministically from snapshot+events digest.
//   - emit a signed WorldTickReceipt that binds from/to state and events.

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
using SharedLibrary.Intelligence.WorldSim.V1.Entity;
using SharedLibrary.Intelligence.WorldSim.V1.Event;
using SharedLibrary.Intelligence.WorldSim.V1.State;

namespace SharedLibrary.Intelligence.WorldSim.V1.Tick;

public static class WorldSimulator
{
    public const string Ns = "cinema.world.sim.tick";

    private static readonly string[] WeatherCycle = { "sunny", "rain", "fog", "storm" };

    public static (WorldStateSnapshot NextSnapshot, WorldTickReceipt Receipt) Tick(
        WorldStateSnapshot snapshot,
        ImmutableArray<WorldEvent> events,
        BigInteger d,
        BigInteger e,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (!WorldStateSnapshotSigner.Verify(snapshot, e, n))
            throw new InvalidOperationException(Reason("snapshot-unsigned"));
        if (events.IsDefault) throw new InvalidOperationException(Reason("events-default"));

        var entityIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var ent in snapshot.Entities) entityIds.Add(ent.EntityId);

        foreach (var ev in events)
        {
            if (!WorldEventSigner.Verify(ev, e, n))
                throw new InvalidOperationException(Reason("event-unsigned"));
            if (!string.Equals(ev.RunId, snapshot.RunId, StringComparison.Ordinal))
                throw new InvalidOperationException(Reason("event-run-id-mismatch"));
            if (ev.AtTick != snapshot.TickIndex)
                throw new InvalidOperationException(Reason("event-tick-mismatch"));
            if (!entityIds.Contains(ev.TargetEntityId))
                throw new InvalidOperationException(Reason("event-target-missing"));
        }

        // Group events by target.
        var byTarget = new Dictionary<string, List<WorldEvent>>(StringComparer.Ordinal);
        foreach (var ev in events)
        {
            if (!byTarget.TryGetValue(ev.TargetEntityId, out var list))
                byTarget[ev.TargetEntityId] = list = new List<WorldEvent>();
            list.Add(ev);
        }

        var nextEntitiesBuilder = ImmutableArray.CreateBuilder<WorldEntity>(snapshot.Entities.Length);
        foreach (var ent in snapshot.Entities)
        {
            long newMood = ent.MoodMicro;
            var memBuilder = ent.Memory.ToBuilder();
            if (byTarget.TryGetValue(ent.EntityId, out var hits))
            {
                foreach (var ev in hits)
                {
                    newMood += ev.MoodDeltaMicro;
                    memBuilder.Add(new MemoryFragment(memBuilder.Count, ev.PayloadHashBlake2b));
                }
            }
            var nextEnt = WorldEntitySigner.Sign(
                WorldEntitySigner.Assemble(
                    ent.EntityId, ent.Kind, ent.AgeMicro + 1_000_000L, newMood, memBuilder.ToImmutable()),
                d, e, n);
            nextEntitiesBuilder.Add(nextEnt);
        }

        // Weather rotation: derive from (snapshot.StateHash + events merkle).
        var (eventsMerkle, _) = EventsMerkle(events);
        var weatherSeed = Blake2bHash.Hash(
            Encoding.UTF8.GetBytes(snapshot.StateHashBlake2b + "|" + eventsMerkle), 32).Digest;
        var kindIdx = weatherSeed[0] % WeatherCycle.Length;
        var nextWeather = new Weather(
            KindTag: WeatherCycle[kindIdx],
            IntensityMicro: 100_000L + (weatherSeed[1] * 10_000L),
            TempCMicro: 20_000_000L + (weatherSeed[2] * 50_000L) - 6_375_000L);

        var nextSnapshot = WorldStateSnapshotSigner.Sign(
            WorldStateSnapshotSigner.Assemble(
                snapshot.RunId, snapshot.TickIndex + 1, nextEntitiesBuilder.ToImmutable(), nextWeather, e, n),
            d, e, n);

        var receipt = SignReceipt(new WorldTickReceipt(
            Schema: WorldTickReceipt.SchemaTag,
            RunId: snapshot.RunId,
            FromTick: snapshot.TickIndex,
            ToTick: nextSnapshot.TickIndex,
            FromStateHashBlake2b: snapshot.StateHashBlake2b,
            ToStateHashBlake2b: nextSnapshot.StateHashBlake2b,
            EventsMerkleHashBlake2b: eventsMerkle,
            EventCount: events.Length,
            ReceiptHashBlake2b: "",
            SignatureHex: ""), d, e, n);

        return (nextSnapshot, receipt);
    }

    public static (string Merkle, int Count) EventsMerkle(ImmutableArray<WorldEvent> events)
    {
        if (events.IsDefault || events.Length == 0)
        {
            var emptyHash = Blake2bHash.Hash(Encoding.UTF8.GetBytes("world-events:0|"), 32).Digest;
            return (Convert.ToHexString(emptyHash), 0);
        }
        var sb = new StringBuilder();
        sb.Append("world-events:").Append(events.Length).Append('|');
        for (int i = 0; i < events.Length; i++)
        {
            if (i > 0) sb.Append('|');
            sb.Append(events[i].ReceiptHashBlake2b);
        }
        var bytes = Encoding.UTF8.GetBytes(sb.ToString());
        return (Convert.ToHexString(Blake2bHash.Hash(bytes, 32).Digest), events.Length);
    }

    public static byte[] CanonicalJson(WorldTickReceipt r)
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

    public static WorldTickReceipt SignReceipt(WorldTickReceipt r, BigInteger d, BigInteger e, BigInteger n)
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

    public static bool VerifyReceipt(WorldTickReceipt r, BigInteger eExp, BigInteger n)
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
