// Bharat Cinema OS · Stream 12 — VFX Discovery Loop.
//
// Per TASK_STREAM_12_LONG_HORIZON.md acceptance criteria: "VFX
// discovery loop." Closed-form, deterministic, RSA-signed
// exploration that, given a signed ENS tensor + NativityLane,
// proposes a triple of (DivineHalo, SacredFlame, WrathStorm)
// strength deltas that the curated 51-entry symbolic lexicon
// would NOT yet emit — i.e. proposed novel symbolic intensities
// derived purely from tensor pressure.
//
// CIL #2 replayable: discovery proposal hash = Blake2b(
//   Ns | tensorHash | laneTag | deltaHalo.F17 | deltaFlame.F17 |
//   deltaStorm.F17 | noveltyScore.F17 ).
//
// This is the "loop" half: an outer agent collects N discoveries
// and ranks by NoveltyScore; here we ship the per-call deterministic
// proposer (the loop is just iteration over different beats / lanes).
//
// Distinct from VfxSymbolicActivator (which applies the curated
// lexicon). Distinct from Erse (which proposes pacing/framing/
// silence/scoring, not VFX symbol strengths).
//
// Ns: runtime.vfx.discovery.v1
// Fail-closed on unsigned tensor.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Runtime.VfxDiscovery.V1;

public sealed record VfxDiscoveryProposal(
    string Schema,
    string BeatId,
    string LaneTag,
    double DeltaHalo,                // signed delta vs canonical lexicon base
    double DeltaFlame,
    double DeltaStorm,
    double NoveltyScore,             // [0,1] — how far from canonical baseline
    string SourceTensorHashBlake2b,
    string ProposalHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "runtime.vfx.discovery.proposal.v1";
}

public static class VfxDiscoveryLoop
{
    public const string Ns = "runtime.vfx.discovery.v1";

    // Discovery formula intentionally non-linear vs the curated lexicon
    // so it surfaces combinations the lexicon would not predict:
    //   ΔHalo  = clamp([-1,1])( 0.6·(divinity·awe) - 0.3·warPressure )
    //   ΔFlame = clamp([-1,1])( 0.5·(grief·tension) + 0.4·(fear·intimacy) - 0.2·hope )
    //   ΔStorm = clamp([-1,1])( 0.7·(warPressure·tension) - 0.4·(intimacy·hope) )
    //   Novelty = clamp01( (|ΔHalo| + |ΔFlame| + |ΔStorm|) / 3 )
    public static VfxDiscoveryProposal Propose(
        EnsEmotionalTensor tensor,
        NativityLane lane,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(tensor);
        if (string.IsNullOrEmpty(tensor.TensorHashBlake2b) || string.IsNullOrEmpty(tensor.SignatureHex))
            throw new InvalidOperationException(Reason("tensor-unsigned"));
        if (string.IsNullOrWhiteSpace(tensor.BeatId))
            throw new InvalidOperationException(Reason("beat-id-empty"));

        double dHalo  = ClampSigned(0.6 * (tensor.Divinity * tensor.Awe)
                                  - 0.3 *  tensor.WarPressure);
        double dFlame = ClampSigned(0.5 * (tensor.Grief * tensor.Tension)
                                  + 0.4 * (tensor.Fear * tensor.Intimacy)
                                  - 0.2 *  tensor.Hope);
        double dStorm = ClampSigned(0.7 * (tensor.WarPressure * tensor.Tension)
                                  - 0.4 * (tensor.Intimacy * tensor.Hope));
        double novelty = Clamp01((Math.Abs(dHalo) + Math.Abs(dFlame) + Math.Abs(dStorm)) / 3.0);

        var draft = new VfxDiscoveryProposal(
            Schema: VfxDiscoveryProposal.SchemaTag,
            BeatId: tensor.BeatId,
            LaneTag: lane.Tag(),
            DeltaHalo: dHalo,
            DeltaFlame: dFlame,
            DeltaStorm: dStorm,
            NoveltyScore: novelty,
            SourceTensorHashBlake2b: tensor.TensorHashBlake2b,
            ProposalHashBlake2b: "",
            SignatureHex: "");
        return Sign(draft, d, n);
    }

    public static bool Verify(VfxDiscoveryProposal p, BigInteger eExp, BigInteger n)
    {
        if (p is null) return false;
        if (p.Schema != VfxDiscoveryProposal.SchemaTag) return false;
        if (string.IsNullOrEmpty(p.ProposalHashBlake2b) || string.IsNullOrEmpty(p.SignatureHex)) return false;
        if (!InSigned(p.DeltaHalo) || !InSigned(p.DeltaFlame) || !InSigned(p.DeltaStorm)) return false;
        if (!InUnit(p.NoveltyScore)) return false;
        if (!NativityLaneExtensions.TryParse(p.LaneTag, out _)) return false;

        var bytes = Canonical(p);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), p.ProposalHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expected = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + p.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expected;
    }

    private static VfxDiscoveryProposal Sign(VfxDiscoveryProposal p, BigInteger d, BigInteger n)
    {
        var bytes = Canonical(p);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return p with
        {
            ProposalHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex        = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    private static byte[] Canonical(VfxDiscoveryProposal p)
    {
        var stripped = p with { ProposalHashBlake2b = "", SignatureHex = "" };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteString("schema", stripped.Schema);
            w.WriteString("beatId", stripped.BeatId);
            w.WriteString("lane", stripped.LaneTag);
            w.WriteString("dHalo",  stripped.DeltaHalo.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("dFlame", stripped.DeltaFlame.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("dStorm", stripped.DeltaStorm.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("novelty", stripped.NoveltyScore.ToString("F17", CultureInfo.InvariantCulture));
            w.WriteString("tensorHash", stripped.SourceTensorHashBlake2b);
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    private static double Clamp01(double v) => v < 0.0 ? 0.0 : v > 1.0 ? 1.0 : v;
    private static double ClampSigned(double v) => v < -1.0 ? -1.0 : v > 1.0 ? 1.0 : v;
    private static bool InUnit(double v) => double.IsFinite(v) && v >= 0.0 && v <= 1.0;
    private static bool InSigned(double v) => double.IsFinite(v) && v >= -1.0 && v <= 1.0;
    public static string Reason(string detail) => $"{Ns}/{detail}";
}
