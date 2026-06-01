// Bharat Cinema OS · Tier 2.17 · Stream07 World/Narrative signer.
//
// Pure-static signer for narrative beats + world-state assembly.
// CharacterPressureField.Compute folds beat emotional charges per
// character into a deterministic mean pressure ∈ [-1,1]. World state
// pressure map is ordinal-sorted by character id; world hash chains
// over beat hashes.
//
// Ns "cinema.stream07.narrative".

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Stream07.V1;

public static class CharacterPressureField
{
    public const string Ns = "cinema.stream07.pressure-field";

    public static double Compute(IReadOnlyList<NarrativeBeat> beats, string characterId)
    {
        ArgumentNullException.ThrowIfNull(beats);
        if (string.IsNullOrEmpty(characterId))
            throw new InvalidOperationException(Reason("character-id-empty"));
        double sum = 0;
        var hits = 0;
        foreach (var beat in beats)
        {
            if (beat is null) throw new InvalidOperationException(Reason("beat-null"));
            for (var i = 0; i < beat.CharacterIds.Count; i++)
            {
                if (string.Equals(beat.CharacterIds[i], characterId, StringComparison.Ordinal))
                {
                    sum += beat.EmotionalCharge;
                    hits++;
                    break;
                }
            }
        }
        if (hits == 0) return 0.0;
        var mean = sum / hits;
        if (mean < CharacterPressureEntry.PressureMin) mean = CharacterPressureEntry.PressureMin;
        if (mean > CharacterPressureEntry.PressureMax) mean = CharacterPressureEntry.PressureMax;
        return mean;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}

public static class Stream07NarrativeSigner
{
    public const string Ns = "cinema.stream07.narrative";

    public static NarrativeBeat MintBeat(
        string beatId,
        StoryNode node,
        IReadOnlyList<string> characterIds,
        double emotionalCharge,
        string prevBeatHashBlake2b,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(characterIds);
        if (string.IsNullOrEmpty(beatId))
            throw new InvalidOperationException(Reason("beat-id-empty"));
        if (string.IsNullOrEmpty(node.StoryNodeId))
            throw new InvalidOperationException(Reason("story-node-empty"));
        if (characterIds.Count == 0)
            throw new InvalidOperationException(Reason("character-ids-empty"));
        if (emotionalCharge < NarrativeBeat.ChargeMin || emotionalCharge > NarrativeBeat.ChargeMax)
            throw new InvalidOperationException(Reason($"emotional-charge-out-of-range|{emotionalCharge}"));
        if (node.BeatIndex == 0 && !string.IsNullOrEmpty(prevBeatHashBlake2b))
            throw new InvalidOperationException(Reason("genesis-with-prev-hash"));
        if (node.BeatIndex > 0 && string.IsNullOrEmpty(prevBeatHashBlake2b))
            throw new InvalidOperationException(Reason("non-genesis-empty-prev-hash"));

        var sortedChars = characterIds.OrderBy(x => x, StringComparer.Ordinal).ToList();

        var draft = new NarrativeBeat(
            Schema:               NarrativeBeat.SchemaTag,
            BeatId:               beatId,
            StoryNodeId:          node.StoryNodeId,
            BeatIndex:            node.BeatIndex,
            CharacterIds:         sortedChars,
            EmotionalCharge:      emotionalCharge,
            PrevBeatHashBlake2b:  prevBeatHashBlake2b,
            BeatHashBlake2b:      "",
            SignatureHex:         "");

        var bytes = CanonicalJsonBeat(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            BeatHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex    = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static WorldState MintWorldState(
        string worldStateId,
        IReadOnlyList<NarrativeBeat> beats,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrEmpty(worldStateId))
            throw new InvalidOperationException(Reason("world-state-id-empty"));
        ArgumentNullException.ThrowIfNull(beats);
        if (beats.Count == 0)
            throw new InvalidOperationException(Reason("beats-empty"));

        for (var i = 0; i < beats.Count; i++)
        {
            var b = beats[i];
            if (b is null) throw new InvalidOperationException(Reason($"beat-null|pos-{i}"));
            if (b.BeatIndex != i)
                throw new InvalidOperationException(Reason($"beat-index-drift|pos-{i}|got-{b.BeatIndex}"));
            if (i == 0 && !string.IsNullOrEmpty(b.PrevBeatHashBlake2b))
                throw new InvalidOperationException(Reason("genesis-prev-nonempty"));
            if (i > 0 && !string.Equals(b.PrevBeatHashBlake2b, beats[i - 1].BeatHashBlake2b, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(Reason($"prev-hash-chain-broken|pos-{i}"));
            if (!VerifyBeat(b, eExp, n))
                throw new InvalidOperationException(Reason($"beat-sig-invalid|pos-{i}"));
        }

        var allCharacters = beats
            .SelectMany(b => b.CharacterIds)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(c => c, StringComparer.Ordinal)
            .ToList();

        var pressures = allCharacters
            .Select(c => new CharacterPressureEntry(c, CharacterPressureField.Compute(beats, c)))
            .ToList();

        var pressureKey  = string.Join("|", pressures.Select(p => $"{p.CharacterId}={p.Pressure.ToString("R", CultureInfo.InvariantCulture)}"));
        var pressureHash = Blake2bHash.Hash(Encoding.UTF8.GetBytes(pressureKey), 32);

        var draft = new WorldState(
            Schema:                 WorldState.SchemaTag,
            WorldStateId:           worldStateId,
            Beats:                  beats,
            BeatCount:              beats.Count,
            CharacterPressures:     pressures,
            CharacterCount:         pressures.Count,
            PressureMapHashBlake2b: Convert.ToHexString(pressureHash.Digest),
            WorldHashBlake2b:       "",
            SignatureHex:           "");

        var bytes = CanonicalJsonWorld(draft);
        var hash  = Blake2bHash.Hash(bytes, 32);
        var msg   = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig   = RsaModularSign.Sign(msg, d, n);
        return draft with
        {
            WorldHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex     = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool VerifyBeat(NarrativeBeat b, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(b);
        if (b.Schema != NarrativeBeat.SchemaTag) return false;
        if (b.EmotionalCharge < NarrativeBeat.ChargeMin || b.EmotionalCharge > NarrativeBeat.ChargeMax) return false;
        if (b.BeatIndex == 0 && !string.IsNullOrEmpty(b.PrevBeatHashBlake2b)) return false;
        if (b.BeatIndex > 0 && string.IsNullOrEmpty(b.PrevBeatHashBlake2b)) return false;
        if (string.IsNullOrEmpty(b.BeatHashBlake2b)) return false;
        if (string.IsNullOrEmpty(b.SignatureHex)) return false;
        for (var i = 1; i < b.CharacterIds.Count; i++)
            if (StringComparer.Ordinal.Compare(b.CharacterIds[i - 1], b.CharacterIds[i]) >= 0) return false;

        var bytes = CanonicalJsonBeat(b);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), b.BeatHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + b.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static bool VerifyWorldState(WorldState w, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(w);
        if (w.Schema != WorldState.SchemaTag) return false;
        if (w.BeatCount != w.Beats.Count) return false;
        if (w.CharacterCount != w.CharacterPressures.Count) return false;
        if (string.IsNullOrEmpty(w.WorldStateId)) return false;
        if (string.IsNullOrEmpty(w.PressureMapHashBlake2b)) return false;
        if (string.IsNullOrEmpty(w.WorldHashBlake2b)) return false;
        if (string.IsNullOrEmpty(w.SignatureHex)) return false;

        for (var i = 0; i < w.Beats.Count; i++)
        {
            if (w.Beats[i].BeatIndex != i) return false;
            if (i == 0 && !string.IsNullOrEmpty(w.Beats[i].PrevBeatHashBlake2b)) return false;
            if (i > 0 && !string.Equals(w.Beats[i].PrevBeatHashBlake2b, w.Beats[i - 1].BeatHashBlake2b, StringComparison.OrdinalIgnoreCase))
                return false;
            if (!VerifyBeat(w.Beats[i], eExp, n)) return false;
        }
        for (var i = 1; i < w.CharacterPressures.Count; i++)
            if (StringComparer.Ordinal.Compare(w.CharacterPressures[i - 1].CharacterId, w.CharacterPressures[i].CharacterId) >= 0)
                return false;

        var pressureKey  = string.Join("|", w.CharacterPressures.Select(p => $"{p.CharacterId}={p.Pressure.ToString("R", CultureInfo.InvariantCulture)}"));
        var pressureHash = Blake2bHash.Hash(Encoding.UTF8.GetBytes(pressureKey), 32);
        if (!string.Equals(Convert.ToHexString(pressureHash.Digest), w.PressureMapHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;

        var bytes = CanonicalJsonWorld(w);
        var hash  = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), w.WorldHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + w.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";

    private static byte[] CanonicalJsonBeat(NarrativeBeat b)
    {
        var stripped = b with { BeatHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped);
        return ms.ToArray();
    }

    private static byte[] CanonicalJsonWorld(WorldState w)
    {
        var stripped = w with { WorldHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var wr = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(wr, stripped);
        return ms.ToArray();
    }
}
