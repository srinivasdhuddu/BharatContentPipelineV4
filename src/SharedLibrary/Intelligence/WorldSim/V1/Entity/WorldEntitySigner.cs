// Bharat Cinema OS · E14.W1 — World entity signer.
//
// Pure-static. Signs the world-entity blob (id, kind, age, mood,
// memory chain). Memory is a sequence of Blake2b digests in append
// order — represents the entity's accumulated experience.

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.WorldSim.V1.Entity;

public static class WorldEntitySigner
{
    public const string Ns = "cinema.world.sim.entity";

    public static WorldEntity Assemble(
        string entityId,
        string kind,
        long ageMicro,
        long moodMicro,
        ImmutableArray<MemoryFragment> memory)
    {
        ArgumentNullException.ThrowIfNull(entityId);
        ArgumentNullException.ThrowIfNull(kind);
        if (string.IsNullOrEmpty(entityId)) throw new InvalidOperationException(Reason("entity-id-empty"));
        if (string.IsNullOrEmpty(kind)) throw new InvalidOperationException(Reason("kind-empty"));
        if (ageMicro < 0) throw new InvalidOperationException(Reason("age-negative"));
        if (memory.IsDefault) throw new InvalidOperationException(Reason("memory-default"));

        for (int i = 0; i < memory.Length; i++)
        {
            var m = memory[i];
            if (m.IndexInEntity != i) throw new InvalidOperationException(Reason("memory-index-non-sequential"));
            if (string.IsNullOrEmpty(m.ContentHashBlake2b)) throw new InvalidOperationException(Reason("content-hash-empty"));
        }

        return new WorldEntity(entityId, kind, ageMicro, moodMicro, memory, "", "");
    }

    public static byte[] CanonicalJson(WorldEntity entity)
    {
        ArgumentNullException.ThrowIfNull(entity);
        var stripped = entity with { EntityHashBlake2b = "", SignatureHex = "" };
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

    public static WorldEntity Sign(WorldEntity entity, BigInteger d, BigInteger e, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(entity);
        var bytes = CanonicalJson(entity);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return entity with
        {
            EntityHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(WorldEntity entity, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(entity);
        if (string.IsNullOrEmpty(entity.EntityHashBlake2b)) return false;
        if (string.IsNullOrEmpty(entity.SignatureHex)) return false;
        if (entity.Memory.IsDefault) return false;
        var bytes = CanonicalJson(entity);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), entity.EntityHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + entity.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
