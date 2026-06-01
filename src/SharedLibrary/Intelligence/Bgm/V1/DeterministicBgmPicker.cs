// Bharat Cinema OS · Phase V · Deterministic BGM picker.
//
// Replaces non-deterministic `Random.Shared.Next(pool.Length)` selection
// at the two POC-blocking BGM-stack sites identified by Visible-Defects
// Census V2 (2026-05-30):
//
//   src/BgmService/Services/LocalMusicLibraryService.cs:67
//   src/BgmService/Controllers/BgmSelectController.cs:78
//
// Pure-static, deterministic, no IO. Given the same (sorted candidate
// pool, seed key) tuple it ALWAYS picks the same element. Replayable.
//
// Reason-trace Ns = "cinema.bgm.deterministic.picker".

namespace SharedLibrary.Intelligence.Bgm.V1;

using System;
using System.Buffers.Binary;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;

public static class DeterministicBgmPicker
{
    public const string Ns = "cinema.bgm.deterministic.picker";

    /// <summary>
    /// Deterministically select one element from a non-empty candidate
    /// pool using a seed key. Algorithm:
    ///   1. Candidate pool MUST already be sorted by the caller
    ///      (we re-sort defensively with OrdinalIgnoreCase to make the
    ///      seed → pick mapping insensitive to filesystem iteration order).
    ///   2. seed = Blake2b-256(UTF8(seedKey)).
    ///   3. index = BigEndian-UInt64(seed[0..8]) mod pool.Length.
    ///   4. return pool[index].
    /// </summary>
    public static string Pick(string[] sortedCandidates, string seedKey)
    {
        if (sortedCandidates is null) throw new ArgumentNullException(nameof(sortedCandidates));
        if (sortedCandidates.Length == 0)
            throw new InvalidOperationException(Reason("empty-pool"));
        if (string.IsNullOrEmpty(seedKey))
            throw new ArgumentException(Reason("empty-seed-key"), nameof(seedKey));

        // Defensive sort to make the result invariant to the order in which
        // the caller assembled the array (e.g. Directory.GetFiles iteration
        // order varies by filesystem and locale on Windows vs Linux).
        var pool = new string[sortedCandidates.Length];
        Array.Copy(sortedCandidates, pool, sortedCandidates.Length);
        Array.Sort(pool, StringComparer.OrdinalIgnoreCase);

        var seedBytes  = Encoding.UTF8.GetBytes(seedKey);
        var digest     = Blake2bHash.Hash(seedBytes, digestBytes: 32).Digest;
        var head8      = BinaryPrimitives.ReadUInt64BigEndian(digest.AsSpan(0, 8));
        var index      = (int)(head8 % (ulong)pool.Length);
        return pool[index];
    }

    /// <summary>
    /// Compose a seed key from request facets. All facets are lower-cased
    /// and joined with '|'. Null/empty facets become the literal "_".
    /// </summary>
    public static string SeedKey(params string?[] facets)
    {
        if (facets is null || facets.Length == 0)
            throw new ArgumentException(Reason("empty-facets"), nameof(facets));
        var sb = new StringBuilder();
        for (int i = 0; i < facets.Length; i++)
        {
            if (i > 0) sb.Append('|');
            var f = facets[i];
            sb.Append(string.IsNullOrEmpty(f) ? "_" : f!.ToLowerInvariant());
        }
        return sb.ToString();
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
