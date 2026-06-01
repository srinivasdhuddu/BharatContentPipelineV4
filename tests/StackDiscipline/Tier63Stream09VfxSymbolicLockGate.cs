// Bharat Cinema OS · Tier 6.3 / Stream 09 — VFX Symbolic Lexicon lock gate.
// Env: RUN_TIER6_3_STREAM09_VFX_LOCK=1
// (Class name uses "Stream09" — no "live" substring.)

using System;
using System.Globalization;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Rvi.V1.Symbolic;
using Xunit;

namespace StackDiscipline.Tier63Stream09VfxSymbolicLockGate;

public sealed class Tier63Stream09VfxSymbolicLockGate
{
    private const string NsLexicon = "cinema.rvi.symbolic.lexicon";
    private const string NsActivator = "cinema.rvi.symbolic.activator";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_TIER6_3_STREAM09_VFX_LOCK") == "1";

    private static EnsEmotionalTensor MakeEns(string beatId,
        double tension = 0.5, double divinity = 0.5, double grief = 0.2, double intimacy = 0.4,
        double awe = 0.3, double fear = 0.2, double hope = 0.6, double warPressure = 0.3) =>
        EnsEmotionalTensorSigner.Sign(EnsEmotionalTensorSigner.Assemble(
            beatId, tension, divinity, grief, intimacy, awe, fear, hope, warPressure), D, E, N);

    // ── ungated structural pins ──────────────────────────────────────
    [Fact] public void Schema_Entry_Pinned()    => VfxSymbolEntry.SchemaTag.Should().Be("cinema.rvi.symbolic.entry.v1");
    [Fact] public void Schema_Lexicon_Pinned()  => VfxSymbolicLexicon.SchemaTag.Should().Be("cinema.rvi.symbolic.lexicon.v1");
    [Fact] public void Schema_Packet_Pinned()   => VfxSymbolicActivationPacket.SchemaTag.Should().Be("cinema.rvi.symbolic.packet.v1");
    [Fact] public void Ns_Lexicon_Pinned()      => VfxSymbolicLexiconSigner.Ns.Should().Be(NsLexicon);
    [Fact] public void Ns_Activator_Pinned()    => VfxSymbolicActivator.Ns.Should().Be(NsActivator);
    [Fact] public void Reason_Format_Lexicon()  => VfxSymbolicLexiconSigner.Reason("x").Should().Be(NsLexicon + "/x");
    [Fact] public void Reason_Format_Activator()=> VfxSymbolicActivator.Reason("x").Should().Be(NsActivator + "/x");
    [Fact] public void SymbolCode_Count_Three() => VfxSymbolCodeExtensions.ExpectedCount.Should().Be(3);
    [Fact] public void Lane_Count_Seventeen()   => NativityLaneExtensions.ExpectedCount.Should().Be(17);
    [Fact] public void Expected_Entries_51()    => VfxSymbolicLexicon.ExpectedEntryCount.Should().Be(51);

    // ── env-gated facts ──────────────────────────────────────────────
    [Fact] public void Canonical_Mint_Has_51_Entries()
    {
        if (!Active) return;
        var lex = VfxSymbolicLexiconSigner.MintCanonical();
        lex.EntryCount.Should().Be(51);
        lex.Entries.Should().HaveCount(51);
    }

    [Fact] public void Canonical_Entries_Strictly_Ascending()
    {
        if (!Active) return;
        var lex = VfxSymbolicLexiconSigner.MintCanonical();
        for (int i = 1; i < lex.Entries.Count; i++)
        {
            var a = lex.Entries[i - 1]; var b = lex.Entries[i];
            int cmp = a.LaneOrdinal.CompareTo(b.LaneOrdinal);
            if (cmp == 0) cmp = a.SymbolOrdinal.CompareTo(b.SymbolOrdinal);
            cmp.Should().BeLessThan(0, $"entry {i-1} must sort before {i}");
        }
    }

    [Fact] public void Canonical_All_17_Lanes_All_3_Symbols_Present()
    {
        if (!Active) return;
        var lex = VfxSymbolicLexiconSigner.MintCanonical();
        foreach (var lane in Enum.GetValues<NativityLane>())
            foreach (var sym in Enum.GetValues<VfxSymbolCode>())
                lex.Entries.Should().ContainSingle(e => e.Lane == lane && e.Symbol == sym);
    }

    [Fact] public void Sign_Verify_RoundTrip()
    {
        if (!Active) return;
        var signed = VfxSymbolicLexiconSigner.Sign(VfxSymbolicLexiconSigner.MintCanonical(), D, E, N);
        VfxSymbolicLexiconSigner.Verify(signed, E, N).Should().BeTrue();
        signed.ManifestHashBlake2b.Should().NotBeNullOrEmpty();
        signed.SignatureHex.Should().NotBeNullOrEmpty();
    }

    [Fact] public void Lexicon_Tamper_Breaks_Verify()
    {
        if (!Active) return;
        var signed = VfxSymbolicLexiconSigner.Sign(VfxSymbolicLexiconSigner.MintCanonical(), D, E, N);
        var tampered = signed with { Entries = signed.Entries.Select((e, i) => i == 0 ? e with { BaseStrength = 0.99 } : e).ToList() };
        VfxSymbolicLexiconSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact] public void Below_Threshold_Tensor_Zero_Activations()
    {
        if (!Active) return;
        var lex = VfxSymbolicLexiconSigner.Sign(VfxSymbolicLexiconSigner.MintCanonical(), D, E, N);
        // all axes below 0.30 (the lowest threshold = DivineHalo 0.30)
        var t = MakeEns("b-low", tension: 0.1, divinity: 0.1, grief: 0.1, intimacy: 0.1, awe: 0.1, fear: 0.1, hope: 0.1, warPressure: 0.1);
        var pkt = VfxSymbolicActivator.Activate(t, NativityLane.N01Telugu, lex, D, E, N);
        VfxSymbolicActivator.Verify(pkt, E, N).Should().BeTrue();
        pkt.ActivationCount.Should().Be(0);
    }

    [Fact] public void High_Divinity_Triggers_DivineHalo()
    {
        if (!Active) return;
        var lex = VfxSymbolicLexiconSigner.Sign(VfxSymbolicLexiconSigner.MintCanonical(), D, E, N);
        var t = MakeEns("b-div", tension: 0.0, divinity: 0.95, grief: 0.0, intimacy: 0.0, awe: 0.1, fear: 0.0, hope: 0.0, warPressure: 0.0);
        var pkt = VfxSymbolicActivator.Activate(t, NativityLane.N13Sanskrit, lex, D, E, N);
        VfxSymbolicActivator.Verify(pkt, E, N).Should().BeTrue();
        pkt.Activations.Should().ContainSingle(a => a.SymbolTag == "divine-halo");
        pkt.Activations.Single().ActivationStrength.Should().BeGreaterThan(0.4);
    }

    [Fact] public void High_WarPressure_Triggers_WrathStorm()
    {
        if (!Active) return;
        var lex = VfxSymbolicLexiconSigner.Sign(VfxSymbolicLexiconSigner.MintCanonical(), D, E, N);
        var t = MakeEns("b-war", tension: 0.0, divinity: 0.0, grief: 0.0, intimacy: 0.0, awe: 0.0, fear: 0.0, hope: 0.0, warPressure: 0.95);
        var pkt = VfxSymbolicActivator.Activate(t, NativityLane.N02Hindi, lex, D, E, N);
        VfxSymbolicActivator.Verify(pkt, E, N).Should().BeTrue();
        pkt.Activations.Should().ContainSingle(a => a.SymbolTag == "wrath-storm");
    }

    [Fact] public void Unverified_Lexicon_Refused()
    {
        if (!Active) return;
        var unsigned = VfxSymbolicLexiconSigner.MintCanonical(); // hash + sig empty
        var t = MakeEns("b-1");
        var act = () => VfxSymbolicActivator.Activate(t, NativityLane.N01Telugu, unsigned, D, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage($"*{NsActivator}/lexicon-verify-failed*");
    }

    [Fact] public void Unsigned_Tensor_Refused()
    {
        if (!Active) return;
        var lex = VfxSymbolicLexiconSigner.Sign(VfxSymbolicLexiconSigner.MintCanonical(), D, E, N);
        var unsigned = EnsEmotionalTensorSigner.Assemble("b-x", 0.5, 0.5, 0.2, 0.4, 0.3, 0.2, 0.6, 0.3);
        var act = () => VfxSymbolicActivator.Activate(unsigned, NativityLane.N03Tamil, lex, D, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage($"*{NsActivator}/tensor-unsigned*");
    }

    [Fact] public void Determinism_Replay_Same_Inputs_Same_Hash()
    {
        if (!Active) return;
        var lex = VfxSymbolicLexiconSigner.Sign(VfxSymbolicLexiconSigner.MintCanonical(), D, E, N);
        var t = MakeEns("b-det", divinity: 0.85, awe: 0.75, warPressure: 0.65);
        var p1 = VfxSymbolicActivator.Activate(t, NativityLane.N05Malayalam, lex, D, E, N);
        var p2 = VfxSymbolicActivator.Activate(t, NativityLane.N05Malayalam, lex, D, E, N);
        p1.PacketHashBlake2b.Should().Be(p2.PacketHashBlake2b);
        p1.SignatureHex.Should().Be(p2.SignatureHex);
    }

    [Fact] public void Different_Lane_Different_Packet()
    {
        if (!Active) return;
        var lex = VfxSymbolicLexiconSigner.Sign(VfxSymbolicLexiconSigner.MintCanonical(), D, E, N);
        var t = MakeEns("b-lane", divinity: 0.8);
        var pT = VfxSymbolicActivator.Activate(t, NativityLane.N01Telugu, lex, D, E, N);
        var pH = VfxSymbolicActivator.Activate(t, NativityLane.N02Hindi, lex, D, E, N);
        pT.PacketHashBlake2b.Should().NotBe(pH.PacketHashBlake2b);
        pT.LaneOrdinal.Should().Be(1);
        pH.LaneOrdinal.Should().Be(2);
    }

    [Fact] public void Packet_Activation_Tamper_Breaks_Verify()
    {
        if (!Active) return;
        var lex = VfxSymbolicLexiconSigner.Sign(VfxSymbolicLexiconSigner.MintCanonical(), D, E, N);
        var t = MakeEns("b-tamper", divinity: 0.9, awe: 0.8, warPressure: 0.7);
        var pkt = VfxSymbolicActivator.Activate(t, NativityLane.N01Telugu, lex, D, E, N);
        var inflated = pkt with
        {
            Activations = pkt.Activations.Select(a => a with { ActivationStrength = Math.Min(1.0, a.ActivationStrength + 0.05) }).ToList()
        };
        VfxSymbolicActivator.Verify(inflated, E, N).Should().BeFalse();
    }

    [Fact] public void All_17_Lanes_Activatable_With_Strong_Tensor()
    {
        if (!Active) return;
        var lex = VfxSymbolicLexiconSigner.Sign(VfxSymbolicLexiconSigner.MintCanonical(), D, E, N);
        var t = MakeEns("b-all", divinity: 0.9, awe: 0.9, warPressure: 0.9);
        foreach (var lane in Enum.GetValues<NativityLane>())
        {
            var pkt = VfxSymbolicActivator.Activate(t, lane, lex, D, E, N);
            VfxSymbolicActivator.Verify(pkt, E, N).Should().BeTrue($"lane {lane} must verify");
            pkt.ActivationCount.Should().Be(3, $"all 3 symbols should fire above threshold for lane {lane}");
        }
    }
}
