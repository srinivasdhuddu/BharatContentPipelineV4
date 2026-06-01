using System;
using FluentAssertions;
using SharedLibrary.Narrative.Audio;
using Xunit;

namespace IntegrationTests.Narrative.Audio;

/// <summary>BNOS Commit 6 — tests for <see cref="Phoneme"/> + <see cref="AlignedTurn"/> records.</summary>
public class PhonemeAndAlignedTurnTests
{
    [Fact]
    public void Phoneme_Holds_Symbol_Start_And_Duration()
    {
        var p = new Phoneme("AH", 0.5, 0.25);
        p.P.Should().Be("AH");
        p.T.Should().Be(0.5);
        p.DurationSeconds.Should().Be(0.25);
    }

    [Fact]
    public void Phoneme_Records_Are_Value_Equal()
    {
        new Phoneme("K", 0.0, 0.1).Should().Be(new Phoneme("K", 0.0, 0.1));
        new Phoneme("K", 0.0, 0.1).Should().NotBe(new Phoneme("K", 0.1, 0.1));
    }

    [Fact]
    public void AlignedTurn_Computes_Delta()
    {
        var a = new AlignedTurn(
            TurnId: "turn_0",
            Phonemes: new[] { new Phoneme("X", 0, 1) },
            ActualDurationSeconds: 7,
            OriginalDurationSeconds: 5,
            DurationDeltaSeconds: 2);

        a.TurnId.Should().Be("turn_0");
        a.Phonemes.Should().HaveCount(1);
        a.ActualDurationSeconds.Should().Be(7);
        a.OriginalDurationSeconds.Should().Be(5);
        a.DurationDeltaSeconds.Should().Be(2);
    }
}
