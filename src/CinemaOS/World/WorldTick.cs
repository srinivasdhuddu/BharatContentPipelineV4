// Bharat Master P0g — Pillar World · WorldTick (Reality Tick).
//
// One cinematic beat forward. Pure-static; given a WorldTickInput
// (current emotional field, symbol tags, gravity bindings, prior
// gravity field, prior ledger, mutations), Advance produces:
//   1. Symbol tags projected onto the field (P0f handoff).
//   2. Field propagated one step (P0e handoff).
//   3. Gravity deposited from the bound cells, then decayed.
//   4. A new WorldStateTransition appended to the ledger (P0c handoff).
//
// All four outputs flow out as one signed bundle so downstream layers
// (Attention Camera P0h, Reflective Pass P0k) can fingerprint reality
// at this tick with a single hash.
//
// Pure-static + stateless (charter #7). Ns = "cinema.world.tick"
// echoed in every reason string (charter #5). Same input → byte-equal
// canonical JSON → identical Blake2b → identical RSA signature.
//
// Honest scope (charter #12): "advance" is a single beat. Multi-tick
// causal arc (story-arc gravity, momentum) is layer 6 / Cinematic
// Gravity Tensor — P0h.

using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using CinemaOS.Field;
using CinemaOS.Pcr;
using CinemaOS.Symbol;
using SharedLibrary.Intelligence.VideoLab;

namespace CinemaOS.World;

/// <summary>
/// Pillar World · pure-static Reality-Tick orchestrator.
/// </summary>
public static class WorldTick
{
    private const string Ns = "cinema.world.tick";

    /// <summary>
    /// Advance the world one cinematic beat. Pure; never mutates the
    /// input record. Returns a <see cref="WorldTickOutput"/> bundle.
    /// </summary>
    public static WorldTickOutput Advance(WorldTickInput input)
    {
        // 1. Symbol-tag projection onto the field.
        var (afterSymbols, symReason) = SymbolLexicon.Apply(
            input.Field,
            input.SymbolTags.IsDefault
                ? ImmutableArray<SymbolTag>.Empty
                : input.SymbolTags);

        // 2. Field diffusion one step.
        var (afterPropagate, propReason) = EmotionalFieldSolver.Propagate(afterSymbols);

        // 3. Gravity deposit from each binding, then decay.
        var gravity = input.PriorGravity ?? MemoryGravityMap.Empty();
        var bindings = input.GravityBindings.IsDefault
            ? ImmutableArray<(string, string)>.Empty
            : input.GravityBindings;
        var depositCount = 0;
        var depositMiss = 0;
        for (var i = 0; i < bindings.Length; i++)
        {
            var (target, cellId) = bindings[i];
            var (next, gReason) = MemoryGravityMap.Deposit(
                gravity, target, afterPropagate, cellId, contribution: 0.25, input.SceneId);
            gravity = next;
            if (gReason.Contains(".miss.", StringComparison.Ordinal))
            {
                depositMiss++;
            }
            else if (gReason.Contains(".deposit.target=", StringComparison.Ordinal))
            {
                depositCount++;
            }
        }
        var (decayed, decayReason) = MemoryGravityMap.Decay(gravity, decay: 0.05);

        // 4. Append world-state transition to the ledger.
        var ledger = input.PriorLedger.IsDefault
            ? ImmutableArray<WorldStateTransition>.Empty
            : input.PriorLedger;
        var transition = new WorldStateTransition(
            SceneId: input.SceneId,
            Timestamp: input.Timestamp,
            Mutations: input.Mutations.IsDefault
                ? ImmutableArray<Mutation>.Empty
                : input.Mutations,
            PriorStateAssetSha: input.PriorStateAssetSha,
            NewStateAssetSha: input.NewStateAssetSha,
            Reason: $"{Ns}.transition.scene={input.SceneId}");
        var nextLedger = WorldStateLedger.Append(ledger, transition);

        var reason =
            $"{Ns}.advance.scene={input.SceneId}." +
            $"sym=({symReason})." +
            $"prop=({propReason})." +
            $"grav.hits={depositCount}.miss={depositMiss}." +
            $"decay=({decayReason})." +
            $"ledger.len={nextLedger.Length}";
        return new WorldTickOutput(
            Field: afterPropagate,
            Gravity: decayed,
            Ledger: nextLedger,
            Reason: reason);
    }

    /// <summary>
    /// Canonical JSON encoding of the output bundle. Used for
    /// downstream signing — the Attention Camera and Reflective Pass
    /// fingerprint a film by hashing the per-tick bundle hash chain.
    /// </summary>
    public static byte[] CanonicalJson(WorldTickOutput output)
    {
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DictionaryKeyPolicy = JsonNamingPolicy.CamelCase,
            NumberHandling =
                System.Text.Json.Serialization.JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions
        {
            Indented = false, SkipValidation = false,
        }))
        {
            JsonSerializer.Serialize(w, output, opts);
        }
        return ms.ToArray();
    }

    /// <summary>Blake2b-256 hex of the output bundle's canonical JSON.</summary>
    public static string Blake2bHex(WorldTickOutput output)
    {
        var hash = Blake2bHash.Hash(CanonicalJson(output), 32);
        return Convert.ToHexString(hash.Digest);
    }

    /// <summary>
    /// Textbook-RSA signature over the bundle digest, fixture triple
    /// (D=2753, E=17, N=3233).
    /// </summary>
    public static string SignHex(WorldTickOutput output, BigInteger d, BigInteger n)
    {
        var hash = Blake2bHash.Hash(CanonicalJson(output), 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return sig.ToString("X", CultureInfo.InvariantCulture);
    }

    /// <summary>Verify a previously generated bundle signature.</summary>
    public static bool VerifyHex(
        WorldTickOutput output, string signatureHex, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrEmpty(signatureHex)) return false;
        var hash = Blake2bHash.Hash(CanonicalJson(output), 32);
        var expected = new BigInteger(
            hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = BigInteger.Parse(
            "0" + signatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var recovered = BigInteger.ModPow(sig, eExp, n);
        return recovered == expected;
    }
}
