// Bharat Cinema OS · N2 · RARG Lock Gate.
//
// Rung N2 of the pre-Film#1 innovation ladder (locked plan at
// src/MyBrotherMemory/N2_LOCKED_PLAN_2026_05_24.md).
// Innovation §16 of BharatCinemaOSAIM/10_INNOVATIONS_BEYOND_RESEARCH.md.
//
// Twelve falsifying contracts G-N2-1..G-N2-12 pin the N2 shipment:
//
//   G-N2-1  : namespaces + schema tags + env flag pinned + all 5
//             tier dimensions correct.
//   G-N2-2  : BpfIntermediateSigner sign+verify roundtrip.
//   G-N2-3  : RarGraphCompiler determinism (same scene+seed →
//             byte-identical BPF).
//   G-N2-4  : RarGraphCompiler seed-sensitivity.
//   G-N2-5  : RarFinalizer T720 default lane (null permission ok),
//             1280×720 / 24 fps, bound to BPF + FilmId.
//   G-N2-6  : RarFinalizer REFUSES T1080 with NULL permission
//             ("cinema.render.tier|permission-scope-violation").
//   G-N2-7  : RarFinalizer ACCEPTS T2K with scoped+signed permission;
//             dims 2560×1440.
//   G-N2-8  : RarFinalizer for all 5 tiers from one BPF → 5 distinct
//             masters with distinct correct dims.
//   G-N2-9  : RarFinalizer determinism (replay byte-identical
//             master hash + signature).
//   G-N2-10 : RarFinalizer T8K REFUSES without prior T4K permission
//             ("cinema.render.rarg.finalize|t8k-requires-prior-t4k");
//             ACCEPTS when both T8K + prior T4K signed for same FilmId.
//   G-N2-11 : RarFilmBundle 5-sibling assembly + sign+verify; tampering
//             one master breaks bundle verify.
//   G-N2-12 : Charter Rule 13 surveillance — RarFilmBundle public
//             surface contains no "pixel" / "video" substrings.
//
// Env flag: RUN_N2_LOCK=1. Reason-trace Ns: "n2.rarg.lock".
// Charter RSA triple: D=2753, E=17, N=3233.

namespace StackDiscipline.N2;

using System;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Render.V1.Rarg;
using RT      = SharedLibrary.Intelligence.Render.V1.Tier.RenderTier;
using RTDim   = SharedLibrary.Intelligence.Render.V1.Tier.RenderTierDimensions;
using RTGate  = SharedLibrary.Intelligence.Render.V1.Tier.RenderTierGate;
using RTPerm  = SharedLibrary.Intelligence.Render.V1.Tier.RenderTierPermission;
using RTPSign = SharedLibrary.Intelligence.Render.V1.Tier.RenderTierPermissionSigner;
using Xunit;

public sealed class RargLockGate
{
    public const string Ns      = "n2.rarg.lock";
    public const string EnvFlag = "RUN_N2_LOCK";

    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string FixedUtcIso = "2026-05-04T12:00:00Z";
    private const string FilmId      = "f1-tnarc-2026";
    private const string FilmId2     = "f2-other-film-2026";
    private const string ParentNode  = "pcdu.parent.rarg.film-bundle";

    private static bool Active => Environment.GetEnvironmentVariable(EnvFlag) == "1";

    private static RTPerm SignedPerm(string tier, string filmId) =>
        RTPSign.Sign(
            RTPSign.Assemble(
                tier:             tier,
                triggerPhrase:    RTGate.ExpectedTriggerPhrase(tier, filmId),
                unlockedAtUtcIso: FixedUtcIso,
                filmId:           filmId),
            D, E, N);

    private static BpfIntermediate Bpf(string sceneHash = "deadbeefcafebabe1234567890abcdef", int seed = 42) =>
        RarGraphCompiler.Compile(new RarSceneBundle(sceneHash, seed), D, E, N);

    // ─── G-N2-1 : namespaces + schema + env + tier dims pinned ────────
    [Fact(DisplayName = "G-N2-1 namespaces + schemas + env flag + tier dimensions pinned")]
    public void G_N2_1_pins()
    {
        EnvFlag.Should().Be("RUN_N2_LOCK", $"{Ns}|env-flag-rename-forbidden");
        Ns.Should().Be("n2.rarg.lock", $"{Ns}|ns-rename-forbidden");

        BpfIntermediateSigner.Ns.Should().Be("cinema.render.bpf", $"{Ns}|bpf-signer-ns-drift");
        BpfIntermediate.SchemaTag.Should().Be("cinema.render.bpf.intermediate.v1", $"{Ns}|bpf-schema-drift");
        RarGraphCompiler.Ns.Should().Be("VL.render.rarg", $"{Ns}|rarg-compiler-ns-drift");
        EncodedMaster.SchemaTag.Should().Be("cinema.render.master.v1", $"{Ns}|master-schema-drift");
        RarMasterSigner.Ns.Should().Be("cinema.render.master", $"{Ns}|master-signer-ns-drift");
        RarFinalizer.Ns.Should().Be("cinema.render.rarg.finalize", $"{Ns}|finalizer-ns-drift");
        RarFilmBundleSigner.Ns.Should().Be("cinema.render.film.bundle", $"{Ns}|bundle-signer-ns-drift");
        RarFilmBundle.SchemaTag.Should().Be("cinema.render.film.bundle.v1", $"{Ns}|bundle-schema-drift");

        RT.T8K.Should().Be("T8K", $"{Ns}|t8k-constant-drift");
        RT.IsKnown(RT.T8K).Should().BeTrue($"{Ns}|t8k-not-known");
        RT.RequiresPermission(RT.T8K).Should().BeTrue($"{Ns}|t8k-must-require-permission");

        (RTDim.Width(RT.T720),  RTDim.Height(RT.T720)).Should().Be((1280, 720),  $"{Ns}|t720-dims");
        (RTDim.Width(RT.T1080), RTDim.Height(RT.T1080)).Should().Be((1920, 1080), $"{Ns}|t1080-dims");
        (RTDim.Width(RT.T2K),   RTDim.Height(RT.T2K)).Should().Be((2560, 1440), $"{Ns}|t2k-dims");
        (RTDim.Width(RT.T4K),   RTDim.Height(RT.T4K)).Should().Be((3840, 2160), $"{Ns}|t4k-dims");
        (RTDim.Width(RT.T8K),   RTDim.Height(RT.T8K)).Should().Be((7680, 4320), $"{Ns}|t8k-dims");

        foreach (var t in RTDim.AllTiersByRank)
            RTDim.FrameRate(t).Should().Be(24, $"{Ns}|tier-{t}-must-be-24fps");
    }

    // ─── G-N2-2 : BpfIntermediateSigner roundtrip ─────────────────────
    [Fact(DisplayName = "G-N2-2 BpfIntermediateSigner sign+verify roundtrip green")]
    public void G_N2_2_bpf_roundtrip()
    {
        if (!Active) return;
        var bpf = Bpf();
        bpf.Schema.Should().Be(BpfIntermediate.SchemaTag);
        bpf.IntermediateHashBlake2b.Should().NotBeNullOrEmpty();
        bpf.SignatureHex.Should().NotBeNullOrEmpty();
        BpfIntermediateSigner.Verify(bpf, E, N).Should().BeTrue($"{Ns}|bpf-verify-failed");
    }

    // ─── G-N2-3 : RarGraphCompiler determinism ────────────────────────
    [Fact(DisplayName = "G-N2-3 RarGraphCompiler deterministic (same scene+seed → byte-identical BPF)")]
    public void G_N2_3_compiler_determinism()
    {
        if (!Active) return;
        var a = Bpf();
        var b = Bpf();
        a.IntermediateHashBlake2b.Should().Be(b.IntermediateHashBlake2b, $"{Ns}|bpf-hash-non-deterministic");
        a.SignatureHex.Should().Be(b.SignatureHex, $"{Ns}|bpf-signature-non-deterministic");
    }

    // ─── G-N2-4 : RarGraphCompiler seed-sensitivity ───────────────────
    [Fact(DisplayName = "G-N2-4 RarGraphCompiler differentiates seed (different seed → different BPF hash)")]
    public void G_N2_4_seed_sensitivity()
    {
        if (!Active) return;
        var a = Bpf(seed: 1);
        var b = Bpf(seed: 2);
        a.IntermediateHashBlake2b.Should().NotBe(b.IntermediateHashBlake2b, $"{Ns}|bpf-must-differ-on-seed");
    }

    // ─── G-N2-5 : RarFinalizer T720 default lane ──────────────────────
    [Fact(DisplayName = "G-N2-5 RarFinalizer T720 with NULL permission → signed 1280×720 master bound to BPF+FilmId")]
    public void G_N2_5_t720_default_lane()
    {
        if (!Active) return;
        var bpf = Bpf();
        var master = RarFinalizer.Finalize(bpf, RT.T720, FilmId, permission: null, priorT4kPermission: null, D, E, N);
        master.Tier.Should().Be(RT.T720);
        master.Width.Should().Be(1280);
        master.Height.Should().Be(720);
        master.FrameRate.Should().Be(24);
        master.FrameCount.Should().Be(RarFinalizer.StubFrameCount);
        master.BpfIntermediateHashBlake2b.Should().Be(bpf.IntermediateHashBlake2b, $"{Ns}|master-not-bound-to-bpf");
        master.FilmId.Should().Be(FilmId, $"{Ns}|master-not-bound-to-film");
        RarMasterSigner.Verify(master, E, N).Should().BeTrue($"{Ns}|master-verify-failed");
    }

    // ─── G-N2-6 : T1080 refused with NULL permission ──────────────────
    [Fact(DisplayName = "G-N2-6 RarFinalizer REFUSES T1080 with NULL permission ('cinema.render.tier|permission-scope-violation')")]
    public void G_N2_6_t1080_refusal_no_permission()
    {
        if (!Active) return;
        var bpf = Bpf();
        FluentActions.Invoking(() =>
                RarFinalizer.Finalize(bpf, RT.T1080, FilmId, permission: null, priorT4kPermission: null, D, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.render.tier|permission-scope-violation", $"{Ns}|wrong-audit-reason");
    }

    // ─── G-N2-7 : T2K accepted with scoped permission ─────────────────
    [Fact(DisplayName = "G-N2-7 RarFinalizer ACCEPTS T2K with scoped+signed permission → master dims 2560×1440")]
    public void G_N2_7_t2k_accepted_with_permission()
    {
        if (!Active) return;
        var bpf  = Bpf();
        var perm = SignedPerm(RT.T2K, FilmId);
        var master = RarFinalizer.Finalize(bpf, RT.T2K, FilmId, perm, priorT4kPermission: null, D, E, N);
        master.Tier.Should().Be(RT.T2K);
        master.Width.Should().Be(2560);
        master.Height.Should().Be(1440);
        RarMasterSigner.Verify(master, E, N).Should().BeTrue();
    }

    // ─── G-N2-8 : 5 tiers from one BPF → 5 distinct masters ───────────
    [Fact(DisplayName = "G-N2-8 RarFinalizer all 5 tiers from one BPF → 5 distinct masters w/ distinct dims")]
    public void G_N2_8_five_tier_fanout()
    {
        if (!Active) return;
        var bpf = Bpf();
        var t720  = RarFinalizer.Finalize(bpf, RT.T720,  FilmId, null,                       null,                       D, E, N);
        var t1080 = RarFinalizer.Finalize(bpf, RT.T1080, FilmId, SignedPerm(RT.T1080, FilmId), null,                       D, E, N);
        var t2k   = RarFinalizer.Finalize(bpf, RT.T2K,   FilmId, SignedPerm(RT.T2K,   FilmId), null,                       D, E, N);
        var t4k   = RarFinalizer.Finalize(bpf, RT.T4K,   FilmId, SignedPerm(RT.T4K,   FilmId), null,                       D, E, N);
        var t8k   = RarFinalizer.Finalize(bpf, RT.T8K,   FilmId, SignedPerm(RT.T8K,   FilmId), SignedPerm(RT.T4K, FilmId), D, E, N);

        var hashes = new[] { t720.MasterHashBlake2b, t1080.MasterHashBlake2b, t2k.MasterHashBlake2b, t4k.MasterHashBlake2b, t8k.MasterHashBlake2b };
        hashes.Distinct().Count().Should().Be(5, $"{Ns}|tier-masters-must-be-distinct");

        t720.Width.Should().Be(1280);
        t1080.Width.Should().Be(1920);
        t2k.Width.Should().Be(2560);
        t4k.Width.Should().Be(3840);
        t8k.Width.Should().Be(7680);
    }

    // ─── G-N2-9 : Finalizer determinism ───────────────────────────────
    [Fact(DisplayName = "G-N2-9 RarFinalizer deterministic replay (byte-identical master hash + signature)")]
    public void G_N2_9_finalizer_determinism()
    {
        if (!Active) return;
        var bpf = Bpf();
        var perm = SignedPerm(RT.T4K, FilmId);
        var a = RarFinalizer.Finalize(bpf, RT.T4K, FilmId, perm, null, D, E, N);
        var b = RarFinalizer.Finalize(bpf, RT.T4K, FilmId, perm, null, D, E, N);
        a.MasterHashBlake2b.Should().Be(b.MasterHashBlake2b, $"{Ns}|master-hash-non-deterministic");
        a.SignatureHex.Should().Be(b.SignatureHex, $"{Ns}|master-signature-non-deterministic");
    }

    // ─── G-N2-10 : T8K precondition ───────────────────────────────────
    [Fact(DisplayName = "G-N2-10 RarFinalizer T8K REFUSES without prior T4K, ACCEPTS with both")]
    public void G_N2_10_t8k_precondition()
    {
        if (!Active) return;
        var bpf = Bpf();
        var t8kPerm = SignedPerm(RT.T8K, FilmId);

        // No prior T4K → refuse.
        FluentActions.Invoking(() =>
                RarFinalizer.Finalize(bpf, RT.T8K, FilmId, t8kPerm, priorT4kPermission: null, D, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.render.rarg.finalize|t8k-requires-prior-t4k", $"{Ns}|wrong-t8k-refusal-reason");

        // Prior T4K for WRONG FilmId → refuse.
        FluentActions.Invoking(() =>
                RarFinalizer.Finalize(bpf, RT.T8K, FilmId, t8kPerm, SignedPerm(RT.T4K, FilmId2), D, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.render.rarg.finalize|t8k-requires-prior-t4k");

        // Prior is T2K (wrong tier) → refuse.
        FluentActions.Invoking(() =>
                RarFinalizer.Finalize(bpf, RT.T8K, FilmId, t8kPerm, SignedPerm(RT.T2K, FilmId), D, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.render.rarg.finalize|t8k-requires-prior-t4k");

        // Both valid → master signed.
        var ok = RarFinalizer.Finalize(bpf, RT.T8K, FilmId, t8kPerm, SignedPerm(RT.T4K, FilmId), D, E, N);
        ok.Tier.Should().Be(RT.T8K);
        ok.Width.Should().Be(7680);
        ok.Height.Should().Be(4320);
        RarMasterSigner.Verify(ok, E, N).Should().BeTrue();
    }

    // ─── G-N2-11 : RarFilmBundle sibling assembly + tamper detection ──
    [Fact(DisplayName = "G-N2-11 RarFilmBundle 5 siblings → signed bundle; tampering any master breaks verify")]
    public void G_N2_11_film_bundle_sibling_tamper()
    {
        if (!Active) return;
        var bpf = Bpf();
        var masters = new[]
        {
            RarFinalizer.Finalize(bpf, RT.T720,  FilmId, null,                         null,                       D, E, N),
            RarFinalizer.Finalize(bpf, RT.T1080, FilmId, SignedPerm(RT.T1080, FilmId), null,                       D, E, N),
            RarFinalizer.Finalize(bpf, RT.T2K,   FilmId, SignedPerm(RT.T2K,   FilmId), null,                       D, E, N),
            RarFinalizer.Finalize(bpf, RT.T4K,   FilmId, SignedPerm(RT.T4K,   FilmId), null,                       D, E, N),
            RarFinalizer.Finalize(bpf, RT.T8K,   FilmId, SignedPerm(RT.T8K,   FilmId), SignedPerm(RT.T4K, FilmId), D, E, N),
        };

        var bundle = RarFilmBundleSigner.Sign(
            RarFilmBundleSigner.AssembleSiblings(FilmId, ParentNode, masters), D, E, N);

        bundle.Schema.Should().Be(RarFilmBundle.SchemaTag);
        bundle.FilmId.Should().Be(FilmId);
        bundle.ParentNodeId.Should().Be(ParentNode);
        bundle.BundleHashBlake2b.Should().NotBeNullOrEmpty();
        bundle.SignatureHex.Should().NotBeNullOrEmpty();
        RarFilmBundleSigner.Verify(bundle, E, N).Should().BeTrue($"{Ns}|bundle-verify-failed");

        // Tamper: substitute one master's hash in MastersJson.
        var tampered = bundle with
        {
            MastersJson = bundle.MastersJson.Replace(masters[2].MasterHashBlake2b, new string('0', masters[2].MasterHashBlake2b.Length)),
        };
        RarFilmBundleSigner.Verify(tampered, E, N).Should().BeFalse($"{Ns}|tamper-must-break-verify");

        // Replay determinism.
        var bundle2 = RarFilmBundleSigner.Sign(
            RarFilmBundleSigner.AssembleSiblings(FilmId, ParentNode, masters), D, E, N);
        bundle.BundleHashBlake2b.Should().Be(bundle2.BundleHashBlake2b, $"{Ns}|bundle-non-deterministic");
    }

    // ─── G-N2-12 : Charter Rule 13 surveillance ───────────────────────
    [Fact(DisplayName = "G-N2-12 RarFilmBundle public surface contains no 'pixel'/'video' substrings")]
    public void G_N2_12_charter_rule_13()
    {
        var props = typeof(RarFilmBundle).GetProperties();
        foreach (var p in props)
        {
            p.Name.ToLowerInvariant().Should().NotContain("pixel", $"{Ns}|forbidden-pixel-on-bundle");
            p.Name.ToLowerInvariant().Should().NotContain("video", $"{Ns}|forbidden-video-on-bundle");
        }
    }
}
