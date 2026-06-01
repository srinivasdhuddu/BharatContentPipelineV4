// Bharat Cinema OS - Phase D. Motif engine.
// Pure-static. Tensor + request -> deterministic 8-note symbolic
// motif. Scale chosen by dominant ENS axis; intervals seeded by a
// 64-bit splitmix64 over the canonical (request-hash | tensor-hash
// | seed) tuple. Reason-trace cinema.music.motif.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Cinema.V1.AdaptiveMusic;

public static class MotifEngineDeriver
{
    public const string Ns = "cinema.music.motif";

    // Scale degree offsets (semitones from root) for the seven church-modes
    // we route the ENS-dominant emotion to. Used as the symbolic pitch
    // alphabet; the motif picks notes from this alphabet via splitmix64.
    private static readonly int[] Ionian   = [0, 2, 4, 5, 7, 9, 11];
    private static readonly int[] Aeolian  = [0, 2, 3, 5, 7, 8, 10];
    private static readonly int[] Phrygian = [0, 1, 3, 5, 7, 8, 10];
    private static readonly int[] Locrian  = [0, 1, 3, 5, 6, 8, 10];
    private static readonly int[] Dorian   = [0, 2, 3, 5, 7, 9, 10];

    public static MotifEngineReceipt Derive(
        CinemaOsRequest request,
        EnsEmotionalTensor tensor,
        string embodimentId,
        string archetype,
        int seed)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(tensor);
        if (string.IsNullOrWhiteSpace(embodimentId)) throw new InvalidOperationException(Reason("embodiment-empty"));
        if (string.IsNullOrWhiteSpace(archetype))    throw new InvalidOperationException(Reason("archetype-empty"));
        if (string.IsNullOrEmpty(request.RequestHashBlake2b)) throw new InvalidOperationException(Reason("request-unsigned"));
        if (string.IsNullOrEmpty(tensor.TensorHashBlake2b))   throw new InvalidOperationException(Reason("tensor-unsigned"));

        (int[] scale, string scaleName) = PickScale(tensor);

        // Mix request hash + tensor hash + seed into a 64-bit splitmix state.
        ulong state = MixSeed(request.RequestHashBlake2b, tensor.TensorHashBlake2b, seed);

        const int NoteCount = 8;
        Span<int> intervals = stackalloc int[NoteCount];
        for (int i = 0; i < NoteCount; i++)
        {
            ulong r = NextU64(ref state);
            intervals[i] = scale[(int)(r % (ulong)scale.Length)];
        }

        var csv = new StringBuilder(NoteCount * 3);
        for (int i = 0; i < NoteCount; i++)
        {
            if (i > 0) csv.Append(',');
            csv.Append(intervals[i].ToString(CultureInfo.InvariantCulture));
        }

        double tempoBpm = 60.0 + Clamp01(tensor.Tension * 0.5 + tensor.WarPressure * 0.5) * 120.0;

        return new MotifEngineReceipt(
            Schema: MotifEngineReceipt.SchemaTag,
            JobId: request.JobId,
            EmbodimentId: embodimentId,
            Archetype: archetype,
            Seed: seed,
            RootMidi: 60,
            ScaleName: scaleName,
            IntervalsCsv: csv.ToString(),
            TempoBpm: tempoBpm,
            SourceTensorHashBlake2b: tensor.TensorHashBlake2b,
            SourceRequestHashBlake2b: request.RequestHashBlake2b,
            MotifHashBlake2b: "",
            SignatureHex: "");
    }

    private static (int[] scale, string name) PickScale(EnsEmotionalTensor t)
    {
        // Dominant emotion picks the scale; tie-break order is fixed for
        // determinism.
        double divinity = t.Divinity, grief = t.Grief, fear = t.Fear, war = t.WarPressure;
        double best = divinity; string name = "ionian"; int[] s = Ionian;
        if (grief > best) { best = grief; name = "aeolian"; s = Aeolian; }
        if (fear  > best) { best = fear;  name = "phrygian"; s = Phrygian; }
        if (war   > best) { best = war;   name = "locrian";  s = Locrian; }
        // If nothing rises above neutral 0.5, default to dorian.
        if (best <= 0.5) { name = "dorian"; s = Dorian; }
        return (s, name);
    }

    private static ulong MixSeed(string requestHashHex, string tensorHashHex, int seed)
    {
        // Fold the two 64-char hex hashes plus seed into a 64-bit state.
        ulong h = 1469598103934665603UL; // FNV offset
        unchecked
        {
            foreach (char c in requestHashHex) { h ^= c; h *= 1099511628211UL; }
            foreach (char c in tensorHashHex)  { h ^= c; h *= 1099511628211UL; }
            h ^= (ulong)(uint)seed;
            h *= 1099511628211UL;
        }
        if (h == 0) h = 0x9E3779B97F4A7C15UL;
        return h;
    }

    private static ulong NextU64(ref ulong state)
    {
        // splitmix64
        unchecked
        {
            state += 0x9E3779B97F4A7C15UL;
            ulong z = state;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }

    private static byte[] CanonicalJson(MotifEngineReceipt r)
    {
        var stripped = r with { MotifHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            NumberHandling = JsonNumberHandling.Strict,
            Converters = { new JsonStringEnumConverter() },
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    public static MotifEngineReceipt Sign(MotifEngineReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            MotifHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(MotifEngineReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.MotifHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.MotifHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    private static double Clamp01(double v) => v < 0 ? 0 : (v > 1 ? 1 : v);

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
