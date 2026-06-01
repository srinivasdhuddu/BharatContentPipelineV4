// Bharat Cinema OS · Tier 5.3 · BRF Phase 27 lock gate.
//
// Env: RUN_BRF_PHASE27_LOCK=1

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Brf.V1;
using SharedLibrary.Intelligence.Ecpe.V1;
using SharedLibrary.Intelligence.Taxonomy.V1;
using Xunit;

namespace StackDiscipline.BrfPhase27LockGate;

public sealed class BrfPhase27BrfStateLockGate
{
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_BRF_PHASE27_LOCK") == "1";

    private static IReadOnlyDictionary<EmotionFieldId, double> Vec(params (EmotionFieldId k, double v)[] kvs)
    {
        var d = new Dictionary<EmotionFieldId, double>();
        foreach (var ef in Enum.GetValues<EmotionFieldId>()) d[ef] = 0.0;
        foreach (var (k, v) in kvs) d[k] = v;
        return d;
    }

    private static LokaAnchor SampleAnchor() => LokaAnchorSigner.Mint(
        LokaAnchorId.Kurukshetra,
        Vec((EmotionFieldId.Rudra, 0.5), (EmotionFieldId.Vira, 0.5)),
        -0.3, +0.7, "battlefield-plain", LanguageNativityLane.Lane02, D, E, N);

    private static EmotionField SnapshotA() =>
        new(Bhaya: 0.1, Karuna: 0.05, Shanta: 0.05, Rudra: 0.40, Vira: 0.30,
            Hasya: 0.0, Adbhuta: 0.05, Bibhatsa: 0.0, Shringara: 0.05);
    private static EmotionField SnapshotB() =>
        new(Bhaya: 0.0, Karuna: 0.40, Shanta: 0.30, Rudra: 0.0,  Vira: 0.0,
            Hasya: 0.0, Adbhuta: 0.20, Bibhatsa: 0.0, Shringara: 0.10);

    // ---- ungated pins ----

    [Fact] public void Schema_Pinned()
    {
        BrfState.SchemaTag.Should().Be("cinema.world.brf.state.v1");
        BrfState.LayerCount.Should().Be(9);
        BrfState.MinReasonTraceCount.Should().Be(3);
    }

    [Fact] public void Namespaces_Pinned()
    {
        BrfKernel    .Ns.Should().Be("cinema.world.brf.core");
        BrfStateSigner.Ns.Should().Be("cinema.world.brf.state");
    }

    [Fact] public void Enums_Contiguous()
    {
        Enum.GetValues<TemporalBias>()         .Select(v => (int)v).OrderBy(x => x).Should().Equal(1, 2, 3, 4, 5);
        Enum.GetValues<CameraGrammar>()        .Select(v => (int)v).OrderBy(x => x).Should().Equal(1, 2, 3, 4, 5);
        Enum.GetValues<NarrativePressure>()    .Select(v => (int)v).OrderBy(x => x).Should().Equal(1, 2, 3, 4, 5);
        Enum.GetValues<ConsciousnessBehavior>().Select(v => (int)v).OrderBy(x => x).Should().Equal(1, 2, 3, 4, 5);
    }

    // ---- env-gated ----

    [Fact] public void Mint_Verify_RoundTrip()
    {
        if (!Active) return;
        var s = BrfStateSigner.Mint(SampleAnchor(), SnapshotA(), "scene-evt-001", 42L, "trace-001", D, E, N);
        BrfStateSigner.Verify(s, E, N).Should().BeTrue();
    }

    [Fact] public void Deterministic_Replay_1000_Reruns_ByteIdentical()
    {
        if (!Active) return;
        var first = BrfStateSigner.Mint(SampleAnchor(), SnapshotA(), "scene-evt-001", 42L, "trace-001", D, E, N);
        for (int i = 0; i < 1000; i++)
        {
            var again = BrfStateSigner.Mint(SampleAnchor(), SnapshotA(), "scene-evt-001", 42L, "trace-001", D, E, N);
            again.CanonicalHashBlake2bHex.Should().Be(first.CanonicalHashBlake2bHex,
                $"replay iteration {i} must be byte-identical");
        }
    }

    [Fact] public void Counterfactual_EmotionSwap_Perturbs_At_Least_4_Of_9_Layers()
    {
        if (!Active) return;
        var sA = BrfStateSigner.Mint(SampleAnchor(), SnapshotA(), "scene-evt-001", 42L, "trace-001", D, E, N);
        var sB = BrfStateSigner.Mint(SampleAnchor(), SnapshotB(), "scene-evt-001", 42L, "trace-001", D, E, N);
        var diffs = BrfStateSigner.LayerDiffCount(sA, sB);
        diffs.Should().BeGreaterThanOrEqualTo(4, "counterfactual coupling: ≥4/9 layers must shift");
    }

    [Fact] public void Counterfactual_AnchorSwap_Perturbs_At_Least_4_Of_9_Layers()
    {
        if (!Active) return;
        var anchorA = SampleAnchor();
        var anchorB = LokaAnchorSigner.Mint(LokaAnchorId.Vaikuntha,
            Vec((EmotionFieldId.Shanta, 1.0)), +0.9, -0.6, "paradise-vault",
            LanguageNativityLane.Lane06, D, E, N);
        var sA = BrfStateSigner.Mint(anchorA, SnapshotA(), "scene-evt-001", 42L, "trace-001", D, E, N);
        var sB = BrfStateSigner.Mint(anchorB, SnapshotA(), "scene-evt-001", 42L, "trace-001", D, E, N);
        BrfStateSigner.LayerDiffCount(sA, sB).Should().BeGreaterThanOrEqualTo(4);
    }

    [Fact] public void ReasonTrace_Has_NineEntries_All_With_Core_Ns()
    {
        if (!Active) return;
        var s = BrfStateSigner.Mint(SampleAnchor(), SnapshotA(), "scene-evt-001", 42L, "trace-001", D, E, N);
        s.ReasonTrace.Count.Should().Be(9);
        s.ReasonTrace.Should().OnlyContain(r => r.StartsWith("cinema.world.brf.core/"));
    }

    [Fact] public void EmotionalBias_L1_Norm_Equals_One()
    {
        if (!Active) return;
        var s = BrfStateSigner.Mint(SampleAnchor(), SnapshotA(), "scene-evt-001", 42L, "trace-001", D, E, N);
        s.EmotionalBias.AsArray().Sum().Should().BeApproximately(1.0, 1e-6);
    }

    [Fact] public void AcousticPhysics_Within_Bounds()
    {
        if (!Active) return;
        var s = BrfStateSigner.Mint(SampleAnchor(), SnapshotA(), "scene-evt-001", 42L, "trace-001", D, E, N);
        s.AcousticPhysics.ReverbMs        .Should().BeInRange(AcousticPhysics.ReverbMin,      AcousticPhysics.ReverbMax);
        s.AcousticPhysics.SilenceDensity  .Should().BeInRange(AcousticPhysics.SilenceMin,     AcousticPhysics.SilenceMax);
        s.AcousticPhysics.LowFreqHz       .Should().BeInRange(AcousticPhysics.LowFreqMin,     AcousticPhysics.LowFreqMax);
        s.AcousticPhysics.CompressionRatio.Should().BeInRange(AcousticPhysics.CompressionMin, AcousticPhysics.CompressionMax);
    }

    [Fact] public void Tamper_DestinyWeight_BreaksVerify()
    {
        if (!Active) return;
        var s = BrfStateSigner.Mint(SampleAnchor(), SnapshotA(), "scene-evt-001", 42L, "trace-001", D, E, N);
        var bad = s with { DestinyWeight = (s.DestinyWeight + 0.1) % 1.0 };
        BrfStateSigner.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Tamper_TemporalBias_BreaksVerify()
    {
        if (!Active) return;
        var s = BrfStateSigner.Mint(SampleAnchor(), SnapshotA(), "scene-evt-001", 42L, "trace-001", D, E, N);
        var alt = s.TemporalBias == TemporalBias.Normal ? TemporalBias.Fractured : TemporalBias.Normal;
        var bad = s with { TemporalBias = alt };
        BrfStateSigner.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Different_Seed_Different_State()
    {
        if (!Active) return;
        var sA = BrfStateSigner.Mint(SampleAnchor(), SnapshotA(), "scene-evt-001", 42L, "trace-001", D, E, N);
        var sB = BrfStateSigner.Mint(SampleAnchor(), SnapshotA(), "scene-evt-001", 9000L, "trace-001", D, E, N);
        sA.CanonicalHashBlake2bHex.Should().NotBe(sB.CanonicalHashBlake2bHex);
    }

    [Fact] public void Blank_Trace_Refused()
    {
        if (!Active) return;
        Action act = () => BrfStateSigner.Mint(SampleAnchor(), SnapshotA(), "scene-evt-001", 42L, "", D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*trace-blank*");
    }

    [Fact] public void Blank_SceneEvent_Refused()
    {
        if (!Active) return;
        Action act = () => BrfStateSigner.Mint(SampleAnchor(), SnapshotA(), "", 42L, "trace-001", D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*scene-event-blank*");
    }

    [Fact] public void NoLlm_NoRandom_Grep_Gate_On_Kernel_Sources()
    {
        // Ungated grep — runs always — but lightweight.
        // Asserts the BRF kernel sources do not import any LLM/random API.
        var srcDir = LocateBrfSourceDir();
        var files = Directory.EnumerateFiles(srcDir, "*.cs", SearchOption.AllDirectories).ToList();
        files.Should().NotBeEmpty();
        foreach (var f in files)
        {
            var text = File.ReadAllText(f);
            text.Should().NotContain("OpenAI",       $"{f} must not reference LLM SDKs");
            text.Should().NotContain("Anthropic",    $"{f} must not reference LLM SDKs");
            text.Should().NotContain("System.Random",$"{f} must not use System.Random (determinism)");
            text.Should().NotContain("new Random(",  $"{f} must not instantiate Random (determinism)");
        }
    }

    private static string LocateBrfSourceDir()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !Directory.Exists(Path.Combine(d.FullName, "src"))) d = d.Parent;
        if (d is null) throw new InvalidOperationException("repo root not found");
        return Path.Combine(d.FullName, "src", "SharedLibrary", "Intelligence", "Brf");
    }
}
