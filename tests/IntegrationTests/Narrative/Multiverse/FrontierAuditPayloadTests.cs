using System.Collections.Generic;
using System.Text.Json;
using FluentAssertions;
using SharedLibrary.Narrative.Graph;
using SharedLibrary.Narrative.Multiverse;
using Xunit;

namespace IntegrationTests.Narrative.Multiverse;

/// <summary>BNOS Post-G5 — pins <see cref="FrontierAuditPayload"/>.</summary>
public sealed class FrontierAuditPayloadTests
{
    private static NarrativeGraph EmptyGraph() => new(System.Array.Empty<NarrativeNode>(), System.Array.Empty<NarrativeEdge>());

    private static GraphVariant V(string label) => new(EmptyGraph(), label, $"desc-{label}");

    [Fact]
    public void Encode_Produces_Versioned_Prefix()
    {
        var winner = V("inject_conflict");
        var winnerScore = MultiObjectiveScore.Create(0.7, 0.6, 0.5, 0.5, 0.5);
        var loser = V("adjust_duration");
        var loserScore = MultiObjectiveScore.Create(0.4, 0.4, 0.4, 0.4, 0.4); // dominated

        var scored = new List<(GraphVariant, MultiObjectiveScore)> { (winner, winnerScore), (loser, loserScore) };
        var sel = ParetoSelector.Select(scored, MultiObjectiveWeights.Default)!;

        var encoded = FrontierAuditPayload.Encode(scored, sel, "human-readable note");

        encoded.Should().StartWith(FrontierAuditPayload.Prefix + " ");
        encoded.Should().Contain(" :: human-readable note");
    }

    [Fact]
    public void Encode_TryParse_Roundtrips_Schema_V1()
    {
        var winner = V("inject_conflict");
        var winnerScore = MultiObjectiveScore.Create(0.7, 0.6, 0.5, 0.5, 0.5);
        var sibling = V("change_emotion");
        var siblingScore = MultiObjectiveScore.Create(0.4, 0.9, 0.5, 0.5, 0.5); // non-dominated tradeoff
        var loser = V("adjust_duration");
        var loserScore = MultiObjectiveScore.Create(0.3, 0.3, 0.3, 0.3, 0.3); // strictly dominated by both

        var scored = new List<(GraphVariant, MultiObjectiveScore)>
            { (winner, winnerScore), (sibling, siblingScore), (loser, loserScore) };
        var sel = ParetoSelector.Select(scored, MultiObjectiveWeights.Default)!;

        var encoded = FrontierAuditPayload.Encode(scored, sel, "diag");

        FrontierAuditPayload.TryParse(encoded, out var payload, out var human).Should().BeTrue();
        payload.Should().NotBeNull();
        payload!.v.Should().Be(FrontierAuditPayload.SchemaVersion);
        payload.winner.Should().Be(sel.Variant.MutatorLabel);
        payload.frontier.Should().HaveCount(2);
        payload.dropped.Should().ContainSingle().Which.Should().Be("adjust_duration");
        human.Should().Be("diag");
    }

    [Fact]
    public void TryParse_Rejects_Missing_Prefix()
    {
        FrontierAuditPayload.TryParse("hello world", out var p, out _).Should().BeFalse();
        p.Should().BeNull();
    }

    [Fact]
    public void TryParse_Rejects_Malformed_Json()
    {
        FrontierAuditPayload.TryParse(FrontierAuditPayload.Prefix + " not-json :: x", out var p, out _).Should().BeFalse();
        p.Should().BeNull();
    }

    [Fact]
    public void TryParse_Returns_Empty_HumanDescription_When_No_Separator()
    {
        var winner = V("inject_conflict");
        var winnerScore = MultiObjectiveScore.Create(0.7, 0.6, 0.5, 0.5, 0.5);
        var scored = new List<(GraphVariant, MultiObjectiveScore)> { (winner, winnerScore) };
        var sel = ParetoSelector.Select(scored, MultiObjectiveWeights.Default)!;

        var encoded = FrontierAuditPayload.Encode(scored, sel, "");
        // Strip the human-description chunk.
        var strippedIdx = encoded.IndexOf(" :: ");
        var strippedRaw = encoded.Substring(0, strippedIdx);

        FrontierAuditPayload.TryParse(strippedRaw, out var p, out var human).Should().BeTrue();
        p.Should().NotBeNull();
        human.Should().BeEmpty();
    }

    [Fact]
    public void Encode_Json_Body_Is_Single_Line_Compact()
    {
        var winner = V("inject_conflict");
        var winnerScore = MultiObjectiveScore.Create(0.7, 0.6, 0.5, 0.5, 0.5);
        var scored = new List<(GraphVariant, MultiObjectiveScore)> { (winner, winnerScore) };
        var sel = ParetoSelector.Select(scored, MultiObjectiveWeights.Default)!;

        var encoded = FrontierAuditPayload.Encode(scored, sel, "x");
        encoded.Should().NotContain("\n");
        encoded.Should().NotContain("\r");
    }

    [Fact]
    public void Encode_Scores_Rounded_To_Four_Decimals()
    {
        var winner = V("inject_conflict");
        var winnerScore = MultiObjectiveScore.Create(0.123456789, 0.5, 0.5, 0.5, 0.5);
        var scored = new List<(GraphVariant, MultiObjectiveScore)> { (winner, winnerScore) };
        var sel = ParetoSelector.Select(scored, MultiObjectiveWeights.Default)!;

        var encoded = FrontierAuditPayload.Encode(scored, sel, "x");
        FrontierAuditPayload.TryParse(encoded, out var p, out _).Should().BeTrue();
        p!.frontier[0].s[0].Should().Be(0.1235);
    }
}
