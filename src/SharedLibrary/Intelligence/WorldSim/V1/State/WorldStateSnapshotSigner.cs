// Bharat Cinema OS · E14.W2 — World state snapshot signer.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;
using SharedLibrary.Intelligence.WorldSim.V1.Entity;

namespace SharedLibrary.Intelligence.WorldSim.V1.State;

public static class WorldStateSnapshotSigner
{
    public const string Ns = "cinema.world.sim.state";

    public static WorldStateSnapshot Assemble(
        string runId,
        int tickIndex,
        ImmutableArray<WorldEntity> entities,
        Weather weather,
        BigInteger e,
        BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(runId);
        ArgumentNullException.ThrowIfNull(weather);
        if (string.IsNullOrEmpty(runId)) throw new InvalidOperationException(Reason("run-id-empty"));
        if (tickIndex < 0) throw new InvalidOperationException(Reason("tick-negative"));
        if (entities.IsDefault) throw new InvalidOperationException(Reason("entities-default"));
        if (entities.Length == 0) throw new InvalidOperationException(Reason("entities-empty"));
        if (string.IsNullOrEmpty(weather.KindTag)) throw new InvalidOperationException(Reason("weather-kind-empty"));
        if (weather.IntensityMicro < 0) throw new InvalidOperationException(Reason("weather-intensity-negative"));

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var ent in entities)
        {
            if (!WorldEntitySigner.Verify(ent, e, n))
                throw new InvalidOperationException(Reason("entity-unsigned"));
            if (!seen.Add(ent.EntityId))
                throw new InvalidOperationException(Reason("duplicate-entity-id"));
        }

        return new WorldStateSnapshot(
            Schema: WorldStateSnapshot.SchemaTag,
            RunId: runId,
            TickIndex: tickIndex,
            Entities: entities,
            Weather: weather,
            StateHashBlake2b: "",
            SignatureHex: "");
    }

    public static byte[] CanonicalJson(WorldStateSnapshot s)
    {
        ArgumentNullException.ThrowIfNull(s);
        var stripped = s with { StateHashBlake2b = "", SignatureHex = "" };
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

    public static WorldStateSnapshot Sign(WorldStateSnapshot s, BigInteger d, BigInteger e, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(s);
        var bytes = CanonicalJson(s);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return s with
        {
            StateHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(WorldStateSnapshot s, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(s);
        if (string.IsNullOrEmpty(s.StateHashBlake2b)) return false;
        if (string.IsNullOrEmpty(s.SignatureHex)) return false;
        if (s.Entities.IsDefault) return false;
        var bytes = CanonicalJson(s);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), s.StateHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + s.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
