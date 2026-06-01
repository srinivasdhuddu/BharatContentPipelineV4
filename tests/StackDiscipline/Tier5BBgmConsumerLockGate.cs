// Bharat Cinema OS · Tier 5b · BgmService EmergentScoreConsumer lock gate.
//
// Proves the additive wiring path: signed EmotionalScoreDirective
// \u2192 EmergentScoreConsumer.Accept \u2192 stable EmergentScoreDescriptor
// without mutating the stock-library BGM services.
//
// Env: RUN_TIER5B_BGM_CONSUMER_LOCK=1

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using BgmService.Services;
using FluentAssertions;
using SharedLibrary.Intelligence.Brf.V1;
using SharedLibrary.Intelligence.Ecpe.V1;
using SharedLibrary.Intelligence.EmergentScore.V1;
using SharedLibrary.Intelligence.GenrePolicy.V1;
using SharedLibrary.Intelligence.Taxonomy.V1;
using Xunit;

namespace StackDiscipline.Tier5BBgmConsumerLockGate;

public sealed class Tier5BBgmConsumerLockGate
{
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_TIER5B_BGM_CONSUMER_LOCK") == "1";

    private static IReadOnlyDictionary<EmotionFieldId, double> Spike(EmotionFieldId top)
    {
        var d = new Dictionary<EmotionFieldId, double>();
        double rest = 0.4 / 8.0;
        foreach (var r in Enum.GetValues<EmotionFieldId>()) d[r] = r == top ? 0.6 : rest;
        return d;
    }

    private static LokaAnchor Anchor()
    {
        var rasa = new Dictionary<EmotionFieldId, double>();
        foreach (var r in Enum.GetValues<EmotionFieldId>()) rasa[r] = 1.0 / 9.0;
        return LokaAnchorSigner.Mint(LokaAnchorId.Vrindavan, rasa, 0.0, 0.0, "grove", LanguageNativityLane.Lane01, D, E, N);
    }

    [Fact] public void Stock_Library_Services_Untouched()
    {
        // Find workspace root.
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        dir.Should().NotBeNull("must locate workspace root");
        var pix = Path.Combine(dir!.FullName, "src", "BgmService", "Services", "PixabayMusicService.cs");
        var loc = Path.Combine(dir!.FullName,  "src", "BgmService", "Services", "LocalMusicLibraryService.cs");
        File.Exists(pix).Should().BeTrue();
        File.Exists(loc).Should().BeTrue();
        // Stock-library files must not import the EmergentScore namespace (Law 15 — no implicit rewiring).
        File.ReadAllText(pix).Should().NotContain("SharedLibrary.Intelligence.EmergentScore");
        File.ReadAllText(loc).Should().NotContain("SharedLibrary.Intelligence.EmergentScore");
    }

    [Fact] public void Consumer_File_Lives_In_BgmService()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        var consumer = Path.Combine(dir!.FullName, "src", "BgmService", "Services", "EmergentScoreConsumer.cs");
        File.Exists(consumer).Should().BeTrue();
    }

    [Fact] public void Accept_RoundTrip_Produces_Descriptor()
    {
        if (!Active) return;
        var dir = EmergentScoreEngine.Derive("beat-x", Anchor(), GenreId.Devotional, Spike(EmotionFieldId.Karuna), 0.5, D, E, N);
        var consumer = new EmergentScoreConsumer(E, N);
        var d = consumer.Accept(dir);
        d.BeatId.Should().Be("beat-x");
        d.RagaOrdinal.Should().Be((int)RagaId.Bhairavi);
        d.DirectiveHashBlake2bHex.Should().Be(dir.DirectiveHashBlake2bHex);
    }

    [Fact] public void Accept_Refuses_Unverified_Directive()
    {
        if (!Active) return;
        var dir = EmergentScoreEngine.Derive("beat-x", Anchor(), GenreId.Devotional, Spike(EmotionFieldId.Karuna), 0.5, D, E, N);
        var consumer = new EmergentScoreConsumer(E, N);
        var bad = dir with { Raga = RagaId.Malkauns };  // inconsistent
        Action act = () => consumer.Accept(bad);
        act.Should().Throw<InvalidOperationException>().WithMessage("*directive-unverified*");
    }

    [Fact] public void Verify_Helper_Mirrors_Engine()
    {
        if (!Active) return;
        var dir = EmergentScoreEngine.Derive("beat-x", Anchor(), GenreId.Devotional, Spike(EmotionFieldId.Karuna), 0.5, D, E, N);
        var consumer = new EmergentScoreConsumer(E, N);
        consumer.Verify(dir).Should().BeTrue();
    }
}
