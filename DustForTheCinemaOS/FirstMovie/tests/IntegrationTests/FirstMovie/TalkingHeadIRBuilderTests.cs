// Cinema OS Phase X · M.1b.3 (KAN-18) — TalkingHeadIRBuilder unit tests.
//
// Verifies the Definition of Done:
//   #2 Takes (FirstMovieScriptBundle, ShotPlan, voiceClips, keyframes) -> RenderIR.
//   #3 Emits N image inputs + M audio inputs (M = beats with speaker) + (optional) BGM.
//   #4 Layers time-aligned: shot k starts at sum(durations[0..k-1]) ms.
//   #5 Audio graph collects voice ids from speaker beats.
//   #6 Round-trip canonical 30-beat script with stub paths -> sum(layer.durMs) == 300_000.
//   Determinism: building twice with the same inputs produces the same IR.

using System.Text.Json;
using FluentAssertions;
using OrchestratorService.Services.FirstMovie;
using SharedLibrary.Director;
using SharedLibrary.FirstMovie;
using Xunit;

namespace IntegrationTests.FirstMovie;

public sealed class TalkingHeadIRBuilderTests
{
    private static (FirstMovieScriptBundle bundle, ShotPlan plan,
                    Dictionary<string, string> keyframes, Dictionary<string, string> voices)
        BuildCanonicalFixtures()
    {
        var bundle = new FirstMovieScriptBundle(
            ScriptId:         CanonicalScript.ScriptId,
            Title:            CanonicalScript.Title,
            Genre:            FirstMovieGenre.LongFormMythologyDialogue,
            TotalDurationSec: CanonicalScript.TotalDurationSec,
            Speakers:         new[] { "narrator", "arjuna", "krishna" },
            Beats:            CanonicalScript.Beats);

        // Build a deterministic ShotPlan stub mirroring the canonical 30 beats.
        var shots = new List<ShotEntry>(CanonicalScript.Beats.Count);
        for (int i = 0; i < CanonicalScript.Beats.Count; i++)
        {
            var b = CanonicalScript.Beats[i];
            shots.Add(new ShotEntry(
                Index:         i,
                BeatId:        b.Id,
                SceneId:       b.SceneId,
                Engine:        ShotEngine.TalkingCharacter2D,
                Shot:          ShotType.Medium,
                Lens:          Lens.Portrait50mm,
                Camera:        CameraMove.Static,
                Lighting:      "rim-golden",
                DurationSec:   b.DurationSec,
                VoiceSpeaker:  b.Speaker,
                LipSync:       !string.IsNullOrWhiteSpace(b.Speaker),
                Emotion:       b.Emotion,
                BgmMood:       BgmMood.Reflective,
                CutToNext:     CutStyle.HardCut,
                EnvironmentId: b.EnvironmentId,
                Characters:    b.Characters,
                Dialogue:      b.DialogueText,
                Notes:         null));
        }

        var plan = new ShotPlan(
            PlanId:              "plan_test_kan18",
            ScriptId:            CanonicalScript.ScriptId,
            TotalDurationSec:    CanonicalScript.TotalDurationSec,
            Shots:               shots,
            CognitiveBundleHash: "deadbeef" + new string('0', 56));

        var keyframes = CanonicalScript.Beats
            .ToDictionary(b => b.Id, b => $"/data/firstmovie/keyframes/{b.Id}.png");
        var voices = CanonicalScript.Beats
            .Where(b => !string.IsNullOrWhiteSpace(b.Speaker))
            .ToDictionary(b => b.Id, b => $"/data/firstmovie/voices/{b.Id}.wav");

        return (bundle, plan, keyframes, voices);
    }

    [Fact]
    public void Build_CanonicalScript_TotalLayerDuration_Equals_300_000_ms()
    {
        var (bundle, plan, keyframes, voices) = BuildCanonicalFixtures();

        var ir = TalkingHeadIRBuilder.Build(bundle, plan, keyframes, voices, bgmPath: null);

        TalkingHeadIRBuilder.TotalDurationMs(ir).Should().Be(300_000);
    }

    [Fact]
    public void Build_CanonicalScript_ImageInput_PerShot_AudioInput_PerSpeakerBeat()
    {
        var (bundle, plan, keyframes, voices) = BuildCanonicalFixtures();

        var ir = TalkingHeadIRBuilder.Build(bundle, plan, keyframes, voices, bgmPath: null);

        ir.Inputs.Count(i => i.Kind == "image").Should().Be(plan.Shots.Count);

        var expectedVoiceCount = plan.Shots.Count(s => !string.IsNullOrWhiteSpace(s.VoiceSpeaker));
        ir.Inputs.Count(i => i.Kind == "audio").Should().Be(expectedVoiceCount);
    }

    [Fact]
    public void Build_Layers_AreTimeContiguous_StartingAtZero()
    {
        var (bundle, plan, keyframes, voices) = BuildCanonicalFixtures();

        var ir = TalkingHeadIRBuilder.Build(bundle, plan, keyframes, voices, bgmPath: null);

        long cursor = 0;
        foreach (var l in ir.Layers.OrderBy(l => l.Order))
        {
            long.Parse(l.Params["startMs"]).Should().Be(cursor);
            cursor += long.Parse(l.Params["durMs"]);
        }
        cursor.Should().Be(300_000);
    }

    [Fact]
    public void Build_AudioGraph_ListsAllSpeakerVoiceIds()
    {
        var (bundle, plan, keyframes, voices) = BuildCanonicalFixtures();

        var ir = TalkingHeadIRBuilder.Build(bundle, plan, keyframes, voices, bgmPath: null);

        var expectedIds = plan.Shots
            .Where(s => !string.IsNullOrWhiteSpace(s.VoiceSpeaker))
            .OrderBy(s => s.Index)
            .Select(s => $"voice_{s.Index:D4}")
            .ToList();

        ir.Audio.VoiceInputIds.Should().Equal(expectedIds);
        ir.Audio.MusicInputId.Should().BeNull();
    }

    [Fact]
    public void Build_Twice_With_Same_Inputs_Produces_Byte_Identical_Json()
    {
        var (bundle, plan, keyframes, voices) = BuildCanonicalFixtures();

        var ir1 = TalkingHeadIRBuilder.Build(bundle, plan, keyframes, voices, bgmPath: null);
        var ir2 = TalkingHeadIRBuilder.Build(bundle, plan, keyframes, voices, bgmPath: null);

        var opts = new JsonSerializerOptions { WriteIndented = false };
        var j1 = JsonSerializer.Serialize(ir1, opts);
        var j2 = JsonSerializer.Serialize(ir2, opts);

        j1.Should().Be(j2);
    }

    [Fact]
    public void Build_Throws_When_Plan_Total_Mismatches_Bundle()
    {
        var (bundle, plan, keyframes, voices) = BuildCanonicalFixtures();

        var badPlan = plan with
        {
            Shots = plan.Shots.Take(plan.Shots.Count - 1).ToList()
        };

        var act = () => TalkingHeadIRBuilder.Build(bundle, badPlan, keyframes, voices);
        act.Should().Throw<InvalidOperationException>().WithMessage("*refusing to build IR*");
    }

    [Fact]
    public void Build_Throws_When_Keyframe_Missing_For_Beat()
    {
        var (bundle, plan, keyframes, voices) = BuildCanonicalFixtures();

        var partial = keyframes.Where(k => k.Key != "b15").ToDictionary(k => k.Key, k => k.Value);

        var act = () => TalkingHeadIRBuilder.Build(bundle, plan, partial, voices);
        act.Should().Throw<InvalidOperationException>().WithMessage("*Missing keyframe for beat b15*");
    }
}
