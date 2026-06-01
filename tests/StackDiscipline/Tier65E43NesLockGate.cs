// Bharat Cinema OS · Tier 6.5 · E43 NES lock gate.
// Env: RUN_TIER6_5_E43_NES_LOCK=1

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Nes.V1;
using Xunit;

namespace StackDiscipline.Tier65E43NesLockGate;

public sealed class Tier65E43NesLockGate
{
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_TIER6_5_E43_NES_LOCK") == "1";

    private static IReadOnlyList<PressureSample> ClassicArc(int frames = 120)
    {
        // Triangular: rise 0 → 0.9 → 0.
        var list = new List<PressureSample>();
        var peak = frames / 2;
        for (int i = 0; i < frames; i++)
        {
            double p = i <= peak
                ? (0.9 * i / peak)
                : (0.9 * (frames - 1 - i) / (frames - 1 - peak));
            list.Add(new PressureSample(i * 30, p));  // 30-frame stride
        }
        return list;
    }

    // ---- structural pins ----

    [Fact] public void Schema_Pinned()
    {
        EmergentStoryArc.SchemaTag.Should().Be("cinema.nes.story.arc.v1");
        EmergentStoryArc.KindCount.Should().Be(7);
    }

    [Fact] public void Namespace_Pinned()
    {
        NesEmergenceEngine.Ns.Should().Be("cinema.nes.story.arc");
    }

    [Fact] public void Kind_Enum_Seven_Contiguous()
    {
        Enum.GetValues<NarrativeBeatKind>().Select(v => (int)v).OrderBy(x => x)
            .Should().Equal(Enumerable.Range(1, 7));
    }

    // ---- env-gated ----

    [Fact] public void Classic_Arc_Emits_Setup_And_Tag()
    {
        if (!Active) return;
        var arc = NesEmergenceEngine.Emerge("F", ClassicArc(), D, E, N);
        NesEmergenceEngine.Verify(arc, E, N).Should().BeTrue();
        arc.Beats[0].Kind.Should().Be(NarrativeBeatKind.Setup);
        arc.Beats[^1].Kind.Should().Be(NarrativeBeatKind.Tag);
    }

    [Fact] public void Classic_Arc_Contains_Climax_Once()
    {
        if (!Active) return;
        var arc = NesEmergenceEngine.Emerge("F", ClassicArc(), D, E, N);
        arc.Beats.Count(b => b.Kind == NarrativeBeatKind.Climax).Should().Be(1);
    }

    [Fact] public void Classic_Arc_Contains_Disturbance_And_Resolution()
    {
        if (!Active) return;
        var arc = NesEmergenceEngine.Emerge("F", ClassicArc(), D, E, N);
        arc.Beats.Any(b => b.Kind == NarrativeBeatKind.Disturbance).Should().BeTrue();
        arc.Beats.Any(b => b.Kind == NarrativeBeatKind.Resolution).Should().BeTrue();
    }

    [Fact] public void Frame_Indices_Monotonic_NonDecreasing()
    {
        if (!Active) return;
        var arc = NesEmergenceEngine.Emerge("F", ClassicArc(), D, E, N);
        long prev = -1;
        foreach (var b in arc.Beats) { b.FrameIndex.Should().BeGreaterOrEqualTo(prev); prev = b.FrameIndex; }
    }

    [Fact] public void Sample_Frames_Strictly_Ascending_Required()
    {
        if (!Active) return;
        var bad = new[] { new PressureSample(0, 0.1), new PressureSample(0, 0.2), new PressureSample(1, 0.3) };
        Action act = () => NesEmergenceEngine.Emerge("F", bad, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*frame-not-ascending*");
    }

    [Fact] public void Pressure_OOR_Refused()
    {
        if (!Active) return;
        var bad = new[] { new PressureSample(0, 0.0), new PressureSample(1, 2.0), new PressureSample(2, 0.0) };
        Action act = () => NesEmergenceEngine.Emerge("F", bad, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*pressure-oor*");
    }

    [Fact] public void Tamper_Beat_Kind_Breaks_Verify()
    {
        if (!Active) return;
        var arc = NesEmergenceEngine.Emerge("F", ClassicArc(), D, E, N);
        var beats = arc.Beats.ToList();
        // Force first beat to be NOT Setup.
        beats[0] = beats[0] with { Kind = NarrativeBeatKind.Tag, KindOrdinal = (int)NarrativeBeatKind.Tag };
        var forged = arc with { Beats = beats };
        NesEmergenceEngine.Verify(forged, E, N).Should().BeFalse();
    }

    [Fact] public void Replay_Deterministic_25()
    {
        if (!Active) return;
        var samples = ClassicArc();
        var first = NesEmergenceEngine.Emerge("F", samples, D, E, N);
        for (int i = 0; i < 25; i++)
        {
            var arc = NesEmergenceEngine.Emerge("F", samples, D, E, N);
            arc.ArcHashBlake2bHex.Should().Be(first.ArcHashBlake2bHex);
            arc.Beats.Count.Should().Be(first.Beats.Count);
        }
    }
}
