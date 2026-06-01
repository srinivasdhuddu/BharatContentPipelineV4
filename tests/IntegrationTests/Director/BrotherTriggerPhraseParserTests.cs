// BCOS-D4 — Sealed final-deploy phrase + grammar facts for BrotherTriggerPhraseParser.
//
// Locks (no service, no infra):
//   1. Null / empty input → Reject under VL.cog.dir.gate.brother.
//   2. Exact "proceed brother" → PhaseAdvance.
//   3. Trailing whitespace / casing / smart-quote variants → Reject (no
//      forgiveness on the gate).
//   4. "proceed brother unlock T720 for f1-tnarc-2026" → TierUnlock with
//      Tier+FilmId surfaced.
//   5. Bad tier token → Reject with bad-tier reason.
//   6. Bad film id (uppercase / starts with hyphen / illegal char) → Reject.
//   7. "proceed brother render <FilmId>" → RenderApprove.
//   8. SEALED final-deploy phrase, byte-equal → FinalDeploy.
//   9. Final-deploy phrase mutated by trailing space / case / em-dash → Reject.
//   10. Final-deploy phrase outranks phase-advance prefix collision (it does
//       not start with "proceed brother", but the byte-equal branch is
//       evaluated first regardless).

using FluentAssertions;
using SharedLibrary.Director;

namespace IntegrationTests.Director;

public sealed class BrotherTriggerPhraseParserTests
{
    [Fact]
    public void Parse_NullInput_RejectsUnderNamespace()
    {
        var d = BrotherTriggerPhraseParser.Parse(null);
        d.Outcome.Should().Be(GateOutcome.Reject);
        d.Reason.Should().StartWith("VL.cog.dir.gate.brother:");
        d.Reason.Should().Contain("null-input");
    }

    [Fact]
    public void Parse_EmptyInput_Rejects()
    {
        var d = BrotherTriggerPhraseParser.Parse("");
        d.Outcome.Should().Be(GateOutcome.Reject);
        d.Reason.Should().Contain("empty-input");
    }

    [Fact]
    public void Parse_ExactPhaseAdvance_Succeeds()
    {
        var d = BrotherTriggerPhraseParser.Parse("proceed brother");
        d.Outcome.Should().Be(GateOutcome.PhaseAdvance);
        d.Reason.Should().Be("VL.cog.dir.gate.brother:phase-advance");
    }

    [Theory]
    [InlineData(" proceed brother")]      // leading space
    [InlineData("proceed brother ")]      // trailing space
    [InlineData("Proceed Brother")]       // case
    [InlineData("proceed  brother")]      // double space
    [InlineData("proceed brother!")]      // extra char
    public void Parse_PhaseAdvanceVariants_AllReject(string input)
    {
        BrotherTriggerPhraseParser.Parse(input).Outcome.Should().Be(GateOutcome.Reject);
    }

    [Fact]
    public void Parse_TierUnlock_ParsesTierAndFilmId()
    {
        var d = BrotherTriggerPhraseParser.Parse("proceed brother unlock T720 for f1-tnarc-2026");
        d.Outcome.Should().Be(GateOutcome.TierUnlock);
        d.Tier.Should().Be("T720");
        d.FilmId.Should().Be("f1-tnarc-2026");
        d.Reason.Should().Contain("tier-unlock");
    }

    [Theory]
    [InlineData("T720")]
    [InlineData("T1080")]
    [InlineData("T2K")]
    [InlineData("T4K")]
    public void Parse_TierUnlock_AcceptsAllFourTiers(string tier)
    {
        var d = BrotherTriggerPhraseParser.Parse($"proceed brother unlock {tier} for f1-tnarc-2026");
        d.Outcome.Should().Be(GateOutcome.TierUnlock);
        d.Tier.Should().Be(tier);
    }

    [Fact]
    public void Parse_TierUnlock_BadTier_Rejects()
    {
        var d = BrotherTriggerPhraseParser.Parse("proceed brother unlock T9000 for f1-tnarc-2026");
        d.Outcome.Should().Be(GateOutcome.Reject);
        d.Reason.Should().Contain("bad-tier=T9000");
    }

    [Theory]
    [InlineData("F1-tnarc")]            // uppercase
    [InlineData("-f1-tnarc")]           // starts with hyphen
    [InlineData("f1_tnarc")]            // underscore
    [InlineData("f1 tnarc")]            // space
    public void Parse_TierUnlock_BadFilmId_Rejects(string filmId)
    {
        var d = BrotherTriggerPhraseParser.Parse($"proceed brother unlock T720 for {filmId}");
        d.Outcome.Should().Be(GateOutcome.Reject);
        d.Reason.Should().Contain("bad-film-id=");
    }

    [Fact]
    public void Parse_TierUnlock_MissingForMarker_Rejects()
    {
        var d = BrotherTriggerPhraseParser.Parse("proceed brother unlock T720 f1-tnarc");
        d.Outcome.Should().Be(GateOutcome.Reject);
        d.Reason.Should().Contain("missing-for-marker");
    }

    [Fact]
    public void Parse_RenderApprove_ParsesFilmId()
    {
        var d = BrotherTriggerPhraseParser.Parse("proceed brother render f1-tnarc-2026");
        d.Outcome.Should().Be(GateOutcome.RenderApprove);
        d.FilmId.Should().Be("f1-tnarc-2026");
        d.Reason.Should().Contain("render-approve");
    }

    [Fact]
    public void Parse_FinalDeployPhrase_ExactByteEqual_Succeeds()
    {
        var d = BrotherTriggerPhraseParser.Parse(BrotherTriggerPhraseParser.FinalDeployPhrase);
        d.Outcome.Should().Be(GateOutcome.FinalDeploy);
        d.Reason.Should().Be("VL.cog.dir.gate.brother:final-deploy");
    }

    [Fact]
    public void Parse_FinalDeployPhrase_LiteralStringMatches_PinnedToBytes()
    {
        // Pins the phrase byte-string itself. If anyone ever paraphrases the
        // constant, this test fails — that is the charter intent.
        const string Pinned =
            "Love you brother we achieved all our product lets proceed for deploy in production";
        BrotherTriggerPhraseParser.FinalDeployPhrase.Should().Be(Pinned);
    }

    [Theory]
    [InlineData("Love you brother we achieved all our product lets proceed for deploy in production ")] // trailing space
    [InlineData("love you brother we achieved all our product lets proceed for deploy in production")]  // lowercase
    [InlineData("Love you brother we achieved all our product let's proceed for deploy in production")] // apostrophe
    [InlineData("Love you brother we achieved all our product lets proceed for deploy in Production")]  // case
    [InlineData("Love you brother we achieved all our products lets proceed for deploy in production")] // typo
    public void Parse_FinalDeployVariants_AllReject_NoForgiveness(string mutated)
    {
        BrotherTriggerPhraseParser.Parse(mutated).Outcome.Should().Be(GateOutcome.Reject);
    }

    [Fact]
    public void Parse_UnknownPhrase_Rejects()
    {
        var d = BrotherTriggerPhraseParser.Parse("hello brother");
        d.Outcome.Should().Be(GateOutcome.Reject);
        d.Reason.Should().Contain("unrecognised");
    }
}
