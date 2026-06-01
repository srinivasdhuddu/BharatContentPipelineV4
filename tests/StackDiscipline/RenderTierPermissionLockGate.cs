// Bharat Cinema OS · N1 · RenderTierPermission Lock Gate.
//
// Rung N1 of the pre-Film#1 innovation ladder (locked plan at
// src/MyBrotherMemory/PRE_FILMONE_INNOVATION_LADDER_LOCKED_2026_05_24.md).
// Innovation §12 of BharatCinemaOSAIM/10_INNOVATIONS_BEYOND_RESEARCH.md.
//
// Twelve falsifying contracts G-N1-1..G-N1-12 pin the N1 shipment:
//
//   G-N1-1  : namespaces + schema tag + env flag pinned.
//   G-N1-2  : Assemble happy path (T1080 / f1-tnarc-2026) builds.
//   G-N1-3  : Sign+Verify roundtrip green under charter triple.
//   G-N1-4  : Assemble refuses empty tier / film-id / phrase / utc.
//   G-N1-5  : Assemble refuses non-verbatim trigger phrase
//             ("trigger-phrase-mismatch").
//   G-N1-6  : Gate permits T720 with NULL permission (default lane).
//   G-N1-7  : Gate REFUSES T1080 with NULL permission with EXACT
//             reason "cinema.render.tier|permission-scope-violation".
//   G-N1-8  : Gate REFUSES a tampered permission (same exact reason).
//   G-N1-9  : Gate REFUSES wrong-FilmId permission (same reason).
//   G-N1-10 : Gate REFUSES cross-tier escalation
//             (signed T1080 token presented for T2K — same reason).
//   G-N1-11 : Determinism: signing same assembled record twice
//             yields byte-identical hash + signature.
//   G-N1-12 : Charter Rule 13 surveillance — RenderTierPermission
//             surface contains NO pixels/bytes/frames/video fields.
//
// Env flag: RUN_N1_LOCK=1. Reason-trace Ns: "n1.render-tier.lock".
// Charter RSA triple: D=2753, E=17, N=3233. Fixed UTC.

namespace StackDiscipline.N1;

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Render.V1.Tier;
using Xunit;

public sealed class RenderTierPermissionLockGate
{
    public const string Ns      = "n1.render-tier.lock";
    public const string EnvFlag = "RUN_N1_LOCK";

    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string FixedUtcIso = "2026-05-04T12:00:00Z";
    private const string FilmId      = "f1-tnarc-2026";
    private const string FilmId2     = "f2-other-film-2026";

    private static bool Active => Environment.GetEnvironmentVariable(EnvFlag) == "1";

    private static RenderTierPermission SignedAt(string tier, string filmId) =>
        RenderTierPermissionSigner.Sign(
            RenderTierPermissionSigner.Assemble(
                tier:             tier,
                triggerPhrase:    RenderTierGate.ExpectedTriggerPhrase(tier, filmId),
                unlockedAtUtcIso: FixedUtcIso,
                filmId:           filmId),
            D, E, N);

    // ─── G-N1-1 : namespaces + schema + env pinned ────────────────────
    [Fact(DisplayName = "G-N1-1 namespaces + schema tag + env flag pinned")]
    public void G_N1_1_namespaces_pinned()
    {
        EnvFlag.Should().Be("RUN_N1_LOCK", $"{Ns}|env-flag-rename-forbidden");
        Ns.Should().Be("n1.render-tier.lock", $"{Ns}|ns-rename-forbidden");

        RenderTierPermissionSigner.Ns.Should().Be("cinema.render.tier", $"{Ns}|signer-ns-drift");
        RenderTierGate.Ns.Should().Be("cinema.render.tier.gate", $"{Ns}|gate-ns-drift");
        RenderTierPermission.SchemaTag.Should().Be("cinema.render.tier.v1", $"{Ns}|schema-drift");

        RenderTier.T720.Should().Be("T720");
        RenderTier.T1080.Should().Be("T1080");
        RenderTier.T2K.Should().Be("T2K");
        RenderTier.T4K.Should().Be("T4K");

        RenderTier.RequiresPermission(RenderTier.T720).Should().BeFalse($"{Ns}|t720-must-not-require-permission");
        RenderTier.RequiresPermission(RenderTier.T1080).Should().BeTrue();
        RenderTier.RequiresPermission(RenderTier.T2K).Should().BeTrue();
        RenderTier.RequiresPermission(RenderTier.T4K).Should().BeTrue();
    }

    // ─── G-N1-2 : Assemble happy path ─────────────────────────────────
    [Fact(DisplayName = "G-N1-2 Assemble builds unsigned permission for T1080 / known FilmId")]
    public void G_N1_2_assemble_happy_path()
    {
        if (!Active) return;
        var p = RenderTierPermissionSigner.Assemble(
            tier:             RenderTier.T1080,
            triggerPhrase:    $"proceed brother unlock 1080p for {FilmId}",
            unlockedAtUtcIso: FixedUtcIso,
            filmId:           FilmId);
        p.Schema.Should().Be(RenderTierPermission.SchemaTag);
        p.Tier.Should().Be(RenderTier.T1080);
        p.FilmId.Should().Be(FilmId);
        p.PermissionHashBlake2b.Should().BeEmpty($"{Ns}|hash-must-be-empty-pre-sign");
        p.SignatureHex.Should().BeEmpty($"{Ns}|signature-must-be-empty-pre-sign");
    }

    // ─── G-N1-3 : Sign + Verify roundtrip ─────────────────────────────
    [Fact(DisplayName = "G-N1-3 Sign + Verify roundtrip green under charter triple")]
    public void G_N1_3_sign_verify_roundtrip()
    {
        if (!Active) return;
        var signed = SignedAt(RenderTier.T2K, FilmId);
        signed.PermissionHashBlake2b.Should().NotBeNullOrEmpty();
        signed.SignatureHex.Should().NotBeNullOrEmpty();
        RenderTierPermissionSigner.Verify(signed, E, N).Should().BeTrue($"{Ns}|verify-failed");
    }

    // ─── G-N1-4 : Assemble refuses empties + unknown tier + T720 ──────
    [Fact(DisplayName = "G-N1-4 Assemble refuses empty / unknown / no-permission tiers")]
    public void G_N1_4_assemble_refusals()
    {
        if (!Active) return;

        FluentActions.Invoking(() => RenderTierPermissionSigner.Assemble(
                "", "x", FixedUtcIso, FilmId))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.render.tier|tier-empty");

        FluentActions.Invoking(() => RenderTierPermissionSigner.Assemble(
                "T5K", "x", FixedUtcIso, FilmId))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.render.tier|tier-unknown");

        // T720 needs no permission -> refused at assemble.
        FluentActions.Invoking(() => RenderTierPermissionSigner.Assemble(
                RenderTier.T720, "x", FixedUtcIso, FilmId))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.render.tier|tier-needs-no-permission");

        FluentActions.Invoking(() => RenderTierPermissionSigner.Assemble(
                RenderTier.T1080, "x", FixedUtcIso, ""))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.render.tier|film-id-empty");

        FluentActions.Invoking(() => RenderTierPermissionSigner.Assemble(
                RenderTier.T1080, "", FixedUtcIso, FilmId))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.render.tier|trigger-phrase-empty");

        FluentActions.Invoking(() => RenderTierPermissionSigner.Assemble(
                RenderTier.T1080,
                $"proceed brother unlock 1080p for {FilmId}",
                "",
                FilmId))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.render.tier|unlocked-at-utc-empty");
    }

    // ─── G-N1-5 : non-verbatim trigger phrase refused ─────────────────
    [Fact(DisplayName = "G-N1-5 Assemble refuses paraphrased / wrong-tier trigger phrase")]
    public void G_N1_5_trigger_phrase_must_be_verbatim()
    {
        if (!Active) return;

        // wrong tier word
        FluentActions.Invoking(() => RenderTierPermissionSigner.Assemble(
                RenderTier.T1080,
                $"proceed brother unlock 2k for {FilmId}",
                FixedUtcIso,
                FilmId))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.render.tier|trigger-phrase-mismatch");

        // wrong FilmId baked into phrase
        FluentActions.Invoking(() => RenderTierPermissionSigner.Assemble(
                RenderTier.T1080,
                $"proceed brother unlock 1080p for {FilmId2}",
                FixedUtcIso,
                FilmId))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.render.tier|trigger-phrase-mismatch");

        // case-folded paraphrase
        FluentActions.Invoking(() => RenderTierPermissionSigner.Assemble(
                RenderTier.T1080,
                $"Proceed Brother Unlock 1080p For {FilmId}",
                FixedUtcIso,
                FilmId))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.render.tier|trigger-phrase-mismatch");
    }

    // ─── G-N1-6 : Gate permits T720 with null permission ──────────────
    [Fact(DisplayName = "G-N1-6 Gate permits T720 with null permission (default lane)")]
    public void G_N1_6_t720_default_lane()
    {
        if (!Active) return;
        var reason = RenderTierGate.Authorize(RenderTier.T720, FilmId, permission: null, E, N);
        reason.Should().Be("cinema.render.tier|default-t720", $"{Ns}|t720-reason-trace-drift");
    }

    // ─── G-N1-7 : Gate refuses T1080 with null permission ─────────────
    [Fact(DisplayName = "G-N1-7 Gate refuses T1080 with null permission — scope-violation")]
    public void G_N1_7_t1080_null_permission_refused()
    {
        if (!Active) return;
        FluentActions.Invoking(() =>
                RenderTierGate.Authorize(RenderTier.T1080, FilmId, permission: null, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.render.tier|permission-scope-violation",
                $"{Ns}|t1080-null-perm-must-throw-scope-violation");
    }

    // ─── G-N1-8 : tampered permission refused ─────────────────────────
    [Fact(DisplayName = "G-N1-8 Gate refuses tampered permission with scope-violation")]
    public void G_N1_8_tampered_permission_refused()
    {
        if (!Active) return;
        var ok       = SignedAt(RenderTier.T1080, FilmId);
        var tampered = ok with { UnlockedAtUtcIso = "2099-01-01T00:00:00Z" };

        FluentActions.Invoking(() =>
                RenderTierGate.Authorize(RenderTier.T1080, FilmId, tampered, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.render.tier|permission-scope-violation",
                $"{Ns}|tampered-perm-must-throw-scope-violation");
    }

    // ─── G-N1-9 : wrong-FilmId permission refused ─────────────────────
    [Fact(DisplayName = "G-N1-9 Gate refuses permission scoped to a different FilmId")]
    public void G_N1_9_wrong_film_id_refused()
    {
        if (!Active) return;
        var wrongFilm = SignedAt(RenderTier.T1080, FilmId2);

        FluentActions.Invoking(() =>
                RenderTierGate.Authorize(RenderTier.T1080, FilmId, wrongFilm, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.render.tier|permission-scope-violation",
                $"{Ns}|cross-film-perm-must-be-refused");
    }

    // ─── G-N1-10 : cross-tier escalation refused ──────────────────────
    [Fact(DisplayName = "G-N1-10 Gate refuses cross-tier escalation (T1080 token → T2K request)")]
    public void G_N1_10_cross_tier_escalation_refused()
    {
        if (!Active) return;
        var t1080Token = SignedAt(RenderTier.T1080, FilmId);

        FluentActions.Invoking(() =>
                RenderTierGate.Authorize(RenderTier.T2K, FilmId, t1080Token, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.render.tier|permission-scope-violation",
                $"{Ns}|cross-tier-must-be-refused");

        // Sanity: legitimate T1080 token IS allowed for a T1080 request.
        var reason = RenderTierGate.Authorize(RenderTier.T1080, FilmId, t1080Token, E, N);
        reason.Should().Be($"cinema.render.tier|unlocked:T1080:{FilmId}",
            $"{Ns}|legit-unlock-reason-trace-drift");
    }

    // ─── G-N1-11 : determinism witness ────────────────────────────────
    [Fact(DisplayName = "G-N1-11 signing same assembled record twice is byte-identical")]
    public void G_N1_11_determinism()
    {
        if (!Active) return;
        var assembled = RenderTierPermissionSigner.Assemble(
            tier:             RenderTier.T4K,
            triggerPhrase:    $"proceed brother unlock 4k for {FilmId}",
            unlockedAtUtcIso: FixedUtcIso,
            filmId:           FilmId);
        var a = RenderTierPermissionSigner.Sign(assembled, D, E, N);
        var b = RenderTierPermissionSigner.Sign(assembled, D, E, N);
        a.PermissionHashBlake2b.Should().Be(b.PermissionHashBlake2b, $"{Ns}|hash-non-deterministic");
        a.SignatureHex.Should().Be(b.SignatureHex, $"{Ns}|signature-non-deterministic");
    }

    // ─── G-N1-12 : hash-only surface (no pixels) ──────────────────────
    [Fact(DisplayName = "G-N1-12 RenderTierPermission record carries no pixel / byte / frame / video field")]
    public void G_N1_12_hash_only_surface()
    {
        if (!Active) return;
        var props = typeof(RenderTierPermission).GetProperties();
        foreach (var p in props)
        {
            var name = p.Name.ToLowerInvariant();
            name.Should().NotContain("bytes", $"{Ns}|perm-must-not-carry-bytes");
            name.Should().NotContain("frame", $"{Ns}|perm-must-not-carry-frames");
            name.Should().NotContain("pixel", $"{Ns}|perm-must-not-carry-pixels");
            name.Should().NotContain("video", $"{Ns}|perm-must-not-carry-video");
        }
    }
}
