// Bharat Cinema OS · N13 sub-step N13.6 · CasShaderEvaluator.
//
// Pure-static deterministic evaluation kernel. Same
// (signed material, nativity, seed) ⇒ byte-identical
// HighlightIntensityHashBlake2b (G-CAS1).
//
// Per sample i=0..63:
//   digest = Blake2b(materialHashAscii || 0x00 ||
//                    nativityLaneAscii || 0x00 ||
//                    seedBE8 || iBE4 || alphaBE4 ||
//                    betaBE4 || rotBE4)
// First 8 bytes of each digest concatenated → 512 bytes →
// HighlightIntensityHashBlake2b = Blake2b over that buffer.

using System;
using System.Globalization;
using System.IO;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Cas.V1.Shader;

public static class CasShaderEvaluator
{
    public const string Ns          = "cinema.cas.shader";
    public const int    SampleCount = 64;

    public static CasShaderEvaluation Evaluate(
        CasMaterial signedMaterial,
        string      nativityLane,
        long        seed)
    {
        ArgumentNullException.ThrowIfNull(signedMaterial);
        if (string.IsNullOrWhiteSpace(nativityLane))
            throw new InvalidOperationException(Reason("nativity-lane-empty"));
        if (!CasNativityLanes.IsLane(nativityLane))
            throw new InvalidOperationException(Reason("nativity-lane-not-in-catalogue"));
        if (string.IsNullOrEmpty(signedMaterial.MaterialHashBlake2b) ||
            string.IsNullOrEmpty(signedMaterial.SignatureHex))
            throw new InvalidOperationException(Reason("material-unsigned"));

        bool fallback;
        int alphaBp, betaBp, rotMilli;
        if (CasMaterialSigner.TryLookupTerm(signedMaterial.AnisotropyTermsCsv, nativityLane,
                out alphaBp, out betaBp, out rotMilli))
        {
            fallback = false;
        }
        else
        {
            alphaBp  = 10000;
            betaBp   = 10000;
            rotMilli = 0;
            fallback = true;
        }

        // Build the 512-byte accumulator: 64 × first-8-bytes per sample digest.
        var accumulator = new byte[SampleCount * 8];
        for (var i = 0; i < SampleCount; i++)
        {
            var digest = DeriveSampleDigest(signedMaterial.MaterialHashBlake2b, nativityLane,
                                            seed, i, alphaBp, betaBp, rotMilli);
            Buffer.BlockCopy(digest, 0, accumulator, i * 8, 8);
        }
        var highlight = Convert.ToHexString(Blake2bHash.Hash(accumulator, 32).Digest);

        var reason = string.Format(CultureInfo.InvariantCulture,
            "cas-nativity={0};cas-alpha-bp={1};cas-beta-bp={2};cas-rot-milli={3};cas-fallback={4}",
            nativityLane, alphaBp, betaBp, rotMilli, fallback ? "true" : "false");

        return CasShaderEvaluationSigner.Assemble(
            materialHashBlake2b:           signedMaterial.MaterialHashBlake2b,
            nativityLane:                  nativityLane,
            seed:                          seed,
            sampleCount:                   SampleCount,
            reasonTraceCsv:                reason,
            highlightIntensityHashBlake2b: highlight);
    }

    private static byte[] DeriveSampleDigest(
        string materialHashAscii,
        string nativityLaneAscii,
        long   seed,
        int    sampleIndex,
        int    alphaBp,
        int    betaBp,
        int    rotMilli)
    {
        using var ms = new MemoryStream();
        for (var i = 0; i < materialHashAscii.Length; i++) ms.WriteByte((byte)materialHashAscii[i]);
        ms.WriteByte(0x00);
        for (var i = 0; i < nativityLaneAscii.Length; i++) ms.WriteByte((byte)nativityLaneAscii[i]);
        ms.WriteByte(0x00);
        WriteBE8(ms, seed);
        WriteBE4(ms, sampleIndex);
        WriteBE4(ms, alphaBp);
        WriteBE4(ms, betaBp);
        WriteBE4(ms, rotMilli);
        return Blake2bHash.Hash(ms.ToArray(), 32).Digest;
    }

    private static void WriteBE4(MemoryStream ms, int v)
    {
        ms.WriteByte((byte)((v >> 24) & 0xFF));
        ms.WriteByte((byte)((v >> 16) & 0xFF));
        ms.WriteByte((byte)((v >>  8) & 0xFF));
        ms.WriteByte((byte)( v        & 0xFF));
    }

    private static void WriteBE8(MemoryStream ms, long v)
    {
        ms.WriteByte((byte)((v >> 56) & 0xFF));
        ms.WriteByte((byte)((v >> 48) & 0xFF));
        ms.WriteByte((byte)((v >> 40) & 0xFF));
        ms.WriteByte((byte)((v >> 32) & 0xFF));
        ms.WriteByte((byte)((v >> 24) & 0xFF));
        ms.WriteByte((byte)((v >> 16) & 0xFF));
        ms.WriteByte((byte)((v >>  8) & 0xFF));
        ms.WriteByte((byte)( v        & 0xFF));
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
