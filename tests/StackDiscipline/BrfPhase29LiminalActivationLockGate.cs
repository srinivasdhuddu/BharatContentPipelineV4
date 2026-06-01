// Bharat Cinema OS · Tier 5.5 · BRF Phase 29 lock gate.
//
// Env: RUN_BRF_PHASE29_LOCK=1

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.Brf.V1;
using SharedLibrary.Intelligence.GenrePolicy.V1;
using Xunit;

namespace StackDiscipline.BrfPhase29LockGate;

public sealed class BrfPhase29LiminalActivationLockGate
{
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_BRF_PHASE29_LOCK") == "1";

    private static string Hex64(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)));

    // ---- ungated pins ----

    [Fact] public void Schemas_Pinned()
    {
        LiminalThresholdTable.SchemaTag.Should().Be("cinema.world.brf.liminal.threshold.v1");
        BrfActivation        .SchemaTag.Should().Be("cinema.world.brf.activation.v1");
        LiminalThresholdTable.GenreCardinality.Should().Be(12);
    }

    [Fact] public void Namespaces_Pinned()
    {
        LiminalThresholdTableSigner.Ns.Should().Be("cinema.world.brf.liminal.threshold");
        BrfActivationKernel        .Ns.Should().Be("cinema.world.brf.activation");
    }

    [Fact] public void Mode_Enum_Contiguous()
    {
        Enum.GetValues<LiminalActivationMode>().Select(v => (int)v).OrderBy(x => x).Should().Equal(1, 2, 3);
    }

    [Fact] public void Canon_Has_All_Twelve_Genres()
    {
        var rows = LiminalThresholdCanon.CanonRows();
        rows.Count.Should().Be(12);
        rows.Select(r => r.genre).Distinct().Count().Should().Be(12);
    }

    // ---- env-gated ----

    [Fact] public void CanonicalTable_RoundTrip()
    {
        if (!Active) return;
        var table = LiminalThresholdTableSigner.BuildCanonical(D, E, N);
        LiminalThresholdTableSigner.Verify(table, E, N).Should().BeTrue();
        table.Entries.Count.Should().Be(12);
    }

    [Fact] public void Table_Refuses_Liminal_GreaterEq_Archetypal()
    {
        if (!Active) return;
        var bad = LiminalThresholdCanon.CanonRows()
            .Select(r => new LiminalThresholdEntry(r.genre, (int)r.genre, r.enterLiminal, r.enterLiminal)) // equal
            .OrderBy(e => e.GenreOrdinal).ToList();
        Action act = () => LiminalThresholdTableSigner.Mint(bad, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*arch-not-above-liminal*");
    }

    [Fact] public void Table_Refuses_Eleven_Entries()
    {
        if (!Active) return;
        var bad = LiminalThresholdCanon.CanonRows()
            .Take(11)
            .Select(r => new LiminalThresholdEntry(r.genre, (int)r.genre, r.enterLiminal, r.enterArchetypal))
            .ToList();
        Action act = () => LiminalThresholdTableSigner.Mint(bad, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*entry-count*");
    }

    [Fact] public void Activation_Below_Liminal_Returns_Ordinary()
    {
        if (!Active) return;
        var table = LiminalThresholdTableSigner.BuildCanonical(D, E, N);
        var a = BrfActivationKernel.Step(LokaAnchorId.Vrindavan, GenreId.Devotional, 0.10, table,
            Hex64("ord"), Hex64("arch"), D, E, N);
        a.Mode.Should().Be(LiminalActivationMode.Ordinary);
        BrfActivationKernel.Verify(a, E, N).Should().BeTrue();
    }

    [Fact] public void Activation_At_Or_Above_Liminal_Returns_Liminal()
    {
        if (!Active) return;
        var table = LiminalThresholdTableSigner.BuildCanonical(D, E, N);
        // Devotional liminal = 0.35
        var a = BrfActivationKernel.Step(LokaAnchorId.Vrindavan, GenreId.Devotional, 0.40, table,
            Hex64("ord"), Hex64("arch"), D, E, N);
        a.Mode.Should().Be(LiminalActivationMode.Liminal);
    }

    [Fact] public void Activation_At_Or_Above_Archetypal_Returns_Archetypal()
    {
        if (!Active) return;
        var table = LiminalThresholdTableSigner.BuildCanonical(D, E, N);
        // Devotional archetypal = 0.55
        var a = BrfActivationKernel.Step(LokaAnchorId.Vrindavan, GenreId.Devotional, 0.60, table,
            Hex64("ord"), Hex64("arch"), D, E, N);
        a.Mode.Should().Be(LiminalActivationMode.Archetypal);
    }

    [Fact] public void Activation_Replay_Deterministic()
    {
        if (!Active) return;
        var table = LiminalThresholdTableSigner.BuildCanonical(D, E, N);
        var first = BrfActivationKernel.Step(LokaAnchorId.Kurukshetra, GenreId.Mythology, 0.70, table,
            Hex64("ord"), Hex64("arch"), D, E, N);
        for (int i = 0; i < 100; i++)
        {
            var a = BrfActivationKernel.Step(LokaAnchorId.Kurukshetra, GenreId.Mythology, 0.70, table,
                Hex64("ord"), Hex64("arch"), D, E, N);
            a.CanonicalHashBlake2bHex.Should().Be(first.CanonicalHashBlake2bHex);
        }
    }

    [Fact] public void Activation_Intensity_OutOfRange_Refused()
    {
        if (!Active) return;
        var table = LiminalThresholdTableSigner.BuildCanonical(D, E, N);
        Action act = () => BrfActivationKernel.Step(LokaAnchorId.Vrindavan, GenreId.Devotional, 1.5, table,
            Hex64("ord"), Hex64("arch"), D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*intensity-oor*");
    }

    [Fact] public void Activation_BadHash_Refused()
    {
        if (!Active) return;
        var table = LiminalThresholdTableSigner.BuildCanonical(D, E, N);
        Action act = () => BrfActivationKernel.Step(LokaAnchorId.Vrindavan, GenreId.Devotional, 0.50, table,
            "tooshort", Hex64("arch"), D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*ordinary-hash-bad*");
    }

    [Fact] public void Tamper_Mode_BreaksVerify()
    {
        if (!Active) return;
        var table = LiminalThresholdTableSigner.BuildCanonical(D, E, N);
        var a = BrfActivationKernel.Step(LokaAnchorId.Vaikuntha, GenreId.Devotional, 0.40, table,
            Hex64("ord"), Hex64("arch"), D, E, N);
        a.Mode.Should().Be(LiminalActivationMode.Liminal);
        // Forge mode upward inconsistent with intensity \u2192 self-consistency check rejects.
        var forged = a with { Mode = LiminalActivationMode.Archetypal };
        BrfActivationKernel.Verify(forged, E, N).Should().BeFalse();
    }

    [Fact] public void Tamper_Threshold_BreaksVerify()
    {
        if (!Active) return;
        var table = LiminalThresholdTableSigner.BuildCanonical(D, E, N);
        var a = BrfActivationKernel.Step(LokaAnchorId.Lanka, GenreId.Action, 0.65, table,
            Hex64("ord"), Hex64("arch"), D, E, N);
        var forged = a with { LiminalThreshold = a.LiminalThreshold + 0.05 };
        BrfActivationKernel.Verify(forged, E, N).Should().BeFalse();
    }

    [Fact] public void Counterfactual_Intensity_Swing_Changes_Mode()
    {
        if (!Active) return;
        var table = LiminalThresholdTableSigner.BuildCanonical(D, E, N);
        var lo = BrfActivationKernel.Step(LokaAnchorId.Vrindavan, GenreId.Devotional, 0.10, table, Hex64("o"), Hex64("a"), D, E, N);
        var md = BrfActivationKernel.Step(LokaAnchorId.Vrindavan, GenreId.Devotional, 0.40, table, Hex64("o"), Hex64("a"), D, E, N);
        var hi = BrfActivationKernel.Step(LokaAnchorId.Vrindavan, GenreId.Devotional, 0.80, table, Hex64("o"), Hex64("a"), D, E, N);
        lo.Mode.Should().Be(LiminalActivationMode.Ordinary);
        md.Mode.Should().Be(LiminalActivationMode.Liminal);
        hi.Mode.Should().Be(LiminalActivationMode.Archetypal);
    }
}
