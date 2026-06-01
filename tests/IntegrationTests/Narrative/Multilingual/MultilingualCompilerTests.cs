using System;
using System.Linq;
using FluentAssertions;
using IntegrationTests.Narrative.Conducting;
using SharedLibrary.Narrative.Audio;
using SharedLibrary.Narrative.Conducting;
using SharedLibrary.Narrative.Conversation;
using SharedLibrary.Narrative.Multilingual;
using Xunit;

namespace IntegrationTests.Narrative.Multilingual;

/// <summary>BNOS Commit 10 — tests for <see cref="MultilingualCompiler"/>.</summary>
public class MultilingualCompilerTests
{
    private static readonly IMultilingualCompiler Compiler = MultilingualCompiler.WithDefaults();

    private static ConductionRequest WithConversation(int t0Dur = 4, int t1Dur = 5)
    {
        var plan = TestNarrativePlanBuilder.Linear("plan_ml");
        var t0 = new DialogueTurn("turn_0", "b_1", "hero", "run for shelter", "fear", 0.7, t0Dur);
        var t1 = new DialogueTurn("turn_1", "b_1", "elder", "stay calm now", "calm", 0.4, t1Dur);
        var graph = ConversationGraph.Create(
            new[] { t0, t1 },
            new[] { new ConversationEdge("turn_0", "turn_1", ConversationEdgeKind.Sequential, 0) });
        return new ConductionRequest(plan, TestNarrativePlanBuilder.SimpleBeats(), "Hollywood", graph);
    }

    private static ConductionRequest Silent()
    {
        var plan = TestNarrativePlanBuilder.Linear("plan_silent");
        return new ConductionRequest(plan, TestNarrativePlanBuilder.SimpleBeats(), "Hollywood");
    }

    [Fact]
    public void Localise_To_Same_Language_Preserves_Dialogue_Text()
    {
        var req = WithConversation();
        var result = Compiler.Localise(req, "en-IN", "en-IN");

        result.Language.Code.Should().Be("en-IN");
        result.Request.ConversationGraph!.Turns
            .Select(t => t.Text)
            .Should().Equal("run for shelter", "stay calm now");
    }

    [Fact]
    public void Localise_To_Different_Language_Tags_Each_Turn()
    {
        var req = WithConversation();
        var result = Compiler.Localise(req, "en-IN", "hi-IN");

        result.Language.Code.Should().Be("hi-IN");
        result.Request.ConversationGraph!.Turns
            .Select(t => t.Text)
            .Should().Equal("[hi-IN] run for shelter", "[hi-IN] stay calm now");
    }

    [Fact]
    public void Localise_Stamps_AlignmentsByTurnId_For_Every_Turn()
    {
        var req = WithConversation();
        var result = Compiler.Localise(req, "en-IN", "te-IN");

        result.Request.AlignmentsByTurnId.Should().NotBeNull();
        result.Request.AlignmentsByTurnId!.Should().ContainKeys("turn_0", "turn_1");
        result.PhonemesByTurnId.Should().ContainKeys("turn_0", "turn_1");

        // Audio drives timing — aligned duration is at least the original.
        foreach (var (id, aligned) in result.Request.AlignmentsByTurnId!)
        {
            aligned.ActualDurationSeconds.Should().BeGreaterThan(0);
            result.PhonemesByTurnId[id].Should().NotBeEmpty();
        }
    }

    [Fact]
    public void Localise_Silent_Plan_Returns_Same_Request_Tagged_With_Language()
    {
        var req = Silent();
        var result = Compiler.Localise(req, "en-IN", "hi-IN");

        result.Request.Should().BeSameAs(req); // silent plans are language-invariant
        result.Language.Code.Should().Be("hi-IN");
        result.PhonemesByTurnId.Should().BeEmpty();
    }

    [Fact]
    public void Localise_Is_Deterministic_For_Fixed_Inputs()
    {
        var req = WithConversation();
        var a = Compiler.Localise(req, "en-IN", "hi-IN");
        var b = Compiler.Localise(req, "en-IN", "hi-IN");

        a.Request.ConversationGraph!.Turns.Select(t => t.Text)
            .Should().Equal(b.Request.ConversationGraph!.Turns.Select(t => t.Text));
        foreach (var key in a.Request.AlignmentsByTurnId!.Keys)
        {
            a.Request.AlignmentsByTurnId[key].ActualDurationSeconds
                .Should().Be(b.Request.AlignmentsByTurnId![key].ActualDurationSeconds);
        }
    }

    [Fact]
    public void Localise_Throws_On_Unknown_Target_Language()
    {
        var req = WithConversation();
        Action act = () => Compiler.Localise(req, "en-IN", "xx-XX");
        act.Should().Throw<System.Collections.Generic.KeyNotFoundException>();
    }

    [Theory]
    [InlineData("", "hi-IN")]
    [InlineData("en-IN", "")]
    public void Localise_Rejects_Blank_Codes(string src, string tgt)
    {
        var req = WithConversation();
        Action act = () => Compiler.Localise(req, src, tgt);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Localise_Rejects_Null_Request()
    {
        Action act = () => Compiler.Localise(null!, "en-IN", "hi-IN");
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Ctor_Rejects_Null_Dependencies()
    {
        var reg = LanguageProfileRegistry.WithEmbeddedDefaults();
        Action a1 = () => new MultilingualCompiler(null!, IdentityTranslator.Instance, DeterministicPhonemeGenerator.Instance, PhonemeAligner.Instance);
        Action a2 = () => new MultilingualCompiler(reg, null!, DeterministicPhonemeGenerator.Instance, PhonemeAligner.Instance);
        Action a3 = () => new MultilingualCompiler(reg, IdentityTranslator.Instance, null!, PhonemeAligner.Instance);
        Action a4 = () => new MultilingualCompiler(reg, IdentityTranslator.Instance, DeterministicPhonemeGenerator.Instance, null!);
        a1.Should().Throw<ArgumentNullException>();
        a2.Should().Throw<ArgumentNullException>();
        a3.Should().Throw<ArgumentNullException>();
        a4.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Localise_Preserves_Conversation_Edges()
    {
        var req = WithConversation();
        var result = Compiler.Localise(req, "en-IN", "te-IN");

        result.Request.ConversationGraph!.Edges.Should().HaveCount(req.ConversationGraph!.Edges.Count);
        result.Request.ConversationGraph.Edges[0].Kind.Should().Be(ConversationEdgeKind.Sequential);
    }

    [Fact]
    public void Localise_Preserves_Plan_And_Beats_And_StyleProfile()
    {
        var req = WithConversation();
        var result = Compiler.Localise(req, "en-IN", "hi-IN");

        result.Request.Plan.Should().BeSameAs(req.Plan);
        result.Request.Beats.Should().BeSameAs(req.Beats);
        result.Request.StyleProfileName.Should().Be("Hollywood");
    }
}
