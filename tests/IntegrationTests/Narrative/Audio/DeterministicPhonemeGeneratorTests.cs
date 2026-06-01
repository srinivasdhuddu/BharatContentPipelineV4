using System;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Narrative.Audio;
using Xunit;

namespace IntegrationTests.Narrative.Audio;

/// <summary>BNOS Commit 6 — tests for <see cref="DeterministicPhonemeGenerator"/>.</summary>
public class DeterministicPhonemeGeneratorTests
{
    private static readonly IDeterministicPhonemeGenerator Gen = DeterministicPhonemeGenerator.Instance;

    [Fact]
    public void Empty_Text_Yields_Single_Silence_Filling_Duration()
    {
        var ph = Gen.Generate(string.Empty, 3.0, "en-IN");
        ph.Should().HaveCount(1);
        ph[0].P.Should().Be("_");
        ph[0].T.Should().Be(0.0);
        ph[0].DurationSeconds.Should().Be(3.0);
    }

    [Fact]
    public void Whitespace_Or_Punctuation_Only_Text_Yields_Single_Silence()
    {
        var ph = Gen.Generate("  ?!,.  ", 2.0, "en-IN");
        ph.Should().HaveCount(1);
        ph[0].P.Should().Be("_");
        ph[0].DurationSeconds.Should().Be(2.0);
    }

    [Fact]
    public void Single_Word_Yields_One_Phoneme_Per_Letter_Uppercased()
    {
        var ph = Gen.Generate("hi", 1.0, "en-IN");
        ph.Select(p => p.P).Should().Equal("H", "I");
    }

    [Fact]
    public void Multiple_Words_Insert_Underscore_Silence_Between_Words_Only()
    {
        var ph = Gen.Generate("hi yo", 2.0, "en-IN");
        ph.Select(p => p.P).Should().Equal("H", "I", "_", "Y", "O");
    }

    [Fact]
    public void Punctuation_Is_Stripped()
    {
        var ph = Gen.Generate("hi, yo!", 2.0, "en-IN");
        ph.Select(p => p.P).Should().Equal("H", "I", "_", "Y", "O");
    }

    [Fact]
    public void Phoneme_Times_Are_Monotonic_Non_Decreasing_From_Zero()
    {
        var ph = Gen.Generate("hello world", 5.0, "en-IN");
        ph[0].T.Should().Be(0.0);
        for (var i = 1; i < ph.Count; i++)
            ph[i].T.Should().BeGreaterThanOrEqualTo(ph[i - 1].T);
    }

    [Fact]
    public void Total_Duration_Is_Exact_To_The_Target()
    {
        var ph = Gen.Generate("hello world", 5.0, "en-IN");
        var lastEnd = ph[^1].T + ph[^1].DurationSeconds;
        lastEnd.Should().BeApproximately(5.0, 1e-9);
    }

    [Fact]
    public void Same_Inputs_Yield_Identical_Output_Determinism()
    {
        var a = Gen.Generate("the quick brown fox", 4.2, "en-IN");
        var b = Gen.Generate("the quick brown fox", 4.2, "en-IN");
        a.Should().Equal(b);
    }

    [Fact]
    public void Different_Language_Same_Text_Same_Duration_Currently_Yields_Same_Output()
    {
        // Language is reserved/forwarded but does not yet alter the symbol stream.
        var en = Gen.Generate("hello", 1.0, "en-IN");
        var hi = Gen.Generate("hello", 1.0, "hi-IN");
        en.Should().Equal(hi);
    }

    [Fact]
    public void Null_Text_Throws()
    {
        var act = () => Gen.Generate(null!, 1.0, "en-IN");
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Null_Language_Throws()
    {
        var act = () => Gen.Generate("hi", 1.0, null!);
        act.Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-0.001)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void NonPositive_Or_NonFinite_Duration_Throws(double bad)
    {
        var act = () => Gen.Generate("hi", bad, "en-IN");
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Phoneme_Durations_Are_All_Positive()
    {
        var ph = Gen.Generate("hello world", 5.0, "en-IN");
        ph.Should().OnlyContain(p => p.DurationSeconds > 0.0);
    }
}
