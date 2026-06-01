// Bharat Cinema OS - Phase D4 - Real Blender humanoid E2E lock gate.
//
// Pins the deterministic CONTRACT of the
// ArkitKeyframeBpyScriptEmitter (Bundle -> bpy script) and its
// integration with BlenderRunner. The actual `blender --background`
// subprocess execution is locked separately in
// tests/IntegrationTests/RenderDispatch/Live/PhaseDRealBlenderE2ELiveTests.cs
// which is gated on RUN_REAL_BLENDER=1 + RUN_PHASE_D_E2E=1.
//
// Gates here run env-gated by RUN_PHASE_D_E2E_LOCK=1 and verify, on
// any machine (Blender absent):
//
//   - schema/Ns verbatim pinning;
//   - the emitter REFUSES an unsigned / tampered bundle at the door;
//   - the emitter REFUSES empty paths, bad resolution, bad fps,
//     non-finite render-time;
//   - byte-identical emit for the same inputs;
//   - the emitted script contains one `head.shape_key_add(name='<ch>')`
//     per UNIQUE ARKit channel referenced by the bundle;
//   - the emitted script contains exactly KeyframeCount calls to
//     `_sk.keyframe_insert(data_path='value', frame=<F>)`;
//   - the emitted script contains the render block + save-blend tail;
//   - frame math is correct (TimeMs=0 -> frame=1; TimeMs=1000@24fps
//     -> frame=25; TimeMs=500@24fps -> frame=13 via half-away-from-0);
//   - BlenderRunner.Render of the emitted bytes (Blender absent ->
//     deterministic placeholder fallback) returns a signed
//     RenderedArtifact that verifies under the charter triple, with
//     ScriptHashBlake2b == Blake2b256(emitter bytes).
//
// Reason-trace Ns = "phase-d.real-blender-e2e.lock".

namespace StackDiscipline.PhaseD;

using System;
using System.Linq;
using System.Numerics;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.Ctve.V1;
using SharedLibrary.Intelligence.Pae.V1;
using SharedLibrary.Intelligence.Runtime.Bpy.V1;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

public sealed class PhaseDRealBlenderE2ELockGate
{
    public const string Ns      = "phase-d.real-blender-e2e.lock";
    public const string EnvFlag = "RUN_PHASE_D_E2E_LOCK";

    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string BeatId    = "beat_phd4";
    private const string Nativity  = "N13Sanskrit";
    private const string FixedUtc  = "2026-05-04T12:00:00Z";
    private const long   Seed      = 4242L;

    private static bool Active => Environment.GetEnvironmentVariable(EnvFlag) == "1";

    private static PhonemeOnset[] SamplePhonemes() => new[]
    {
        new PhonemeOnset(   0.0, "viseme.rest"),
        new PhonemeOnset( 100.0, "viseme.ai"),
        new PhonemeOnset( 220.0, "viseme.m"),
        new PhonemeOnset( 380.0, "viseme.o"),
        new PhonemeOnset( 510.0, "viseme.i"),
        new PhonemeOnset( 700.0, "viseme.rest"),
    };

    private static EmotionOnset[] SampleEmotions() => new[]
    {
        new EmotionOnset(   0.0, "emo.serenity"),
        new EmotionOnset( 350.0, "emo.awe"),
    };

    private static ArkitBlendshapeKeyframeBundle SampleBundle()
        => ArkitBlendshapeKeyframeEmitter.Sign(
            ArkitBlendshapeKeyframeEmitter.Assemble(BeatId, Nativity, SamplePhonemes(), SampleEmotions()),
            D, E, N);

    private static HumanoidProportions SampleProportions()
        => HumanoidProportionsKernel.Derive(Seed);

    // -------------------- G-PHD4-1 : schema + Ns pinning ------------
    [Fact]
    public void G_PHD4_1_schema_and_ns_pinned_verbatim()
    {
        if (!Active) return;
        ArkitKeyframeBpyScriptEmitter.Ns.Should().Be("rcos.pae.arkit-bpy");
        ArkitKeyframeBpyScriptEmitter.ScriptTag.Should().Be("rcos.pae.arkit-bpy.v1");
        ArkitKeyframeBpyScriptEmitter.DefaultFps.Should().Be(24);
    }

    // -------------------- G-PHD4-2 : frame math --------------------
    [Fact]
    public void G_PHD4_2_frame_math_round_half_away_from_zero_one_based()
    {
        if (!Active) return;
        ArkitKeyframeBpyScriptEmitter.FrameOf(   0.0, 24).Should().Be( 1);
        ArkitKeyframeBpyScriptEmitter.FrameOf(1000.0, 24).Should().Be(25);
        ArkitKeyframeBpyScriptEmitter.FrameOf( 500.0, 24).Should().Be(13); // 12.0 -> 12 -> +1 = 13
        ArkitKeyframeBpyScriptEmitter.FrameOf(  41.6667, 24).Should().Be( 2);
        ArkitKeyframeBpyScriptEmitter.FrameOf( 100.0,   30).Should().Be( 4);
    }

    // -------------------- G-PHD4-3 : byte-identical emit -----------
    [Fact]
    public void G_PHD4_3_byte_identical_emit_for_same_inputs()
    {
        if (!Active) return;
        var b = SampleBundle();
        var p = SampleProportions();
        var s1 = ArkitKeyframeBpyScriptEmitter.Emit(b, p, Seed, "/tmp/a.blend", "/tmp/a.png", E, N);
        var s2 = ArkitKeyframeBpyScriptEmitter.Emit(b, p, Seed, "/tmp/a.blend", "/tmp/a.png", E, N);
        s1.Should().Equal(s2);
    }

    // -------------------- G-PHD4-4 : shape-key count + channels ----
    [Fact]
    public void G_PHD4_4_emitted_script_adds_one_shape_key_per_unique_channel()
    {
        if (!Active) return;
        var b = SampleBundle();
        var p = SampleProportions();
        var text = Encoding.UTF8.GetString(
            ArkitKeyframeBpyScriptEmitter.Emit(b, p, Seed, "/tmp/a.blend", "/tmp/a.png", E, N));

        text.Should().Contain("head.shape_key_add(name='Basis', from_mix=False)");

        var unique = ArkitKeyframeBpyScriptEmitter.UniqueChannels(b);
        unique.Should().NotBeEmpty();
        foreach (var ch in unique)
        {
            ArkitBlendshapeCatalog.Contains(ch).Should().BeTrue($"{Ns}|unique-channel-not-in-arkit-52|{ch}");
            text.Should().Contain($"head.shape_key_add(name='{ch}', from_mix=False)",
                $"{Ns}|missing-shape-key-add|{ch}");
        }
    }

    // -------------------- G-PHD4-5 : keyframe_insert count == KeyframeCount
    [Fact]
    public void G_PHD4_5_keyframe_insert_count_equals_bundle_keyframe_count()
    {
        if (!Active) return;
        var b = SampleBundle();
        var p = SampleProportions();
        var text = Encoding.UTF8.GetString(
            ArkitKeyframeBpyScriptEmitter.Emit(b, p, Seed, "/tmp/a.blend", "/tmp/a.png", E, N));

        // Count substring occurrences without a regex.
        int idx = 0, count = 0;
        const string marker = "_sk.keyframe_insert(data_path='value', frame=";
        while ((idx = text.IndexOf(marker, idx, StringComparison.Ordinal)) >= 0)
        {
            count++;
            idx += marker.Length;
        }
        count.Should().Be(b.KeyframeCount,
            $"{Ns}|keyframe-insert-count-mismatch|expected={b.KeyframeCount}|actual={count}");
    }

    // -------------------- G-PHD4-6 : render block + tail present ---
    [Fact]
    public void G_PHD4_6_render_block_and_save_blend_present()
    {
        if (!Active) return;
        var b = SampleBundle();
        var p = SampleProportions();
        var text = Encoding.UTF8.GetString(
            ArkitKeyframeBpyScriptEmitter.Emit(b, p, Seed, "/tmp/a.blend", "/tmp/a.png", E, N));

        text.Should().Contain("bpy.ops.render.render(write_still=True)");
        text.Should().Contain("scn.render.image_settings.file_format = 'PNG'");
        text.Should().Contain("scn.render.engine =");
        text.Should().Contain("BCP_OUTPUT_FRAME");
        text.Should().Contain("bpy.ops.wm.save_as_mainfile(filepath='/tmp/a.blend'");
    }

    // -------------------- G-PHD4-7 : unsigned/tampered bundle refused
    [Fact]
    public void G_PHD4_7_unsigned_or_tampered_bundle_refused_at_door()
    {
        if (!Active) return;
        var b = SampleBundle();
        var p = SampleProportions();

        // Unsigned bundle.
        var unsigned = ArkitBlendshapeKeyframeEmitter.Assemble(BeatId, Nativity, SamplePhonemes(), SampleEmotions());
        FluentActions.Invoking(() =>
                ArkitKeyframeBpyScriptEmitter.Emit(unsigned, p, Seed, "/tmp/a.blend", "/tmp/a.png", E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.pae.arkit-bpy*bundle-signature-invalid*");

        // Tampered BeatId.
        FluentActions.Invoking(() =>
                ArkitKeyframeBpyScriptEmitter.Emit(b with { BeatId = "beat_other" }, p, Seed,
                    "/tmp/a.blend", "/tmp/a.png", E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.pae.arkit-bpy*bundle-signature-invalid*");

        // Tampered keyframe list.
        var tamperedList = b.Keyframes.ToArray();
        var first = tamperedList[0];
        tamperedList[0] = first with { Weight = first.Weight + 0.001 };
        FluentActions.Invoking(() =>
                ArkitKeyframeBpyScriptEmitter.Emit(b with { Keyframes = tamperedList }, p, Seed,
                    "/tmp/a.blend", "/tmp/a.png", E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.pae.arkit-bpy*bundle-signature-invalid*");
    }

    // -------------------- G-PHD4-8 : malformed args refused --------
    [Fact]
    public void G_PHD4_8_malformed_args_refused_with_namespaced_reason()
    {
        if (!Active) return;
        var b = SampleBundle();
        var p = SampleProportions();

        FluentActions.Invoking(() =>
                ArkitKeyframeBpyScriptEmitter.Emit(b, p, Seed, "", "/tmp/a.png", E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.pae.arkit-bpy*blend-path-empty*");

        FluentActions.Invoking(() =>
                ArkitKeyframeBpyScriptEmitter.Emit(b, p, Seed, "/tmp/a.blend", "", E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.pae.arkit-bpy*png-path-empty*");

        FluentActions.Invoking(() =>
                ArkitKeyframeBpyScriptEmitter.Emit(b, p, Seed, "/tmp/a.blend", "/tmp/a.png", E, N, resW: 0))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.pae.arkit-bpy*resolution-non-positive*");

        FluentActions.Invoking(() =>
                ArkitKeyframeBpyScriptEmitter.Emit(b, p, Seed, "/tmp/a.blend", "/tmp/a.png", E, N, fps: 0))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.pae.arkit-bpy*fps-out-of-range*");

        FluentActions.Invoking(() =>
                ArkitKeyframeBpyScriptEmitter.Emit(b, p, Seed, "/tmp/a.blend", "/tmp/a.png", E, N, renderTimeMs: double.NaN))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.pae.arkit-bpy*render-time-non-finite-or-negative*");

        FluentActions.Invoking(() =>
                ArkitKeyframeBpyScriptEmitter.Emit(b, p, Seed, "/tmp/a.blend", "/tmp/a.png", E, N, renderTimeMs: -1.0))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.pae.arkit-bpy*render-time-non-finite-or-negative*");
    }

    // -------------------- G-PHD4-9 : BlenderRunner integration -----
    [Fact]
    public void G_PHD4_9_blender_runner_integration_signs_and_verifies()
    {
        if (!Active) return;
        var b = SampleBundle();
        var p = SampleProportions();
        var bytes = ArkitKeyframeBpyScriptEmitter.Emit(b, p, Seed, "/tmp/a.blend", "/tmp/a.png", E, N);

        var expectedScriptHash = Convert.ToHexString(Blake2bHash.Hash(bytes, 32).Digest);

        // Blender almost certainly absent on a build agent — BlenderRunner
        // falls back to the deterministic placeholder. Either way the
        // returned RenderedArtifact must verify and carry our script hash.
        var art = BlenderRunner.Render(
            jobId: "phd4-lock-job", scriptBytes: bytes, fixedUtcIso: FixedUtc,
            d: D, eExp: E, n: N);

        RenderedArtifactSigner.Verify(art, E, N).Should().BeTrue();
        art.JobId.Should().Be("phd4-lock-job");
        art.ScriptHashBlake2b.Should().Be(expectedScriptHash);
        art.FrameByteLength.Should().BeGreaterThan(0L);
        // Status must be one of the two honest options.
        ((int)art.Status).Should().BeInRange(
            (int)RenderedArtifactStatus.RenderedByBlender45,
            (int)RenderedArtifactStatus.BlenderNotAvailableDeterministicPlaceholder);
    }

    // -------------------- G-PHD4-10 : empty bundle still emits -----
    [Fact]
    public void G_PHD4_10_empty_bundle_emits_valid_script_with_no_shape_keys_no_keyframe_inserts()
    {
        if (!Active) return;
        var empty = ArkitBlendshapeKeyframeEmitter.Sign(
            ArkitBlendshapeKeyframeEmitter.Assemble(BeatId, Nativity,
                Array.Empty<PhonemeOnset>(), Array.Empty<EmotionOnset>()),
            D, E, N);
        var p = SampleProportions();
        var text = Encoding.UTF8.GetString(
            ArkitKeyframeBpyScriptEmitter.Emit(empty, p, Seed, "/tmp/a.blend", "/tmp/a.png", E, N));

        text.Should().Contain("head.shape_key_add(name='Basis', from_mix=False)");
        text.Should().NotContain("_sk.keyframe_insert(");
        text.Should().Contain("bpy.ops.render.render(write_still=True)");
    }
}
