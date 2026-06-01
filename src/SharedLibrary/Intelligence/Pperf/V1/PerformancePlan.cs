// Bharat Cinema OS - Phase E3.1 - PerformancePlan.
//
// PCDU Performance node binding (character, world, beat). Parents
// the signed character & environment recipes; payload embeds:
//   * beat tensor canonical JSON,
//   * walk cycle frames blake2b,
//   * camera grammar keyframes blake2b,
//   * frame count.
//
// Reason-trace Ns = "rcos.pperf.plan".

namespace SharedLibrary.Intelligence.Pperf.V1;

using System.Globalization;
using System.Numerics;
using SharedLibrary.Intelligence.Pae.V1;
using SharedLibrary.Intelligence.Pcdu.V1;
using SharedLibrary.Intelligence.Penv.V1;
using SharedLibrary.Intelligence.VideoLab;

public static class PerformancePlan
{
    public const string Ns = "rcos.pperf.plan";
    public const string SchemaTag = "rcos.pperf.plan.v1";

    public static (PcduNode Node, System.Collections.Generic.IReadOnlyList<WalkCycleFrame> Walk,
                   System.Collections.Generic.IReadOnlyList<CameraKeyframe> Camera) Mint(
        PcduNode character, HumanoidProportions cp,
        PcduNode environment, BattlefieldProportions ep,
        BeatTensor beat, long seed,
        BigInteger d, BigInteger eExp, BigInteger n,
        int frameCount = 48)
    {
        if (character.Kind != PcduKind.Character)
            throw new System.ArgumentException("character parent must be PcduKind.Character", nameof(character));
        if (environment.Kind != PcduKind.World)
            throw new System.ArgumentException("environment parent must be PcduKind.World", nameof(environment));

        var walk = WalkCycleKernel.Derive(cp, beat, seed, frameCount);
        var cam = CameraGrammarKernel.Derive(beat, ep, frameCount);
        var walkJson = WalkCycleKernel.CanonicalJson(walk);
        var camJson = CameraGrammarKernel.CanonicalJson(cam);
        var walkHash = ToHex(Blake2bHash.Hash(System.Text.Encoding.UTF8.GetBytes(walkJson), 32).Digest);
        var camHash  = ToHex(Blake2bHash.Hash(System.Text.Encoding.UTF8.GetBytes(camJson),  32).Digest);

        var inv = CultureInfo.InvariantCulture;
        var payload = "{"
            + "\"schema\":\"" + SchemaTag + "\","
            + "\"beat\":" + beat.ToCanonicalJson() + ","
            + "\"seed\":" + seed.ToString(inv) + ","
            + "\"frames\":" + frameCount.ToString(inv) + ","
            + "\"walkHashBlake2b\":\"" + walkHash + "\","
            + "\"cameraHashBlake2b\":\"" + camHash + "\""
            + "}";
        var reasonTail = $"intent={beat.Intent}|seed={seed.ToString(inv)}|frames={frameCount.ToString(inv)}|walk={walkHash}|cam={camHash}";
        var node = PcduSigner.Mint(
            PcduKind.Performance,
            new[] { character.NodeId, environment.NodeId },
            payload, reasonTail, d, eExp, n);
        return (node, walk, cam);
    }

    private static string ToHex(byte[] b)
    {
        var c = new char[b.Length * 2];
        const string h = "0123456789abcdef";
        for (int i = 0; i < b.Length; i++)
        {
            c[i*2]   = h[b[i] >> 4];
            c[i*2+1] = h[b[i] & 0xF];
        }
        return new string(c);
    }
}
