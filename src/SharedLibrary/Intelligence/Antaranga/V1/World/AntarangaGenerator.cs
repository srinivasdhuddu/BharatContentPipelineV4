// Bharat Cinema OS · N10 sub-step N10.7 · AntarangaGenerator.
//
// Pure-static deterministic derivation of an Antaranga scene from
// a signed ResonanceState. v0: GeometryGeneratorHash is Blake2b
// over deterministic motif bytes — the replay contract is honest;
// the geometry is a placeholder for the real procedural generator.
//
// Charter Rule 13: StepCount + EntityCount + LightingMotifCsv only.

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Antaranga.V1.World;

public static class AntarangaGenerator
{
    public const string Ns        = "cinema.antaranga";
    public const int    StepCount = 60;

    public static AntarangaScene Derive(
        ResonanceState resonance,
        string         nativityLane,
        long           seed)
    {
        ArgumentNullException.ThrowIfNull(resonance);
        if (string.IsNullOrEmpty(resonance.StateHashBlake2b))
            throw new InvalidOperationException(Reason("resonance-unsigned"));
        if (string.IsNullOrWhiteSpace(nativityLane))
            throw new InvalidOperationException(Reason("nativity-lane-empty"));

        var entityCount = ResonanceStateSigner.RelationshipCount(resonance.RelationshipsCsv);

        var prefix = BuildPrefix(resonance.StateHashBlake2b, nativityLane, seed);

        var motifs       = new string[StepCount];
        var allMotifBytes = new byte[StepCount * 4];
        for (var step = 0; step < StepCount; step++)
        {
            var digest = StepDigest(prefix, step);
            Buffer.BlockCopy(digest, 0, allMotifBytes, step * 4, 4);
            motifs[step] = Convert.ToHexString(digest, 0, 4);
        }
        var lightingMotifCsv = string.Join(";", motifs);

        // Geometry generator hash binds resonance + lane + seed + step/entity counts + all motifs.
        var ggInput = new List<byte>(prefix.Length + 8 + allMotifBytes.Length);
        ggInput.AddRange(prefix);
        var stepBE   = new byte[4]; BinaryPrimitives.WriteInt32BigEndian(stepBE,   StepCount);
        var entityBE = new byte[4]; BinaryPrimitives.WriteInt32BigEndian(entityBE, entityCount);
        ggInput.AddRange(stepBE);
        ggInput.AddRange(entityBE);
        ggInput.AddRange(allMotifBytes);
        var ggHash = Convert.ToHexString(Blake2bHash.Hash(ggInput.ToArray(), 32).Digest);

        return AntarangaSceneSigner.Assemble(
            parentSoulRef:                resonance.SoulId,
            resonanceHashBlake2b:         resonance.StateHashBlake2b,
            nativityLane:                 nativityLane,
            seed:                         seed,
            stepCount:                    StepCount,
            entityCount:                  entityCount,
            lightingMotifCsv:             lightingMotifCsv,
            geometryGeneratorHashBlake2b: ggHash);
    }

    private static byte[] BuildPrefix(string resonanceHash, string nativityLane, long seed)
    {
        var seedBE = new byte[8]; BinaryPrimitives.WriteInt64BigEndian(seedBE, seed);
        var list = new List<byte>(resonanceHash.Length + nativityLane.Length + 10);
        list.AddRange(Encoding.ASCII.GetBytes(resonanceHash));
        list.Add(0x00);
        list.AddRange(Encoding.ASCII.GetBytes(nativityLane));
        list.Add(0x00);
        list.AddRange(seedBE);
        return list.ToArray();
    }

    private static byte[] StepDigest(byte[] prefix, int step)
    {
        var input = new byte[prefix.Length + 4];
        Buffer.BlockCopy(prefix, 0, input, 0, prefix.Length);
        BinaryPrimitives.WriteInt32BigEndian(input.AsSpan(prefix.Length, 4), step);
        return Blake2bHash.Hash(input, 32).Digest;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
