// Bharat Master P0d — CCG · CameraDirector tests.
//
// Pure-static, no I/O. Reason-trace ns "cinema.ccg.camera".

using CinemaOS.Ccg;
using CinemaOS.Eci;

namespace IntegrationTests.CinemaOS;

[Trait("Tier", "C")]
[Trait("Phase", "Master-P0d")]
public sealed class CameraDirectorTests
{
    private const string Ns = "cinema.ccg.camera.test";

    [Fact]
    public void Establishing_Beat_Always_Wide_Establishing_Framing()
    {
        foreach (var axis in Enum.GetValues<EmotionAxis>())
        {
            var s = CameraDirector.Resolve(axis, StoryBeat.Establishing, 0);
            Assert.Equal(CameraFraming.Establishing, s.Framing);
        }
    }

    [Fact]
    public void Dialogue_With_Two_Or_More_Characters_Is_TwoShot()
    {
        var s = CameraDirector.Resolve(
            EmotionAxis.Calm, StoryBeat.Dialogue, 2, "Krishna.rig");
        Assert.Equal(CameraFraming.TwoShot, s.Framing);
    }

    [Fact]
    public void Dialogue_With_One_Character_Is_Medium()
    {
        var s = CameraDirector.Resolve(
            EmotionAxis.Calm, StoryBeat.Dialogue, 1, "Arjuna.rig");
        Assert.Equal(CameraFraming.Medium, s.Framing);
    }

    [Fact]
    public void Reflection_Beat_Is_ExtremeClose_With_Tighter_Aperture()
    {
        var calm = CameraDirector.Resolve(
            EmotionAxis.Calm, StoryBeat.Establishing, 1, "Krishna.rig");
        var refl = CameraDirector.Resolve(
            EmotionAxis.Calm, StoryBeat.Reflection, 1, "Krishna.rig");
        Assert.Equal(CameraFraming.ExtremeClose, refl.Framing);
        Assert.True(refl.FStop > calm.FStop,
            $"[{Ns}] reflection f-stop {refl.FStop} should be tighter than baseline {calm.FStop}");
    }

    [Fact]
    public void Climax_Loosens_Aperture_Compared_To_Resolution()
    {
        var resolution = CameraDirector.Resolve(
            EmotionAxis.Courage, StoryBeat.Resolution, 1, "Arjuna.rig");
        var climax = CameraDirector.Resolve(
            EmotionAxis.Courage, StoryBeat.Climax, 1, "Arjuna.rig");
        Assert.True(climax.FStop < resolution.FStop,
            $"[{Ns}] climax f-stop {climax.FStop} should be looser than resolution {resolution.FStop}");
    }

    [Fact]
    public void Fury_Has_Highest_Shake_Amplitude_Of_All_Axes()
    {
        var fury = CameraDirector.Resolve(
            EmotionAxis.Fury, StoryBeat.Climax, 1, "Bhima.rig");
        foreach (var axis in Enum.GetValues<EmotionAxis>())
        {
            if (axis == EmotionAxis.Fury) continue;
            var other = CameraDirector.Resolve(axis, StoryBeat.Climax, 1, "x");
            Assert.True(fury.ShakeAmplitude >= other.ShakeAmplitude,
                $"[{Ns}] Fury shake {fury.ShakeAmplitude} must dominate {axis} {other.ShakeAmplitude}");
        }
    }

    [Fact]
    public void Resolver_Is_Deterministic_Same_Inputs_Same_State()
    {
        // Charter rule #4.
        for (var k = 0; k < 5; k++)
        {
            foreach (var axis in Enum.GetValues<EmotionAxis>())
            {
                foreach (var beat in Enum.GetValues<StoryBeat>())
                {
                    var a = CameraDirector.Resolve(axis, beat, 1, "rig.A");
                    var b = CameraDirector.Resolve(axis, beat, 1, "rig.A");
                    Assert.Equal(a, b);
                }
            }
        }
    }

    [Fact]
    public void Reason_Echoes_Namespace_And_Axis_Beat_Framing()
    {
        var s = CameraDirector.Resolve(
            EmotionAxis.Wonder, StoryBeat.Reveal, 1, "Krishna.rig");
        Assert.StartsWith("cinema.ccg.camera", s.Reason);
        Assert.Contains("axis=Wonder", s.Reason);
        Assert.Contains("beat=Reveal", s.Reason);
        Assert.Contains("framing=", s.Reason);
    }

    [Fact]
    public void Negative_CharacterCount_Is_Clamped_To_Zero()
    {
        var a = CameraDirector.Resolve(EmotionAxis.Calm, StoryBeat.Dialogue, -3, "x");
        var b = CameraDirector.Resolve(EmotionAxis.Calm, StoryBeat.Dialogue,  0, "x");
        Assert.Equal(a.Framing, b.Framing);
        Assert.Equal(a.Reason,  b.Reason);
    }

    [Fact]
    public void Null_Subject_Becomes_Empty_String_Not_Null()
    {
        var s = CameraDirector.Resolve(EmotionAxis.Calm, StoryBeat.Establishing, 0, null);
        Assert.NotNull(s.TrackingSubject);
        Assert.Equal(string.Empty, s.TrackingSubject);
        Assert.Equal(string.Empty, s.FocusTargetObject);
    }

    [Fact]
    public void Subject_Is_Passed_Through_To_Both_Focus_And_Tracking()
    {
        var s = CameraDirector.Resolve(
            EmotionAxis.Love, StoryBeat.Dialogue, 2, "Radha.rig");
        Assert.Equal("Radha.rig", s.TrackingSubject);
        Assert.Equal("Radha.rig", s.FocusTargetObject);
    }

    [Fact]
    public void CameraDirectorState_Is_Sealed_PrimaryCtor()
    {
        Assert.True(typeof(CameraDirectorState).IsSealed);
    }
}
