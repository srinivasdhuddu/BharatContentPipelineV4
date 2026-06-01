// BCOS-D9 — CharacterBakeLocker (I-6 made real).
//
// Once a character's face+rig+LoRA passes brother review (one time), the
// bake is frozen forever. Every future shot pulls the locked seed. No
// drift across 30 min.
//
// Signature uses the same textbook RSA + Blake2b-256 primitives as
// RecipeSigner, with the charter fixture key triple
//   D = 2753, E = 17, N = 3233.
// Canonical bytes are produced from a strictly-ordered text form so two
// runs produce byte-equal bytes (no JSON property-ordering surprises).
//
// Reason namespace: "VL.cog.dir.asset.character".
// Charter: sealed records, primary-ctor only, no body validators,
//          pure-static logic, deterministic, no IO, no time
//          (timestamps are explicit fields).

using System.Globalization;
using System.Numerics;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Director;

/// <summary>Immutable lock of a character bake. Signed; never mutated after Lock.</summary>
public sealed record CharacterBakeLock(
    string CharacterId,
    long FaceSeed,
    string LoraWeightsHash,
    string RigBlendHash,
    DateTimeOffset LockedAtUtc,
    string ContentHashHex,
    string SignatureHex);

/// <summary>Inputs to <see cref="CharacterBakeLocker.Lock"/>.</summary>
public sealed record CharacterBakeLockRequest(
    string CharacterId,
    long FaceSeed,
    string LoraWeightsHash,
    string RigBlendHash,
    DateTimeOffset LockedAtUtc);

/// <summary>Per-character router resolution.</summary>
public sealed record CharacterRouteEntry(
    string CharacterId,
    bool Resolved,
    CharacterBakeLock? Lock,
    string Reason);

/// <summary>Aggregated router outcome over a shot's <c>Characters[]</c>.</summary>
public sealed record CharacterRouteOutcome(
    bool Ok,
    IReadOnlyList<CharacterRouteEntry> Entries,
    string? Refusal);

/// <summary>Read-only store contract. D11 ships the signed-JSON persistent impl.</summary>
public interface ICharacterBakeStore
{
    CharacterBakeLock? TryGet(string characterId);
}

/// <summary>Pure-static Lock + Verify + Route, mirroring RecipeSigner pattern.</summary>
public static class CharacterBakeLocker
{
    private const string Ns = "VL.cog.dir.asset.character";

    /// <summary>Charter fixture private exponent.</summary>
    public static readonly BigInteger FixtureD = new(2753);
    /// <summary>Charter fixture public exponent.</summary>
    public static readonly BigInteger FixtureE = new(17);
    /// <summary>Charter fixture modulus.</summary>
    public static readonly BigInteger FixtureN = new(3233);

    /// <summary>Canonical bytes hashed and signed. Strict pipe-delimited ordering.</summary>
    public static byte[] CanonicalBytes(
        string characterId, long faceSeed,
        string loraWeightsHash, string rigBlendHash,
        DateTimeOffset lockedAtUtc)
    {
        var text = string.Create(CultureInfo.InvariantCulture,
            $"v1|{characterId}|{faceSeed}|{loraWeightsHash}|{rigBlendHash}|{lockedAtUtc.UtcDateTime:O}");
        return Encoding.UTF8.GetBytes(text);
    }

    /// <summary>Sign one lock with the supplied (d, n). Pure; deterministic.</summary>
    public static CharacterBakeLock Lock(CharacterBakeLockRequest req, BigInteger d, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(req);
        var bytes  = CanonicalBytes(req.CharacterId, req.FaceSeed,
            req.LoraWeightsHash, req.RigBlendHash, req.LockedAtUtc);
        var digest = Blake2bHash.Hash(bytes, 32);

        var sb = new StringBuilder(64);
        foreach (var b in digest.Digest) sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
        var hashHex = sb.ToString();

        var msg = new BigInteger(digest.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        var sigHex = sig.ToString("X", CultureInfo.InvariantCulture);

        return new CharacterBakeLock(
            CharacterId:    req.CharacterId,
            FaceSeed:       req.FaceSeed,
            LoraWeightsHash: req.LoraWeightsHash,
            RigBlendHash:    req.RigBlendHash,
            LockedAtUtc:     req.LockedAtUtc,
            ContentHashHex:  hashHex,
            SignatureHex:    sigHex);
    }

    /// <summary>Sign with the charter fixture triple (D=2753, E=17, N=3233).</summary>
    public static CharacterBakeLock LockWithFixture(CharacterBakeLockRequest req)
        => Lock(req, FixtureD, FixtureN);

    /// <summary>Verify (e, n) recovers the canonical digest residue.</summary>
    public static bool Verify(CharacterBakeLock @lock, BigInteger e, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(@lock);
        if (string.IsNullOrEmpty(@lock.ContentHashHex)) return false;
        if (string.IsNullOrEmpty(@lock.SignatureHex)) return false;

        var bytes  = CanonicalBytes(@lock.CharacterId, @lock.FaceSeed,
            @lock.LoraWeightsHash, @lock.RigBlendHash, @lock.LockedAtUtc);
        var digest = Blake2bHash.Hash(bytes, 32);

        var sb = new StringBuilder(64);
        foreach (var b in digest.Digest) sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
        if (!string.Equals(sb.ToString(), @lock.ContentHashHex, StringComparison.OrdinalIgnoreCase))
            return false;

        var expectedMsg = new BigInteger(digest.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = BigInteger.Parse("0" + @lock.SignatureHex,
            NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var recovered = BigInteger.ModPow(sig, e, n);
        return recovered == expectedMsg;
    }

    /// <summary>Verify with the charter fixture triple.</summary>
    public static bool VerifyWithFixture(CharacterBakeLock @lock)
        => Verify(@lock, FixtureE, FixtureN);
}

/// <summary>Pure-static router that resolves a shot's character list to locks.</summary>
public static class CharacterBakeRouter
{
    private const string Ns = "VL.cog.dir.asset.character";

    /// <summary>Route one shot's characters. Refuses loudly on missing or tampered locks.</summary>
    public static CharacterRouteOutcome Route(
        IReadOnlyList<string> characters,
        ICharacterBakeStore store,
        string shotId)
    {
        ArgumentNullException.ThrowIfNull(characters);
        ArgumentNullException.ThrowIfNull(store);
        var shot = shotId ?? string.Empty;

        var entries = new List<CharacterRouteEntry>(characters.Count);
        string? refusal = null;

        foreach (var id in characters)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                var r = string.Format(CultureInfo.InvariantCulture,
                    "{0}|refuse:empty-character-id:{1}", Ns, shot);
                entries.Add(new CharacterRouteEntry(id ?? "", false, null, r));
                refusal ??= r;
                continue;
            }

            var @lock = store.TryGet(id);
            if (@lock is null)
            {
                var r = string.Format(CultureInfo.InvariantCulture,
                    "{0}|refuse:missing-lock:{1}:{2}", Ns, id, shot);
                entries.Add(new CharacterRouteEntry(id, false, null, r));
                refusal ??= r;
                continue;
            }

            if (!CharacterBakeLocker.VerifyWithFixture(@lock))
            {
                var r = string.Format(CultureInfo.InvariantCulture,
                    "{0}|refuse:signature-tamper:{1}:{2}", Ns, id, shot);
                entries.Add(new CharacterRouteEntry(id, false, null, r));
                refusal ??= r;
                continue;
            }

            entries.Add(new CharacterRouteEntry(
                id, true, @lock,
                string.Format(CultureInfo.InvariantCulture,
                    "{0}|resolved:{1}:{2}:{3}", Ns, id, @lock.ContentHashHex, shot)));
        }

        return new CharacterRouteOutcome(
            Ok:      refusal is null,
            Entries: entries,
            Refusal: refusal);
    }
}

/// <summary>In-memory store for tests and the journey runtime warm cache.</summary>
public sealed class InMemoryCharacterBakeStore : ICharacterBakeStore
{
    private readonly Dictionary<string, CharacterBakeLock> _byId;

    public InMemoryCharacterBakeStore(IEnumerable<CharacterBakeLock>? seed = null)
    {
        _byId = new Dictionary<string, CharacterBakeLock>(StringComparer.Ordinal);
        if (seed is null) return;
        foreach (var l in seed) _byId[l.CharacterId] = l;
    }

    public CharacterBakeLock? TryGet(string characterId)
        => _byId.TryGetValue(characterId, out var l) ? l : null;
}
