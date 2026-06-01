// Bharat Cinema OS · N2 sub-step N2.5 · RarFinalizer.
//
// Pure-static. Ns "cinema.render.rarg.finalize". Takes a signed
// BpfIntermediate + tier + filmId + optional permission tokens and
// produces a signed per-tier EncodedMaster.
//
// Gating rules (in order):
//   1. N1 RenderTierGate.Authorize(tier, filmId, permission, eExp, n)
//      — single audit reason on refusal.
//   2. T8K requires priorT4kPermission to ALSO be a valid signed
//      T4K permission for the SAME filmId — refuses with reason
//      "cinema.render.rarg.finalize|t8k-requires-prior-t4k".
//
// Honest scoping (N2): the "frame" output is deterministic
// hash-based, not real pixels. FrameCount stub = 30s × 24fps = 720.
// Real renderer is post-Blender, post-N11 BPF, deferred.

using System;
using System.Numerics;
using RT      = SharedLibrary.Intelligence.Render.V1.Tier.RenderTier;
using RTDim   = SharedLibrary.Intelligence.Render.V1.Tier.RenderTierDimensions;
using RTGate  = SharedLibrary.Intelligence.Render.V1.Tier.RenderTierGate;
using RTPerm  = SharedLibrary.Intelligence.Render.V1.Tier.RenderTierPermission;
using RTPSign = SharedLibrary.Intelligence.Render.V1.Tier.RenderTierPermissionSigner;

namespace SharedLibrary.Intelligence.Render.V1.Rarg;

public static class RarFinalizer
{
    public const string Ns = "cinema.render.rarg.finalize";

    /// <summary>30 seconds × 24 fps stub frame count. Real frame
    /// counts come from scene metadata in later rungs.</summary>
    public const int StubFrameCount = 30 * RTDim.CinemaFps;

    public static EncodedMaster Finalize(
        BpfIntermediate bpf,
        string          tier,
        string          filmId,
        RTPerm?         permission,
        RTPerm?         priorT4kPermission,
        BigInteger      d,
        BigInteger      eExp,
        BigInteger      n)
    {
        ArgumentNullException.ThrowIfNull(bpf);
        if (string.IsNullOrEmpty(bpf.IntermediateHashBlake2b))
            throw new InvalidOperationException(Reason("bpf-unsigned"));
        if (!BpfIntermediateSigner.Verify(bpf, eExp, n))
            throw new InvalidOperationException(Reason("bpf-signature-invalid"));
        if (string.IsNullOrWhiteSpace(filmId))
            throw new InvalidOperationException(Reason("film-id-empty"));
        if (!RT.IsKnown(tier))
            throw new InvalidOperationException(Reason("tier-unknown"));

        // (1) Tier-permission gate (N1 single audit reason).
        _ = RTGate.Authorize(tier, filmId, permission, eExp, n);

        // (2) T8K precondition: prior T4K permission for same FilmId.
        if (tier == RT.T8K)
        {
            if (priorT4kPermission is null)
                throw new InvalidOperationException(Reason("t8k-requires-prior-t4k"));
            if (!RTPSign.Verify(priorT4kPermission, eExp, n))
                throw new InvalidOperationException(Reason("t8k-requires-prior-t4k"));
            if (priorT4kPermission.Tier != RT.T4K)
                throw new InvalidOperationException(Reason("t8k-requires-prior-t4k"));
            if (!string.Equals(priorT4kPermission.FilmId, filmId, StringComparison.Ordinal))
                throw new InvalidOperationException(Reason("t8k-requires-prior-t4k"));
        }

        var assembled = RarMasterSigner.Assemble(
            tier:                       tier,
            width:                      RTDim.Width(tier),
            height:                     RTDim.Height(tier),
            frameRate:                  RTDim.FrameRate(tier),
            frameCount:                 StubFrameCount,
            bpfIntermediateHashBlake2b: bpf.IntermediateHashBlake2b,
            filmId:                     filmId);
        return RarMasterSigner.Sign(assembled, d, eExp, n);
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
