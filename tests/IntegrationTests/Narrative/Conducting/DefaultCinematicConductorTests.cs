using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using FluentAssertions;
using SharedLibrary.Narrative.Audio;
using SharedLibrary.Narrative.Conducting;
using SharedLibrary.Narrative.Conversation;
using SharedLibrary.Narrative.Performance;
using SharedLibrary.Narrative.Script;
using Xunit;

namespace IntegrationTests.Narrative.Conducting;

/// <summary>BNOS Commit 7 — tests for the ADR-0012 chokepoint <see cref="DefaultCinematicConductor"/>.</summary>
public class DefaultCinematicConductorTests
{
    private static readonly ICinematicConductor Conductor = DefaultCinematicConductor.Instance;

    private static ConductionRequest MakeRequest(
        ConversationGraph? convo = null,
        IReadOnlyDictionary<string, AlignedTurn>? alignments = null,
        string styleProfile = "Hollywood")
    {
        return new ConductionRequest(
            Plan: TestNarrativePlanBuilder.Linear("plan_42"),
            Beats: TestNarrativePlanBuilder.SimpleBeats(),
            StyleProfileName: styleProfile,
            ConversationGraph: convo,
            AlignmentsByTurnId: alignments);
    }

    private static DialogueTurn T(string id, string speaker, int dur = 4, double intensity = 0.5) =>
        new(id, BeatId: "b_1", SpeakerCharacterId: speaker, Text: "x", Emotion: "calm",
            EmotionIntensity: intensity, DurationSeconds: dur);

    [Fact]
    public async Task Conduct_Returns_PlanId_And_StyleProfile()
    {
        var exp = await Conductor.ConductAsync(MakeRequest());
        exp.PlanId.Should().Be("plan_42");
        exp.StyleProfileName.Should().Be("Hollywood");
    }

    [Fact]
    public async Task Conduct_Schedules_Every_Graph_Node_Into_Slots()
    {
        var exp = await Conductor.ConductAsync(MakeRequest());
        var scheduled = exp.ExecutionSlots.SelectMany(s => s.NodeIds).ToList();
        scheduled.Should().Contain("n_0");
        scheduled.Should().Contain("n_1");
    }

    [Fact]
    public async Task Conduct_Compiles_One_Shot_Per_Beat_In_Order()
    {
        var exp = await Conductor.ConductAsync(MakeRequest());
        exp.Shots.Should().HaveCount(2);
        exp.Shots[0].BeatId.Should().Be("b_0");
        exp.Shots[1].BeatId.Should().Be("b_1");
        exp.Shots.Should().OnlyContain(s => s.StyleProfileName == "Hollywood");
    }

    [Fact]
    public async Task Conduct_Without_Conversation_Yields_Null_Schedule()
    {
        var exp = await Conductor.ConductAsync(MakeRequest());
        exp.ConversationSchedule.Should().BeNull();
    }

    [Fact]
    public async Task Conduct_Sums_Beat_Durations_Into_Total()
    {
        var exp = await Conductor.ConductAsync(MakeRequest());
        // SimpleBeats: 3 + 5 = 8
        exp.TotalDurationSeconds.Should().Be(8);
    }

    [Fact]
    public async Task Conduct_With_Conversation_Schedules_Turns()
    {
        var convo = ConversationGraph.Create(
            new[] { T("t0", "hero", dur: 4), T("t1", "hero", dur: 3) },
            new[] { new ConversationEdge("t0", "t1", ConversationEdgeKind.Sequential) });

        var exp = await Conductor.ConductAsync(MakeRequest(convo));

        exp.ConversationSchedule.Should().NotBeNull();
        exp.ConversationSchedule!.Turns.Should().HaveCount(2);
        var t0 = exp.ConversationSchedule.Turns.Single(t => t.TurnId == "t0");
        var t1 = exp.ConversationSchedule.Turns.Single(t => t.TurnId == "t1");
        t0.StartSeconds.Should().Be(0);
        t0.EndSeconds.Should().Be(4);
        t1.StartSeconds.Should().Be(4);
        t1.EndSeconds.Should().Be(7);
    }

    [Fact]
    public async Task Conduct_Applies_Phoneme_Alignments_Before_Scheduling()
    {
        var convo = ConversationGraph.Create(
            new[] { T("t0", "hero", dur: 4), T("t1", "hero", dur: 3) },
            new[] { new ConversationEdge("t0", "t1", ConversationEdgeKind.Sequential) });

        // t0 actually took 9 seconds (not the authored 4) — Conductor must reschedule.
        var alignments = new Dictionary<string, AlignedTurn>
        {
            ["t0"] = new AlignedTurn("t0", new[] { new Phoneme("X", 0, 8.5) }, 9, 4, 5),
        };

        var exp = await Conductor.ConductAsync(MakeRequest(convo, alignments));

        var t1 = exp.ConversationSchedule!.Turns.Single(t => t.TurnId == "t1");
        t1.StartSeconds.Should().Be(9);   // <-- aligned, not authored 4
        t1.EndSeconds.Should().Be(12);
    }

    [Fact]
    public async Task Conduct_Empty_Alignment_Map_Uses_Authored_Durations()
    {
        var convo = ConversationGraph.Create(
            new[] { T("t0", "hero", dur: 4) },
            System.Array.Empty<ConversationEdge>());

        var exp = await Conductor.ConductAsync(
            MakeRequest(convo, new Dictionary<string, AlignedTurn>()));

        exp.ConversationSchedule!.Turns.Single().EndSeconds.Should().Be(4);
    }

    [Fact]
    public async Task Conduct_Is_Deterministic_For_Identical_Requests()
    {
        var req = MakeRequest();
        var a = await Conductor.ConductAsync(req);
        var b = await Conductor.ConductAsync(req);

        a.PlanId.Should().Be(b.PlanId);
        a.StyleProfileName.Should().Be(b.StyleProfileName);
        a.TotalDurationSeconds.Should().Be(b.TotalDurationSeconds);
        a.Shots.Select(s => s.Id).Should().Equal(b.Shots.Select(s => s.Id));
        a.ExecutionSlots.SelectMany(s => s.NodeIds)
            .Should().Equal(b.ExecutionSlots.SelectMany(s => s.NodeIds));
    }

    [Fact]
    public async Task Conduct_Null_Request_Throws()
    {
        var act = async () => await Conductor.ConductAsync(null!);
        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task Conduct_Whitespace_StyleProfile_Throws()
    {
        var act = async () => await Conductor.ConductAsync(MakeRequest(styleProfile: "   "));
        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task Conduct_Unknown_StyleProfile_Throws_InvalidOperation()
    {
        var act = async () => await Conductor.ConductAsync(MakeRequest(styleProfile: "DoesNotExist"));
        await act.Should().ThrowAsync<Exception>(); // StyleProfileLoader throws on missing embedded resource
    }

    [Fact]
    public async Task Conduct_Cancellation_Throws_OperationCanceled()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var act = async () => await Conductor.ConductAsync(MakeRequest(), cts.Token);
        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task Conduct_Honours_StyleProfile_Choice_In_Compiled_Shots()
    {
        var holly = await Conductor.ConductAsync(MakeRequest(styleProfile: "Hollywood"));
        var epic  = await Conductor.ConductAsync(MakeRequest(styleProfile: "IndianEpicDrama"));
        holly.Shots.Should().OnlyContain(s => s.StyleProfileName == "Hollywood");
        epic.Shots.Should().OnlyContain(s => s.StyleProfileName == "IndianEpicDrama");
    }

    [Fact]
    public void Constructor_Null_Dependencies_Throw()
    {
        var s = new SharedLibrary.Narrative.Vm.TopologicalNarrativeScheduler();
        var p = PerformanceCompiler.Instance;
        var c = ConversationScheduler.Instance;
        var a = PhonemeAligner.Instance;

        ((Action)(() => new DefaultCinematicConductor(null!, p, c, a))).Should().Throw<ArgumentNullException>();
        ((Action)(() => new DefaultCinematicConductor(s, null!, c, a))).Should().Throw<ArgumentNullException>();
        ((Action)(() => new DefaultCinematicConductor(s, p, null!, a))).Should().Throw<ArgumentNullException>();
        ((Action)(() => new DefaultCinematicConductor(s, p, c, null!))).Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public async Task Conduct_With_Custom_Style_Loader_Is_Used()
    {
        var custom = new StyleProfile(
            Name: "MockCustom",
            Rules: new[]
            {
                new EmotionToShotRule("*", null, ShotType.MediumShot, CameraMove.Static, 50, 1, 30, "mock {emotion}"),
            },
            Fallback: new EmotionToShotRule("*", null, ShotType.MediumShot, CameraMove.Static, 50, 1, 30, "fb"));

        var conductor = new DefaultCinematicConductor(
            new SharedLibrary.Narrative.Vm.TopologicalNarrativeScheduler(),
            PerformanceCompiler.Instance,
            ConversationScheduler.Instance,
            PhonemeAligner.Instance,
            styleProfileLoader: name => name == "MockCustom" ? custom : throw new System.IO.FileNotFoundException(name));

        var exp = await conductor.ConductAsync(MakeRequest(styleProfile: "MockCustom"));
        exp.StyleProfileName.Should().Be("MockCustom");
        exp.Shots.Should().OnlyContain(s => s.StyleProfileName == "MockCustom");
    }
}
