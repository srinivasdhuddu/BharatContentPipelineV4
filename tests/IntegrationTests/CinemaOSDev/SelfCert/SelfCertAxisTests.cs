// Bharat Cinema OS · Stage-1 Development · E0.5.S1 tests — Self-Cert
// axis constants stability.

using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Intelligence.Lab.SelfCert;

namespace IntegrationTests.CinemaOSDev.SelfCert;

[Trait("Phase", "Dev-S1")]
public sealed class SelfCertAxisTests
{
    [Fact]
    public void All_Contains_Exactly_Thirteen_Axes()
    {
        Assert.Equal(13, SelfCertAxis.All.Length);
    }

    [Fact]
    public void All_Axis_Identifiers_Are_Unique()
    {
        var set = new HashSet<string>(SelfCertAxis.All);
        Assert.Equal(SelfCertAxis.All.Length, set.Count);
    }

    [Fact]
    public void All_Axis_Identifiers_Are_Non_Empty()
    {
        Assert.All(SelfCertAxis.All, a => Assert.False(string.IsNullOrWhiteSpace(a)));
    }

    [Fact]
    public void Video_Axes_Are_Five()
    {
        var video = SelfCertAxis.All.Where(a => a.StartsWith("video.")).ToArray();
        Assert.Equal(5, video.Length);
    }

    [Fact]
    public void Audio_Axes_Are_Four()
    {
        var audio = SelfCertAxis.All.Where(a => a.StartsWith("audio.")).ToArray();
        Assert.Equal(4, audio.Length);
    }

    [Fact]
    public void Narrative_Axes_Are_Four()
    {
        var narr = SelfCertAxis.All.Where(a => a.StartsWith("narrative.")).ToArray();
        Assert.Equal(4, narr.Length);
    }

    [Fact]
    public void Frozen_Axis_Identifiers_Stable_Bytewise()
    {
        // Receipts already signed in the wild depend on these EXACT strings.
        Assert.Equal("video.motionEnergy",   SelfCertAxis.VideoMotionEnergy);
        Assert.Equal("video.frozenFrame",    SelfCertAxis.VideoFrozenFrame);
        Assert.Equal("video.scenePacing",    SelfCertAxis.VideoScenePacing);
        Assert.Equal("video.exposure",       SelfCertAxis.VideoExposure);
        Assert.Equal("video.facePresence",   SelfCertAxis.VideoFacePresence);
        Assert.Equal("audio.lufs",           SelfCertAxis.AudioLufs);
        Assert.Equal("audio.truePeak",       SelfCertAxis.AudioTruePeak);
        Assert.Equal("audio.silenceRatio",   SelfCertAxis.AudioSilenceRatio);
        Assert.Equal("audio.voiceVsMusic",   SelfCertAxis.AudioVoiceVsMusic);
        Assert.Equal("narrative.hook",         SelfCertAxis.NarrativeHook);
        Assert.Equal("narrative.keptPromise",  SelfCertAxis.NarrativeKeptPromise);
        Assert.Equal("narrative.beatOnMusic",  SelfCertAxis.NarrativeBeatOnMusic);
        Assert.Equal("narrative.reflective",   SelfCertAxis.NarrativeReflective);
    }

    [Fact]
    public void Reason_Echoes_Ns_And_Axis()
    {
        var r = SelfCertAxis.Reason(SelfCertAxis.VideoMotionEnergy, "score=0.42|threshold=0.02");
        Assert.Contains("cinema.dev.selfcert.scaffold", r);
        Assert.Contains("axis=video.motionEnergy", r);
        Assert.Contains("score=0.42", r);
    }
}
