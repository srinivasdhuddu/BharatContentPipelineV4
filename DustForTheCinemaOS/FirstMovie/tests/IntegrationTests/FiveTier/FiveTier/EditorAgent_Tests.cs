// Bharat Five-Tier Local Cinematic Epic — Editor Agent unit tests.
//
// Pure CPU heuristic tests — no orchestrator, no Azure, no Sarvam. Proves
// the gate would have caught the T05 podcast defect (♀ voice + ♂ portraits)
// and the synthetic "same portrait for both speakers" failure mode.
//
// Tracked as KAN-53 (R01) and KAN-55 (R02) acceptance proof.

using SharedLibrary.Director;

namespace IntegrationTests.FiveTier;

[Trait("Tier", "B")]
[Trait("Component", "EditorAgent")]
public sealed class EditorAgent_Tests
{
    private static TierABeat MaleBeat(string emotion = "calm") => new(
        emotion, "Some dialogue.",
        "Cinematic medium shot of an elder Bharat scholar with kind eyes and silver beard, simple cream shawl, painterly photoreal.",
        "PushIn");

    private static TierABeat FemaleBeat(string emotion = "calm") => new(
        emotion, "Some dialogue.",
        "Cinematic medium shot of a young Bharat woman in a saree, warm amber light, painterly photoreal, kind eyes.",
        "PushIn");

    private static TierABeat AmbiguousBeat() => new(
        "calm", "Some dialogue.",
        "Wide cinematic shot of the Saraswati river at dawn, fired-brick streets, mythic stillness.",
        "PullOut");

    [Fact(DisplayName = "R01 GenderLock — male voice + male portrait passes (forced)")]
    public void GenderLock_Male_Male_Passes()
    {
        var plan = new TierABeatPlan("t", new() { MaleBeat() });
        var report = EditorAgent.Gate(plan, _ => ("krishna", SarvamVoiceHelper.VoicePreset.PodcastGuest), forceGenderLock: true);

        report.Pass.Should().BeTrue(report.ToHumanString());
        report.Findings.Should().BeEmpty();
    }

    [Fact(DisplayName = "R01 GenderLock — single-speaker narration is exempt by default (T04/T06 path)")]
    public void GenderLock_SingleSpeaker_Narration_Skipped()
    {
        // T04/T06 case: female narrator over a male-character scene. This is
        // omniscient narration, not in-character dialogue, so R01 must NOT fire.
        var plan = new TierABeatPlan("t", new() { MaleBeat(), MaleBeat() });
        var report = EditorAgent.Gate(plan, _ => ("narrator", SarvamVoiceHelper.VoicePreset.News));

        report.Pass.Should().BeTrue(report.ToHumanString());
        report.Findings.Should().NotContain(f => f.Rule == "R01 GenderLock");
    }

    [Fact(DisplayName = "R01 GenderLock — multi-speaker female voice + male portrait fails (the T05 defect)")]
    public void GenderLock_Multispeaker_Female_Voice_Male_Portrait_Fails()
    {
        // Exact shape of the original T05 defect: narrator(arya, ♀) on host beats,
        // krishna(abhilash, ♂) on guest beats, both portraits male-coded.
        var plan = new TierABeatPlan("t", new() { MaleBeat("host"), MaleBeat("guest") });
        var report = EditorAgent.Gate(plan, i => (i % 2 == 0)
            ? ("narrator", SarvamVoiceHelper.VoicePreset.PodcastHost)
            : ("krishna",  SarvamVoiceHelper.VoicePreset.PodcastGuest));

        report.Pass.Should().BeFalse(report.ToHumanString());
        report.Findings.Should().Contain(f =>
            f.Rule == "R01 GenderLock" &&
            f.Severity == EditorSeverity.Fail &&
            f.Beat == 0);   // beat 0 = narrator + male portrait
    }

    [Fact(DisplayName = "R01 GenderLock — ambiguous portrait warns (does not fail)")]
    public void GenderLock_Ambiguous_Portrait_Warns()
    {
        var plan = new TierABeatPlan("t", new() { AmbiguousBeat() });
        var report = EditorAgent.Gate(plan, _ => ("krishna", SarvamVoiceHelper.VoicePreset.PodcastGuest), forceGenderLock: true);

        report.Pass.Should().BeTrue(report.ToHumanString());
        report.Findings.Should().Contain(f => f.Severity == EditorSeverity.Warning);
    }

    [Fact(DisplayName = "R02 TwoSpeaker — distinct portraits per speaker passes")]
    public void TwoSpeaker_DistinctPortraits_Passes()
    {
        // Host = arjuna (♂young) on even beats, guest = krishna (♂elder) on odd.
        // Two different portraits, locked per speaker — exactly the T05 v2 shape.
        var plan = new TierABeatPlan("t", new()
        {
            new("a", "h1",
                "Cinematic medium shot of a young Bharat male tech podcast host, casual saffron kurta, headphones, painterly photoreal.",
                "PushIn"),
            new("b", "g1",
                "Cinematic medium shot of an elder Bharat male scholar with silver beard, simple cream shawl, painterly photoreal.",
                "PullOut"),
            new("a", "h2",
                "Cinematic medium shot of a young Bharat male tech podcast host, casual saffron kurta, headphones, painterly photoreal.",
                "PushIn"),
            new("b", "g2",
                "Cinematic medium shot of an elder Bharat male scholar with silver beard, simple cream shawl, painterly photoreal.",
                "PullOut"),
        });

        var report = EditorAgent.Gate(plan, i => (i % 2 == 0)
            ? ("arjuna",  SarvamVoiceHelper.VoicePreset.PodcastHost)
            : ("krishna", SarvamVoiceHelper.VoicePreset.PodcastGuest));

        report.Pass.Should().BeTrue(report.ToHumanString());
    }

    [Fact(DisplayName = "R02 TwoSpeaker — same portrait for both speakers fails")]
    public void TwoSpeaker_SharedPortrait_Fails()
    {
        var samePortrait =
            "Cinematic medium shot of an elder Bharat male scholar with silver beard, simple cream shawl, painterly photoreal.";
        var plan = new TierABeatPlan("t", new()
        {
            new("a", "h", samePortrait, "PushIn"),
            new("b", "g", samePortrait, "PullOut"),
        });

        var report = EditorAgent.Gate(plan, i => (i % 2 == 0)
            ? ("arjuna",  SarvamVoiceHelper.VoicePreset.PodcastHost)
            : ("krishna", SarvamVoiceHelper.VoicePreset.PodcastGuest));

        report.Pass.Should().BeFalse(report.ToHumanString());
        report.Findings.Should().Contain(f =>
            f.Rule == "R02 TwoSpeaker" && f.Severity == EditorSeverity.Fail);
    }

    [Fact(DisplayName = "R02 TwoSpeaker — three+ speakers fails")]
    public void TwoSpeaker_TooMany_Fails()
    {
        var plan = new TierABeatPlan("t", new() { MaleBeat(), MaleBeat(), MaleBeat() });
        var speakers = new[] { "arjuna", "krishna", "narrator" };

        var report = EditorAgent.Gate(plan, i => (speakers[i], SarvamVoiceHelper.VoicePreset.News));

        report.Pass.Should().BeFalse(report.ToHumanString());
        report.Findings.Should().Contain(f =>
            f.Rule == "R02 TwoSpeaker" && f.Detail.Contains("3 distinct speakers"));
    }

    [Fact(DisplayName = "GateOrThrow — fails the test fast on Fail finding")]
    public void GateOrThrow_Throws_On_Fail()
    {
        var plan = new TierABeatPlan("t", new() { MaleBeat() });

        var act = () => EditorAgent.GateOrThrow(plan, _ => ("narrator", SarvamVoiceHelper.VoicePreset.News), forceGenderLock: true);

        act.Should().Throw<EditorAgentGateException>()
            .Which.Report.Pass.Should().BeFalse();
    }

    // ---------- V2 · R03 FreshnessAudit (KAN-57) -------------------------

    /// <summary>
    /// Lays out a fake orchestrator output tree under a temp dir with the
    /// canonical voice/, shots/, and final-mp4 layout. Returns the root.
    /// Caller is responsible for setting LastWriteTimeUtc on each file to
    /// drive the audit to the desired branch.
    /// </summary>
    private static string MakeFakeOutputTree(string testId, int beatCount, out string voiceDir, out string shotsDir, out string finalMp4)
    {
        var root = Path.Combine(Path.GetTempPath(), "bharat-editor-v2-tests", Guid.NewGuid().ToString("N"));
        voiceDir = Path.Combine(root, "voice");
        shotsDir = Path.Combine(root, "shots");
        Directory.CreateDirectory(voiceDir);
        Directory.CreateDirectory(shotsDir);
        for (int i = 1; i <= beatCount; i++)
        {
            File.WriteAllBytes(Path.Combine(voiceDir, $"{testId}_b{i:D2}.wav"),  new byte[] { 0x52, 0x49, 0x46, 0x46 });
            File.WriteAllBytes(Path.Combine(shotsDir, $"{testId}_b{i:D2}.mp4"), new byte[] { 0, 0, 0, 0x18 });
        }
        finalMp4 = Path.Combine(root, $"{testId}.mp4");
        File.WriteAllBytes(finalMp4, new byte[] { 0, 0, 0, 0x18 });
        return root;
    }

    [Fact(DisplayName = "R03 FreshnessAudit — fresh shots + fresh final mp4 passes")]
    public void Freshness_AllFresh_Passes()
    {
        var root = MakeFakeOutputTree("t", 3, out var voiceDir, out var shotsDir, out var finalMp4);
        var t0 = DateTime.UtcNow.AddMinutes(-10);
        for (int i = 1; i <= 3; i++)
        {
            File.SetLastWriteTimeUtc(Path.Combine(voiceDir, $"t_b{i:D2}.wav"),  t0);
            File.SetLastWriteTimeUtc(Path.Combine(shotsDir, $"t_b{i:D2}.mp4"), t0.AddSeconds(30));
        }
        File.SetLastWriteTimeUtc(finalMp4, t0.AddMinutes(1));

        var report = EditorAgent.PostRenderAudit("t", 3, root);

        report.Pass.Should().BeTrue(report.ToHumanString());
    }

    [Fact(DisplayName = "R03 FreshnessAudit — stale shot mp4 (older than its wav) fails — the v2 defect")]
    public void Freshness_StaleShot_Fails()
    {
        var root = MakeFakeOutputTree("t", 3, out var voiceDir, out var shotsDir, out var finalMp4);
        var t0 = DateTime.UtcNow.AddMinutes(-10);
        // Beat 2's wav is fresh, its shot mp4 is from a prior run — exactly
        // the T05 v1→v2 stale-shot regression.
        for (int i = 1; i <= 3; i++)
        {
            File.SetLastWriteTimeUtc(Path.Combine(voiceDir, $"t_b{i:D2}.wav"),  t0.AddMinutes(5));
            File.SetLastWriteTimeUtc(Path.Combine(shotsDir, $"t_b{i:D2}.mp4"), t0.AddMinutes(6));
        }
        File.SetLastWriteTimeUtc(Path.Combine(shotsDir, "t_b02.mp4"), t0); // <- stale
        File.SetLastWriteTimeUtc(finalMp4, t0.AddMinutes(7));

        var report = EditorAgent.PostRenderAudit("t", 3, root);

        report.Pass.Should().BeFalse(report.ToHumanString());
        report.Findings.Should().Contain(f =>
            f.Rule == "R03 FreshnessAudit" &&
            f.Severity == EditorSeverity.Fail &&
            f.Beat == 1 &&                                  // beat index (0-based)
            f.Detail.Contains("stale shot"));
    }

    [Fact(DisplayName = "R03 FreshnessAudit — stale final mp4 (older than newest shot) fails")]
    public void Freshness_StaleFinal_Fails()
    {
        var root = MakeFakeOutputTree("t", 2, out var voiceDir, out var shotsDir, out var finalMp4);
        var t0 = DateTime.UtcNow.AddMinutes(-10);
        for (int i = 1; i <= 2; i++)
        {
            File.SetLastWriteTimeUtc(Path.Combine(voiceDir, $"t_b{i:D2}.wav"),  t0);
            File.SetLastWriteTimeUtc(Path.Combine(shotsDir, $"t_b{i:D2}.mp4"), t0.AddMinutes(5));
        }
        File.SetLastWriteTimeUtc(finalMp4, t0); // <- final older than shots = concat skipped

        var report = EditorAgent.PostRenderAudit("t", 2, root);

        report.Pass.Should().BeFalse(report.ToHumanString());
        report.Findings.Should().Contain(f =>
            f.Rule == "R03 FreshnessAudit" &&
            f.Severity == EditorSeverity.Fail &&
            f.Beat == null &&
            f.Detail.Contains("stale final mp4"));
    }

    [Fact(DisplayName = "R03 FreshnessAudit — missing artefacts fail loud")]
    public void Freshness_Missing_Fails()
    {
        var root = MakeFakeOutputTree("t", 2, out var voiceDir, out var shotsDir, out var finalMp4);
        File.Delete(Path.Combine(shotsDir, "t_b02.mp4"));
        File.Delete(finalMp4);

        var report = EditorAgent.PostRenderAudit("t", 2, root);

        report.Pass.Should().BeFalse(report.ToHumanString());
        report.Findings.Should().Contain(f => f.Detail.Contains("shot mp4 missing"));
        report.Findings.Should().Contain(f => f.Detail.Contains("final mp4 missing"));
    }

    [Fact(DisplayName = "PostRenderAuditOrThrow — throws on stale shot")]
    public void PostRenderAuditOrThrow_Throws_OnStale()
    {
        var root = MakeFakeOutputTree("t", 1, out var voiceDir, out var shotsDir, out var finalMp4);
        var t0 = DateTime.UtcNow.AddMinutes(-10);
        File.SetLastWriteTimeUtc(Path.Combine(voiceDir, "t_b01.wav"),  t0.AddMinutes(5));
        File.SetLastWriteTimeUtc(Path.Combine(shotsDir, "t_b01.mp4"), t0);
        File.SetLastWriteTimeUtc(finalMp4, t0.AddMinutes(6));

        var act = () => EditorAgent.PostRenderAuditOrThrow("t", 1, root);

        act.Should().Throw<EditorAgentGateException>()
            .Which.Report.Findings.Should().Contain(f => f.Rule == "R03 FreshnessAudit");
    }
}
