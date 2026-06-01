// Bharat Cinema OS · Tier 6.3 · Stream09 VFX Symbolic Rvi lock gate.
// Env: RUN_TIER6_3_RVI_LOCK=1

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Brf.V1;
using SharedLibrary.Intelligence.Ecpe.V1;
using SharedLibrary.Intelligence.SymbolicVfx.V1;
using SharedLibrary.Intelligence.Taxonomy.V1;
using Xunit;

namespace StackDiscipline.Tier63RviLockGate;

public sealed class Tier63RviLockGate
{
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_TIER6_3_RVI_LOCK") == "1";

    private static LokaAnchor MakeAnchor()
    {
        var rasa = new Dictionary<EmotionFieldId, double>
        {
            [EmotionFieldId.Bhaya]=0.05, [EmotionFieldId.Karuna]=0.10, [EmotionFieldId.Shanta]=0.10,
            [EmotionFieldId.Rudra]=0.05, [EmotionFieldId.Vira]=0.10,   [EmotionFieldId.Hasya]=0.05,
            [EmotionFieldId.Adbhuta]=0.10, [EmotionFieldId.Bibhatsa]=0.05, [EmotionFieldId.Shringara]=0.40,
        };
        return LokaAnchorSigner.Mint(LokaAnchorId.Vrindavan, rasa, 0.1, 0.2, "grove",
            LanguageNativityLane.Lane01, D, E, N);
    }

    private static IReadOnlyList<RviImpulse> SampleImpulses() => new List<RviImpulse>
    {
        new(ReactionHandleSlot.LightTemperature,    (int)ReactionHandleSlot.LightTemperature,    0,    0.7,  500),
        new(ReactionHandleSlot.AmbientBedFrequency, (int)ReactionHandleSlot.AmbientBedFrequency, 0,    0.4, 1000),
        new(ReactionHandleSlot.ParticleDensity,     (int)ReactionHandleSlot.ParticleDensity,     250,  0.9,  750),
        new(ReactionHandleSlot.ReverbTailMs,        (int)ReactionHandleSlot.ReverbTailMs,        500,  0.6, 2000),
    };

    // ---- structural pins ----

    [Fact] public void Schemas_Pinned()
    {
        RviEmission.SchemaTag.Should().Be("cinema.vfx.symbolic.rvi.emission.v1");
        RviEmission.ChannelCount.Should().Be(8);
        RviEmission.MinReasonTraceCount.Should().Be(3);
    }

    [Fact] public void Namespace_Pinned()
    {
        RviEmissionSigner.Ns.Should().Be("cinema.vfx.symbolic.rvi.emission");
    }

    [Fact] public void Slot_Enum_Eight_Contiguous()
    {
        Enum.GetValues<ReactionHandleSlot>().Select(v => (int)v).OrderBy(x => x)
            .Should().Equal(Enumerable.Range(1, 8));
    }

    // ---- env-gated ----

    [Fact] public void Emit_Verify_RoundTrip()
    {
        if (!Active) return;
        var e = RviEmissionSigner.Emit("beat-001", MakeAnchor(), "grove", SampleImpulses(), D, E, N);
        RviEmissionSigner.Verify(e, E, N).Should().BeTrue();
        e.Impulses.Should().HaveCount(4);
    }

    [Fact] public void Sorts_Canonically_By_Time_Then_Slot()
    {
        if (!Active) return;
        var unsorted = new List<RviImpulse>
        {
            new(ReactionHandleSlot.ReverbTailMs,     (int)ReactionHandleSlot.ReverbTailMs,     500, 0.5, 200),
            new(ReactionHandleSlot.LightTemperature, (int)ReactionHandleSlot.LightTemperature, 0,   0.5, 200),
            new(ReactionHandleSlot.ParticleDensity,  (int)ReactionHandleSlot.ParticleDensity,  0,   0.5, 200),
        };
        var e = RviEmissionSigner.Emit("b", MakeAnchor(), "grove", unsorted, D, E, N);
        e.Impulses[0].TimeMs.Should().Be(0);
        e.Impulses[0].SlotOrdinal.Should().Be((int)ReactionHandleSlot.LightTemperature);
        e.Impulses[1].SlotOrdinal.Should().Be((int)ReactionHandleSlot.ParticleDensity);
        e.Impulses[2].TimeMs.Should().Be(500);
    }

    [Fact] public void Duplicate_Impulse_Refused()
    {
        if (!Active) return;
        var dup = new List<RviImpulse>
        {
            new(ReactionHandleSlot.LightTemperature, (int)ReactionHandleSlot.LightTemperature, 100, 0.5, 200),
            new(ReactionHandleSlot.LightTemperature, (int)ReactionHandleSlot.LightTemperature, 100, 0.6, 300),
        };
        Action act = () => RviEmissionSigner.Emit("b", MakeAnchor(), "grove", dup, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*duplicate-impulse*");
    }

    [Fact] public void Amplitude_OOR_Refused()
    {
        if (!Active) return;
        var bad = new List<RviImpulse>
        {
            new(ReactionHandleSlot.LightTemperature, (int)ReactionHandleSlot.LightTemperature, 0, 1.5, 200),
        };
        Action act = () => RviEmissionSigner.Emit("b", MakeAnchor(), "grove", bad, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*amplitude-oor*");
    }

    [Fact] public void Duration_OOR_Refused()
    {
        if (!Active) return;
        var bad = new List<RviImpulse>
        {
            new(ReactionHandleSlot.LightTemperature, (int)ReactionHandleSlot.LightTemperature, 0, 0.5, 999_999),
        };
        Action act = () => RviEmissionSigner.Emit("b", MakeAnchor(), "grove", bad, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*duration-oor*");
    }

    [Fact] public void Slot_Ordinal_Mismatch_Refused()
    {
        if (!Active) return;
        var bad = new List<RviImpulse>
        {
            new(ReactionHandleSlot.LightTemperature, 99, 0, 0.5, 200),
        };
        Action act = () => RviEmissionSigner.Emit("b", MakeAnchor(), "grove", bad, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*slot-ordinal-mismatch*");
    }

    [Fact] public void Anchor_Unverified_Refused()
    {
        if (!Active) return;
        var anchor = MakeAnchor();
        var forged = anchor with { FieldBias = anchor.FieldBias + 0.1 };
        Action act = () => RviEmissionSigner.Emit("b", forged, "grove", SampleImpulses(), D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*anchor-unverified*");
    }

    [Fact] public void Tamper_Beat_Breaks_Verify()
    {
        if (!Active) return;
        var e = RviEmissionSigner.Emit("b", MakeAnchor(), "grove", SampleImpulses(), D, E, N);
        var forged = e with { BeatId = "other" };
        RviEmissionSigner.Verify(forged, E, N).Should().BeFalse();
    }

    [Fact] public void Replay_Deterministic_25()
    {
        if (!Active) return;
        var first = RviEmissionSigner.Emit("b", MakeAnchor(), "grove", SampleImpulses(), D, E, N);
        for (int i = 0; i < 25; i++)
        {
            var e = RviEmissionSigner.Emit("b", MakeAnchor(), "grove", SampleImpulses(), D, E, N);
            e.EmissionHashBlake2bHex.Should().Be(first.EmissionHashBlake2bHex);
        }
    }
}
