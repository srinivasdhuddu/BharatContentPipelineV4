// Bharat Cinema OS · Tier 6.E38 · EmergentScoreEngine lock gate.
//
// Env: RUN_E38_EMERGENT_SCORE_LOCK=1

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Brf.V1;
using SharedLibrary.Intelligence.Ecpe.V1;
using SharedLibrary.Intelligence.EmergentScore.V1;
using SharedLibrary.Intelligence.GenrePolicy.V1;
using SharedLibrary.Intelligence.Taxonomy.V1;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace StackDiscipline.E38EmergentScoreLockGate;

public sealed class E38EmergentScoreLockGate
{
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_E38_EMERGENT_SCORE_LOCK") == "1";

    private static IReadOnlyDictionary<EmotionFieldId, double> Uniform()
    {
        var d = new Dictionary<EmotionFieldId, double>();
        foreach (var r in Enum.GetValues<EmotionFieldId>()) d[r] = 1.0 / 9.0;
        return d;
    }

    private static IReadOnlyDictionary<EmotionFieldId, double> Spike(EmotionFieldId top, double topShare = 0.6)
    {
        var d = new Dictionary<EmotionFieldId, double>();
        double rest = (1.0 - topShare) / 8.0;
        foreach (var r in Enum.GetValues<EmotionFieldId>()) d[r] = r == top ? topShare : rest;
        return d;
    }

    private static LokaAnchor MakeAnchor(LokaAnchorId loka, LanguageNativityLane lane = LanguageNativityLane.Lane01)
    {
        var rasa = Uniform();
        return LokaAnchorSigner.Mint(loka, rasa, 0.0, 0.0, "grove", lane, D, E, N);
    }

    [Fact] public void Schema_Pinned()
    {
        EmotionalScoreDirective.SchemaTag.Should().Be("cinema.score.emergent.directive.v1");
        EmotionalScoreDirective.MinReasonTraceCount.Should().Be(4);
        EmotionalScoreDirective.HashHexBytes.Should().Be(64);
    }

    [Fact] public void Namespace_Pinned()
    {
        EmergentScoreEngine.Ns.Should().Be("cinema.score.emergent.engine");
    }

    [Fact] public void Raga_Map_Covers_All_Nine_Rasas()
    {
        EmergentScoreEngine.RasaToRaga.Count.Should().Be(9);
        foreach (var r in Enum.GetValues<EmotionFieldId>())
            EmergentScoreEngine.RasaToRaga.ContainsKey(r).Should().BeTrue($"rasa {r}");
    }

    [Fact] public void Enums_Pinned()
    {
        Enum.GetValues<RagaId>().Length.Should().Be(9);
        Enum.GetValues<TalaId>().Length.Should().Be(8);
        Enum.GetValues<ScoreInstrumentId>().Length.Should().Be(8);
    }

    [Fact] public void Derive_Mint_RoundTrip_Verify()
    {
        if (!Active) return;
        var anchor = MakeAnchor(LokaAnchorId.Vrindavan);
        var dir = EmergentScoreEngine.Derive("beat-001", anchor, GenreId.Devotional, Spike(EmotionFieldId.Karuna), 0.5, D, E, N);
        EmergentScoreEngine.Verify(dir, E, N).Should().BeTrue();
        dir.DominantRasa.Should().Be(EmotionFieldId.Karuna);
        dir.Raga.Should().Be(RagaId.Bhairavi);
    }

    [Fact] public void Dominant_Rasa_Drives_Raga_Choice()
    {
        if (!Active) return;
        var anchor = MakeAnchor(LokaAnchorId.Vrindavan);
        var pairs = new (EmotionFieldId rasa, RagaId raga)[]
        {
            (EmotionFieldId.Shringara, RagaId.Yaman),
            (EmotionFieldId.Bhaya,     RagaId.Bhairav),
            (EmotionFieldId.Vira,      RagaId.Darbari),
            (EmotionFieldId.Rudra,     RagaId.Malkauns),
            (EmotionFieldId.Shanta,    RagaId.Bilawal),
        };
        foreach (var (r, raga) in pairs)
        {
            var d = EmergentScoreEngine.Derive("b", anchor, GenreId.Mythology, Spike(r), 0.5, D, E, N);
            d.Raga.Should().Be(raga, $"rasa {r}");
        }
    }

    [Fact] public void Counterfactual_Action_Vs_Devotional_Different_Envelope()
    {
        if (!Active) return;
        var anchor = MakeAnchor(LokaAnchorId.Kurukshetra);
        var action = EmergentScoreEngine.Derive("b", anchor, GenreId.Action,     Spike(EmotionFieldId.Vira), 0.8, D, E, N);
        var devo   = EmergentScoreEngine.Derive("b", anchor, GenreId.Devotional, Spike(EmotionFieldId.Karuna), 0.3, D, E, N);
        action.Envelope.TempoBpm.Should().BeGreaterThan(devo.Envelope.TempoBpm);
        action.Tala.Should().NotBe(devo.Tala);
    }

    [Fact] public void Replay_Deterministic_200_Reruns()
    {
        if (!Active) return;
        var anchor = MakeAnchor(LokaAnchorId.Vrindavan);
        var first = EmergentScoreEngine.Derive("b", anchor, GenreId.Devotional, Spike(EmotionFieldId.Karuna), 0.5, D, E, N);
        for (int i = 0; i < 200; i++)
        {
            var d = EmergentScoreEngine.Derive("b", anchor, GenreId.Devotional, Spike(EmotionFieldId.Karuna), 0.5, D, E, N);
            d.DirectiveHashBlake2bHex.Should().Be(first.DirectiveHashBlake2bHex);
        }
    }

    [Fact] public void Snapshot_NotL1_Refused()
    {
        if (!Active) return;
        var anchor = MakeAnchor(LokaAnchorId.Vrindavan);
        var bad = Enum.GetValues<EmotionFieldId>().ToDictionary(r => r, _ => 0.5); // sum = 4.5
        Action act = () => EmergentScoreEngine.Derive("b", anchor, GenreId.Devotional, bad, 0.5, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*snapshot-l1*");
    }

    [Fact] public void Intensity_OOR_Refused()
    {
        if (!Active) return;
        var anchor = MakeAnchor(LokaAnchorId.Vrindavan);
        Action act = () => EmergentScoreEngine.Derive("b", anchor, GenreId.Devotional, Uniform(), 1.5, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*intensity-oor*");
    }

    [Fact] public void Tamper_Raga_BreaksVerify()
    {
        if (!Active) return;
        var anchor = MakeAnchor(LokaAnchorId.Vrindavan);
        var d = EmergentScoreEngine.Derive("b", anchor, GenreId.Devotional, Spike(EmotionFieldId.Karuna), 0.5, D, E, N);
        var bad = d with { Raga = RagaId.Malkauns };  // raga inconsistent with rasa
        EmergentScoreEngine.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Tamper_Envelope_BreaksVerify()
    {
        if (!Active) return;
        var anchor = MakeAnchor(LokaAnchorId.Vrindavan);
        var d = EmergentScoreEngine.Derive("b", anchor, GenreId.Devotional, Spike(EmotionFieldId.Karuna), 0.5, D, E, N);
        var badEnv = d.Envelope with { TempoBpm = 999 };
        var bad = d with { Envelope = badEnv };
        EmergentScoreEngine.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Reason_Trace_Lists_All_Four_Domains()
    {
        if (!Active) return;
        var anchor = MakeAnchor(LokaAnchorId.Vrindavan);
        var d = EmergentScoreEngine.Derive("b", anchor, GenreId.Devotional, Spike(EmotionFieldId.Karuna), 0.5, D, E, N);
        d.ReasonTrace.Should().HaveCount(c => c >= 4);
        d.ReasonTrace.Should().Contain(r => r.Contains("/raga="));
        d.ReasonTrace.Should().Contain(r => r.Contains("/tala="));
        d.ReasonTrace.Should().Contain(r => r.Contains("/instrument="));
        d.ReasonTrace.Should().Contain(r => r.Contains("/envelope"));
    }

    [Fact] public void Sarvam_Voice_Lock_Preserved_Bgm_Services_Untouched()
    {
        if (!Active) return;
        // Brother's E38 directive: do NOT modify the stock-library BGM services.
        var workspaceRoot = new DirectoryInfo(AppContext.BaseDirectory);
        while (workspaceRoot is not null && !File.Exists(Path.Combine(workspaceRoot.FullName, "BharatContentPipelineV3.slnx")))
            workspaceRoot = workspaceRoot.Parent;
        workspaceRoot.Should().NotBeNull();
        File.Exists(Path.Combine(workspaceRoot!.FullName, "src", "BgmService", "Services", "PixabayMusicService.cs"))
            .Should().BeTrue("stock library service must remain intact (Law 15 additive)");
        File.Exists(Path.Combine(workspaceRoot.FullName, "src", "BgmService", "Services", "LocalMusicLibraryService.cs"))
            .Should().BeTrue("stock library service must remain intact (Law 15 additive)");
    }
}
