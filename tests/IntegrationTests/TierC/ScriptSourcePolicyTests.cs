// Tier-C · Phase C4 — ScriptSourcePolicy gate.
//
// Reason-trace under test: tierc.script.source.<axis>
//
// Gates the lock-plan rule that distinguishes:
//   * KeyMissing → silent fallback OK.
//   * Cached / AzureFresh → success paths.
//   * HttpError / BadShape / ParseError → MUST throw, never silent.

using FluentAssertions;
using Xunit;

namespace IntegrationTests.TierC;

public sealed class ScriptSourcePolicyTests
{
    private const string Ns = "tierc.script.source";

    [Fact]
    public void AzureFresh_Tags_GptFiveTwoChat_AndDoesNotThrow()
    {
        var v = ScriptSourcePolicy.Classify(ScriptCallOutcome.AzureFresh);
        v.Tag.Should().Be("gpt-5.2-chat");
        v.MustThrow.Should().BeFalse();
        v.Reason.Should().StartWith($"[{Ns}.azureFresh]");
    }

    [Fact]
    public void Cached_Tags_Cache_AndDoesNotThrow()
    {
        var v = ScriptSourcePolicy.Classify(ScriptCallOutcome.Cached);
        v.Tag.Should().Be("cache");
        v.MustThrow.Should().BeFalse();
        v.Reason.Should().StartWith($"[{Ns}.cache]");
    }

    [Fact]
    public void KeyMissing_Tags_HardcodedFallback_AndDoesNotThrow()
    {
        var v = ScriptSourcePolicy.Classify(ScriptCallOutcome.KeyMissing);
        v.Tag.Should().Be("hardcoded-fallback (no-azure-key)");
        v.MustThrow.Should().BeFalse();
        v.Reason.Should().StartWith($"[{Ns}.keyMissing]");
    }

    [Theory]
    [InlineData(ScriptCallOutcome.HttpError,  "httpError")]
    [InlineData(ScriptCallOutcome.BadShape,   "badShape")]
    [InlineData(ScriptCallOutcome.ParseError, "parseError")]
    public void CallFailures_Demand_Throw_AndCarryNsPrefix(ScriptCallOutcome outcome, string axis)
    {
        var v = ScriptSourcePolicy.Classify(outcome, detail: "stub-detail");
        v.MustThrow.Should().BeTrue($"[{Ns}.{axis}] silent fallback is forbidden by Phase C4 lock plan");
        v.Tag.Should().BeEmpty($"[{Ns}.{axis}] no tag is emitted on the failure path");
        v.Reason.Should().StartWith($"[{Ns}.{axis}]");
        v.Reason.Should().Contain("stub-detail");
    }

    [Fact]
    public void FromHttpStatus_Maps2xx_To_AzureFresh()
    {
        ScriptSourcePolicy.FromHttpStatus(200).Should().Be(ScriptCallOutcome.AzureFresh);
        ScriptSourcePolicy.FromHttpStatus(204).Should().Be(ScriptCallOutcome.AzureFresh);
    }

    [Theory]
    [InlineData(400)]
    [InlineData(401)]
    [InlineData(429)]
    [InlineData(500)]
    [InlineData(502)]
    public void FromHttpStatus_MapsNon2xx_To_HttpError(int code)
    {
        ScriptSourcePolicy.FromHttpStatus(code).Should().Be(ScriptCallOutcome.HttpError);
    }

    [Fact]
    public void FormatHttpDetail_IsAzurePrefixed_AndTruncatesLongBodies()
    {
        var detail = ScriptSourcePolicy.FormatHttpDetail(400, new string('x', 500));
        detail.Should().StartWith("azure-400: ");
        detail.Length.Should().BeLessThan(500);
        detail.Should().EndWith("…");
    }

    [Fact]
    public void FormatHttpDetail_HandlesNullBody()
    {
        ScriptSourcePolicy.FormatHttpDetail(503, null).Should().Be("azure-503: (no body)");
    }

    [Fact]
    public void Classify_ThrowsOnUnknownOutcome()
    {
        var act = () => ScriptSourcePolicy.Classify((ScriptCallOutcome)999);
        act.Should().Throw<ArgumentOutOfRangeException>()
           .WithMessage($"*[{Ns}.unknown]*");
    }
}
