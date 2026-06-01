using System;
using System.Collections.Generic;
using FluentAssertions;
using SharedLibrary.Narrative.Mutation;
using Xunit;

namespace IntegrationTests.Narrative.Mutation;

public sealed class ValidatorLabelMapperTests
{
    [Fact]
    public void Reduce_Empty_Returns_Null()
    {
        ValidatorLabelMapper.Reduce(Array.Empty<string>()).Should().BeNull();
        ValidatorLabelMapper.Reduce(null).Should().BeNull();
        ValidatorLabelMapper.Reduce(new[] { "", "  " }).Should().BeNull();
    }

    [Theory]
    [InlineData("clip",         ValidatorLabelMapper.LabelOffPrompt)]
    [InlineData("insightface",  ValidatorLabelMapper.LabelIdentityDrift)]
    [InlineData("syncnet",      ValidatorLabelMapper.LabelLipsyncDrift)]
    [InlineData("brisque",      ValidatorLabelMapper.LabelLowQuality)]
    [InlineData("aesthetic",    ValidatorLabelMapper.LabelLowAesthetic)]
    [InlineData("phash",        ValidatorLabelMapper.LabelPhashDiscontinuity)]
    public void Reduce_Single_Failure_Maps_To_Locked_Label(string scorer, string expectedLabel)
    {
        ValidatorLabelMapper.Reduce(new[] { scorer }).Should().Be(expectedLabel);
    }

    [Fact]
    public void Reduce_Multiple_Failures_Picks_Highest_Priority()
    {
        // Locked priority: insightface > clip > syncnet > brisque > aesthetic > phash.
        var failures = new[] { "phash", "clip", "aesthetic", "insightface" };
        ValidatorLabelMapper.Reduce(failures).Should().Be(ValidatorLabelMapper.LabelIdentityDrift);

        var noFace = new[] { "phash", "syncnet", "aesthetic" };
        ValidatorLabelMapper.Reduce(noFace).Should().Be(ValidatorLabelMapper.LabelLipsyncDrift);
    }

    [Fact]
    public void Reduce_Is_Case_Insensitive()
    {
        ValidatorLabelMapper.Reduce(new[] { "InsightFace" })
            .Should().Be(ValidatorLabelMapper.LabelIdentityDrift);
        ValidatorLabelMapper.Reduce(new[] { "CLIP", "PHASH" })
            .Should().Be(ValidatorLabelMapper.LabelOffPrompt);
    }

    [Fact]
    public void Reduce_Unknown_Scorer_Surfaces_Sentinel()
    {
        ValidatorLabelMapper.Reduce(new[] { "rorschach" })
            .Should().Be("unknown-validator");
    }

    [Fact]
    public void BuildContext_Returns_Null_When_Nothing_Failed()
    {
        ValidatorLabelMapper.BuildContext(Array.Empty<string>()).Should().BeNull();
    }

    [Fact]
    public void BuildContext_Stamps_Caller_Anchors()
    {
        var ctx = ValidatorLabelMapper.BuildContext(
            new[] { "clip" },
            currentTimeSeconds: 42,
            targetNodeId: "node_x",
            diagnosticMessage: "diag");

        ctx.Should().NotBeNull();
        ctx!.ValidatorLabel.Should().Be(ValidatorLabelMapper.LabelOffPrompt);
        ctx.CurrentTimeSeconds.Should().Be(42);
        ctx.TargetNodeId.Should().Be("node_x");
        ctx.DiagnosticMessage.Should().Be("diag");
    }

    [Fact]
    public void Priority_Table_Is_Locked()
    {
        // BNOS Commit 13 — "intent" slotted between syncnet and brisque.
        // BNOS Commit 14 — "audience" + "cognitive" slotted just below "intent".
        // BNOS Commit 15 — "memory" + "foreshadow" slotted just below "intent",
        // ABOVE audience (narrative-integrity gaps trump psychological signals).
        ValidatorLabelMapper.Priority.Should().Equal(
            "insightface", "clip", "syncnet", "intent",
            "memory", "foreshadow",
            "audience", "cognitive",
            "brisque", "aesthetic", "phash");
        ValidatorLabelMapper.ScorerToLabel.Keys.Should().BeEquivalentTo(
            new[] { "clip", "insightface", "syncnet", "intent",
                    "memory", "foreshadow",
                    "audience", "cognitive",
                    "brisque", "aesthetic", "phash" });
    }

    [Fact]
    public void Memory_Pseudo_Scorers_Reduce_To_Locked_Labels()
    {
        ValidatorLabelMapper.Reduce(new[] { "memory" })
            .Should().Be(ValidatorLabelMapper.LabelUnresolvedThread);
        ValidatorLabelMapper.Reduce(new[] { "foreshadow" })
            .Should().Be(ValidatorLabelMapper.LabelDanglingForeshadow);
        // Priority: intent beats memory beats foreshadow beats audience.
        ValidatorLabelMapper.Reduce(new[] { "audience", "foreshadow", "memory", "intent" })
            .Should().Be(ValidatorLabelMapper.LabelIntentStakesMismatch);
        ValidatorLabelMapper.Reduce(new[] { "audience", "foreshadow", "memory" })
            .Should().Be(ValidatorLabelMapper.LabelUnresolvedThread);
    }
}
