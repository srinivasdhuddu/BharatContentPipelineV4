// Bharat Master P0c — Pillar Pcr · WorldStateLedger pure-static service.
//
// Per audit Section 9.6: append-only ledger of WorldStateTransition
// records, ordered by scene-id ingestion. Replay-deterministic:
//   * same input transitions in same order -> same canonical JSON
//   * same canonical JSON -> same Blake2b-256 -> same RSA signature
//
// Service is pure-static + stateless (Lock-Practice Charter rule #7).
// All "state" lives in the caller-supplied ImmutableArray; this class
// only computes things.
//
// Reason-trace namespace: cinema.pcr.world_state.
//
// Honest verdict (charter rule #12): this ledger primitive is the
// CONTRACT layer. The asset library side (audit §9.6 verify-monday:
// bpy.context.preferences.filepaths.asset_libraries API) is wired in
// by compose_cinematic_scene.py at runtime — out of scope for this
// pure-static C# service.

using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace CinemaOS.Pcr;

/// <summary>
/// Pillar Pcr · pure-static append-only ledger of
/// <see cref="WorldStateTransition"/> records.
///
/// Workflow:
///   1. Caller maintains an <see cref="ImmutableArray{T}"/> of transitions.
///   2. On each new scene, calls <see cref="Append"/> -> new array.
///   3. Calls <see cref="CanonicalJson"/> + <see cref="Sha256Hex"/> /
///      <see cref="Blake2bHex"/> to derive the ledger hash for the
///      manifest's <c>worldStateLedgerSha</c> field.
///
/// Determinism contract: <see cref="CanonicalJson"/> uses invariant
/// culture, UTF-8 no-BOM, no whitespace, stable property order. Two
/// runs of the same job produce byte-equal canonical JSON.
/// </summary>
public static class WorldStateLedger
{
    private const string Ns = "cinema.pcr.world_state";

    /// <summary>
    /// Append a transition to a ledger. Returns the new ledger; the
    /// input array is unchanged.
    /// </summary>
    public static ImmutableArray<WorldStateTransition> Append(
        ImmutableArray<WorldStateTransition> ledger,
        WorldStateTransition transition)
    {
        return ledger.IsDefault
            ? ImmutableArray.Create(transition)
            : ledger.Add(transition);
    }

    /// <summary>
    /// Resolve the latest world-state asset sha given a starting prior
    /// sha. Walks the ledger in append order, validating that each
    /// transition's <see cref="WorldStateTransition.PriorStateAssetSha"/>
    /// matches the running cursor. Returns <c>null</c> reason when the
    /// chain is broken (caller must treat that as phase-red).
    /// </summary>
    public static (string? NewSha, string Reason) ResolveLatest(
        ImmutableArray<WorldStateTransition> ledger,
        string genesisSha)
    {
        if (ledger.IsDefaultOrEmpty)
        {
            return (genesisSha, $"{Ns}.empty.genesis={Truncate(genesisSha)}");
        }
        var cursor = genesisSha;
        for (var i = 0; i < ledger.Length; i++)
        {
            var t = ledger[i];
            if (!string.Equals(t.PriorStateAssetSha, cursor,
                StringComparison.OrdinalIgnoreCase))
            {
                return (null,
                    $"{Ns}.broken_chain.idx={i}.expected={Truncate(cursor)}." +
                    $"actual={Truncate(t.PriorStateAssetSha)}");
            }
            cursor = t.NewStateAssetSha;
        }
        return (cursor,
            $"{Ns}.resolved.len={ledger.Length}.tip={Truncate(cursor)}");
    }

    /// <summary>
    /// Canonical JSON encoding of an entire ledger. Deterministic UTF-8
    /// bytes — mirrors RecipeSigner.CanonicalJson for the slideshow
    /// recipe family.
    /// </summary>
    public static byte[] CanonicalJson(ImmutableArray<WorldStateTransition> ledger)
    {
        var arr = ledger.IsDefault
            ? ImmutableArray<WorldStateTransition>.Empty
            : ledger;
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DictionaryKeyPolicy = JsonNamingPolicy.CamelCase,
            NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions
        {
            Indented = false, SkipValidation = false,
        }))
        {
            JsonSerializer.Serialize(w, arr, opts);
        }
        return ms.ToArray();
    }

    /// <summary>Blake2b-256 hex of the ledger's canonical JSON.</summary>
    public static string Blake2bHex(ImmutableArray<WorldStateTransition> ledger)
    {
        var bytes = CanonicalJson(ledger);
        var hash = Blake2bHash.Hash(bytes, 32);
        return Convert.ToHexString(hash.Digest);
    }

    /// <summary>
    /// Textbook-RSA signature over the canonical-JSON Blake2b digest.
    /// Mirrors <see cref="SharedLibrary.Slideshow.RecipeSigner.Sign"/> so
    /// the same fixture triple (D=2753, E=17, N=3233) round-trips.
    /// </summary>
    public static string SignHex(
        ImmutableArray<WorldStateTransition> ledger,
        BigInteger d,
        BigInteger n)
    {
        var bytes = CanonicalJson(ledger);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return sig.ToString("X", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Verify a previously generated signature against a ledger. Returns
    /// <c>true</c> iff the textbook-RSA verification recovers the
    /// canonical-JSON Blake2b digest modulo <paramref name="n"/>.
    /// </summary>
    public static bool VerifyHex(
        ImmutableArray<WorldStateTransition> ledger,
        string signatureHex,
        BigInteger eExp,
        BigInteger n)
    {
        if (string.IsNullOrEmpty(signatureHex)) return false;
        var bytes = CanonicalJson(ledger);
        var hash = Blake2bHash.Hash(bytes, 32);
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = BigInteger.Parse(
            "0" + signatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var recovered = BigInteger.ModPow(sig, eExp, n);
        return recovered == expected;
    }

    private static string Truncate(string? s) =>
        string.IsNullOrEmpty(s) ? "<null>" :
        (s.Length <= 12 ? s : s.Substring(0, 12) + "...");
}
