// E7.M2 — ProceduralOrchestrator + MotifArrangementSigner tests (KAN-221).

using System;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Music.V1.Motif;
using SharedLibrary.Intelligence.Music.V1.Orchestrator;
using Xunit;

namespace IntegrationTests.Music;

[Trait("Phase", "Real-M2")]
public sealed class ProceduralOrchestratorTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static MotifIdentity SignedMotif(string id = "krishna-flute-v1", string notes = "Ni|Re|Ga|Ma#|Pa|Dha|Ni|Sa")
    {
        var unsigned = new MotifIdentity(
            Schema: MotifIdentity.SchemaTag,
            MotifId: id,
            Name: "test",
            Raga: "yaman",
            Tala: "teen-taal",
            MoodTag: "devotional",
            IntentTag: "test",
            SourceFamily: "owned-ip.midi.v1",
            NotesCanonical: notes,
            MotifHashBlake2b: "",
            SignatureHex: "");
        return MotifIdentitySigner.Sign(unsigned, D, E, N);
    }

    [Fact]
    public void Arrange_ReturnsExpectedEventCount()
    {
        var motif = SignedMotif();
        var arr = ProceduralOrchestrator.Arrange(motif, E, N, seed: 42L, tempoBpm: 110, barCount: 4, beatsPerBar: 4);
        arr.NoteEvents.Length.Should().Be(16);
        arr.Schema.Should().Be(MotifArrangement.SchemaTag);
        arr.MotifId.Should().Be(motif.MotifId);
        arr.MotifHashBlake2b.Should().Be(motif.MotifHashBlake2b);
        arr.Seed.Should().Be(42L);
        arr.TempoBpm.Should().Be(110);
        arr.BarCount.Should().Be(4);
        arr.BeatsPerBar.Should().Be(4);
    }

    [Fact]
    public void Arrange_IsDeterministic_SameInputs_SameOutput()
    {
        var motif = SignedMotif();
        var a = ProceduralOrchestrator.Arrange(motif, E, N, 7L, 120, 2, 4);
        var b = ProceduralOrchestrator.Arrange(motif, E, N, 7L, 120, 2, 4);
        a.NoteEvents.SequenceEqual(b.NoteEvents).Should().BeTrue();
    }

    [Fact]
    public void Arrange_DifferentSeed_DifferentStemAssignments()
    {
        var motif = SignedMotif();
        var a = ProceduralOrchestrator.Arrange(motif, E, N, 1L, 120, 4, 4);
        var b = ProceduralOrchestrator.Arrange(motif, E, N, 2L, 120, 4, 4);
        // Scale-degree skeleton stays identical for same notes & beats.
        a.NoteEvents.Select(n => n.ScaleDegreeIndex)
            .SequenceEqual(b.NoteEvents.Select(n => n.ScaleDegreeIndex))
            .Should().BeTrue();
        // But stem assignment must differ for at least one event.
        var stemsDiffer = a.NoteEvents.Zip(b.NoteEvents, (x, y) => x.StemTag != y.StemTag).Any(d => d);
        stemsDiffer.Should().BeTrue();
    }

    [Fact]
    public void Arrange_ScaleDegrees_CycleThroughTokens()
    {
        var motif = SignedMotif(notes: "A|B|C");
        var arr = ProceduralOrchestrator.Arrange(motif, E, N, 0L, 100, 2, 3);
        arr.NoteEvents.Select(n => n.ScaleDegreeIndex).Should().Equal(0, 1, 2, 0, 1, 2);
    }

    [Fact]
    public void Arrange_NoteStartTicks_AreContiguousQuarterNotes()
    {
        var motif = SignedMotif();
        var arr = ProceduralOrchestrator.Arrange(motif, E, N, 0L, 120, 2, 4);
        for (int i = 0; i < arr.NoteEvents.Length; i++)
        {
            arr.NoteEvents[i].StartTickQuarter.Should().Be(i * (long)MotifArrangement.PulsesPerQuarter);
            arr.NoteEvents[i].DurationTicks.Should().Be(MotifArrangement.PulsesPerQuarter);
        }
    }

    [Fact]
    public void Arrange_AllStems_AreCanonicalNames()
    {
        var motif = SignedMotif();
        var arr = ProceduralOrchestrator.Arrange(motif, E, N, 11L, 120, 8, 4);
        var allowed = new[] { MotifArrangement.StemLead, MotifArrangement.StemPad, MotifArrangement.StemPerc, MotifArrangement.StemBass };
        arr.NoteEvents.All(n => allowed.Contains(n.StemTag)).Should().BeTrue();
    }

    [Fact]
    public void Arrange_VelocityFractions_AreInRange()
    {
        var motif = SignedMotif();
        var arr = ProceduralOrchestrator.Arrange(motif, E, N, 13L, 120, 4, 4);
        arr.NoteEvents.All(n => n.VelocityFraction >= 0.6 && n.VelocityFraction < 1.0).Should().BeTrue();
    }

    [Fact]
    public void Arrange_UnsignedMotif_Throws()
    {
        var unsigned = new MotifIdentity(
            Schema: MotifIdentity.SchemaTag,
            MotifId: "x", Name: "x", Raga: "y", Tala: "t", MoodTag: "m",
            IntentTag: "i", SourceFamily: "s", NotesCanonical: "A|B",
            MotifHashBlake2b: "", SignatureHex: "");
        FluentActions.Invoking(() =>
            ProceduralOrchestrator.Arrange(unsigned, E, N, 0L, 120, 1, 1))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*refuse-unsigned-motif*");
    }

    [Fact]
    public void Arrange_TamperedMotif_Throws()
    {
        var motif = SignedMotif();
        var tampered = motif with { Name = "tampered" };
        FluentActions.Invoking(() =>
            ProceduralOrchestrator.Arrange(tampered, E, N, 0L, 120, 1, 1))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*refuse-tampered-motif*");
    }

    [Fact]
    public void Arrange_NullMotif_Throws()
    {
        FluentActions.Invoking(() =>
            ProceduralOrchestrator.Arrange(null!, E, N, 0L, 120, 1, 1))
            .Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [InlineData(0, 4, 4)]
    [InlineData(-1, 4, 4)]
    [InlineData(120, 0, 4)]
    [InlineData(120, -2, 4)]
    [InlineData(120, 4, 0)]
    public void Arrange_BadDimensions_Throws(int tempo, int bars, int beats)
    {
        var motif = SignedMotif();
        FluentActions.Invoking(() =>
            ProceduralOrchestrator.Arrange(motif, E, N, 0L, tempo, bars, beats))
            .Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Arrange_EmptyNotes_Throws()
    {
        // Sign a motif with empty notes.
        var unsigned = new MotifIdentity(
            Schema: MotifIdentity.SchemaTag,
            MotifId: "empty", Name: "x", Raga: "y", Tala: "t", MoodTag: "m",
            IntentTag: "i", SourceFamily: "s", NotesCanonical: "",
            MotifHashBlake2b: "", SignatureHex: "");
        var signed = MotifIdentitySigner.Sign(unsigned, D, E, N);
        FluentActions.Invoking(() =>
            ProceduralOrchestrator.Arrange(signed, E, N, 0L, 120, 1, 1))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*notes-canonical-empty*");
    }

    [Fact]
    public void ArrangementSigner_SignVerify_Roundtrip()
    {
        var motif = SignedMotif();
        var arr = ProceduralOrchestrator.Arrange(motif, E, N, 5L, 120, 2, 4);
        var signed = MotifArrangementSigner.Sign(arr, D, E, N);
        signed.ArrangementHashBlake2b.Length.Should().Be(64);
        signed.SignatureHex.Should().NotBeNullOrEmpty();
        MotifArrangementSigner.Verify(signed, E, N).Should().BeTrue();
    }

    [Fact]
    public void ArrangementSigner_TamperSeed_Fails()
    {
        var motif = SignedMotif();
        var arr = ProceduralOrchestrator.Arrange(motif, E, N, 5L, 120, 2, 4);
        var signed = MotifArrangementSigner.Sign(arr, D, E, N);
        var tampered = signed with { Seed = 99L };
        MotifArrangementSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void ArrangementSigner_TamperNoteEvent_Fails()
    {
        var motif = SignedMotif();
        var arr = ProceduralOrchestrator.Arrange(motif, E, N, 5L, 120, 2, 4);
        var signed = MotifArrangementSigner.Sign(arr, D, E, N);
        var mutated = signed.NoteEvents.SetItem(0, signed.NoteEvents[0] with { VelocityFraction = 0.99 });
        var tampered = signed with { NoteEvents = mutated };
        MotifArrangementSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void ArrangementSigner_TamperTempo_Fails()
    {
        var motif = SignedMotif();
        var arr = ProceduralOrchestrator.Arrange(motif, E, N, 5L, 120, 2, 4);
        var signed = MotifArrangementSigner.Sign(arr, D, E, N);
        MotifArrangementSigner.Verify(signed with { TempoBpm = 90 }, E, N).Should().BeFalse();
    }

    [Fact]
    public void ArrangementSigner_NullArg_Throws()
    {
        FluentActions.Invoking(() => MotifArrangementSigner.Sign(null!, D, E, N))
            .Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Reason_Helper_PrefixesNs()
    {
        ProceduralOrchestrator.Reason("ok").Should().Be("cinema.music.real.orchestrator|ok");
    }
}
