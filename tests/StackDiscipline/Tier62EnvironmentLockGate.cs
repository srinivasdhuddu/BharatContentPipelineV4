// Bharat Cinema OS · Tier 6.2 · Stream04 Environment GN+ENS lock gate.
// Env: RUN_TIER6_2_ENVIRONMENT_LOCK=1

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.Brf.V1;
using SharedLibrary.Intelligence.Ecpe.V1;
using SharedLibrary.Intelligence.EnvironmentScene.V1;
using SharedLibrary.Intelligence.GenrePolicy.V1;
using SharedLibrary.Intelligence.Performance.V1;
using SharedLibrary.Intelligence.Taxonomy.V1;
using Xunit;

namespace StackDiscipline.Tier62EnvironmentLockGate;

public sealed class Tier62EnvironmentLockGate
{
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_TIER6_2_ENVIRONMENT_LOCK") == "1";

    private static string Hex64Of(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)));

    private static LokaAnchor MakeAnchor(LokaAnchorId loka = LokaAnchorId.Vrindavan)
    {
        var rasa = new Dictionary<EmotionFieldId, double>
        {
            [EmotionFieldId.Bhaya]     = 0.05,
            [EmotionFieldId.Karuna]    = 0.10,
            [EmotionFieldId.Shanta]    = 0.10,
            [EmotionFieldId.Rudra]     = 0.05,
            [EmotionFieldId.Vira]      = 0.10,
            [EmotionFieldId.Hasya]     = 0.05,
            [EmotionFieldId.Adbhuta]   = 0.10,
            [EmotionFieldId.Bibhatsa]  = 0.05,
            [EmotionFieldId.Shringara] = 0.40,
        };
        return LokaAnchorSigner.Mint(loka, rasa, 0.1, 0.2, "grove",
            LanguageNativityLane.Lane01, D, E, N);
    }

    private static LiminalThresholdTable MakeThresholds()
    {
        var rows = LiminalThresholdCanon.CanonRows();
        var entries = rows.Select(r => new LiminalThresholdEntry(
            Genre: r.genre, GenreOrdinal: (int)r.genre,
            EnterLiminal: r.enterLiminal, EnterArchetypal: r.enterArchetypal)).ToList();
        return LiminalThresholdTableSigner.Mint(entries, D, E, N);
    }

    private static BrfActivation MakeActivation(LokaAnchorId anchor = LokaAnchorId.Vrindavan)
    {
        var table = MakeThresholds();
        return BrfActivationKernel.Step(
            anchor,
            GenreId.Devotional,
            currentIntensity: 0.50,
            thresholds: table,
            ordinaryGrammarHashHex: Hex64Of("og"),
            archetypalGrammarHashHex: Hex64Of("ag"),
            D, E, N);
    }

    private static GeometryNodesScene MakeScene(long seed = 1)
    {
        var placements = new List<GnPropPlacement>
        {
            new(PropClass.Tree,    (int)PropClass.Tree,    0,  5.0,  0.0, 0.0, 0.0,  1.0),
            new(PropClass.Tree,    (int)PropClass.Tree,    1, -3.0,  4.0, 0.0, 1.57, 1.2),
            new(PropClass.Rock,    (int)PropClass.Rock,    0,  2.0, -1.0, 0.0, 0.5,  0.8),
            new(PropClass.OilLamp, (int)PropClass.OilLamp, 0,  0.0,  0.0, 0.5, 0.0,  0.3),
        };
        return GeometryNodesSceneSigner.Mint(TerrainArchetypeId.Grove, seed, placements, D, E, N);
    }

    // ---- structural pins ----

    [Fact] public void Schemas_Pinned()
    {
        GeometryNodesScene.SchemaTag.Should().Be("cinema.environment.gn.scene.v1");
        EnvironmentNarrativeSnapshot.SchemaTag.Should().Be("cinema.environment.ens.v1");
        EnvironmentNarrativeSnapshot.PoseChannelCount.Should().Be(12);
        EnvironmentNarrativeSnapshot.MinReasonTraceCount.Should().Be(4);
    }

    [Fact] public void Namespaces_Pinned()
    {
        GeometryNodesSceneSigner.Ns.Should().Be("cinema.environment.gn.scene");
        EnvironmentNarrativeSnapshotSigner.Ns.Should().Be("cinema.environment.ens");
    }

    [Fact] public void PropClass_Enum_Contiguous_12()
    {
        Enum.GetValues<PropClass>().Select(v => (int)v).OrderBy(x => x)
            .Should().Equal(Enumerable.Range(1, 12));
    }

    // ---- env-gated ----

    [Fact] public void GnScene_Mint_Verify_RoundTrip()
    {
        if (!Active) return;
        var s = MakeScene();
        GeometryNodesSceneSigner.Verify(s, E, N).Should().BeTrue();
        s.Placements.Count.Should().Be(4);
    }

    [Fact] public void GnScene_Sorts_Canonically()
    {
        if (!Active) return;
        var unordered = new List<GnPropPlacement>
        {
            new(PropClass.OilLamp, (int)PropClass.OilLamp, 0, 0.0, 0.0, 0.0, 0.0, 1.0),
            new(PropClass.Tree,    (int)PropClass.Tree,    1, 1.0, 0.0, 0.0, 0.0, 1.0),
            new(PropClass.Tree,    (int)PropClass.Tree,    0, 0.0, 0.0, 0.0, 0.0, 1.0),
        };
        var s = GeometryNodesSceneSigner.Mint(TerrainArchetypeId.Grove, 1, unordered, D, E, N);
        s.Placements[0].Class.Should().Be(PropClass.Tree);
        s.Placements[0].InstanceIndex.Should().Be(0);
        s.Placements[1].InstanceIndex.Should().Be(1);
        s.Placements[2].Class.Should().Be(PropClass.OilLamp);
    }

    [Fact] public void GnScene_Duplicate_Instance_Refused()
    {
        if (!Active) return;
        var dup = new List<GnPropPlacement>
        {
            new(PropClass.Tree, (int)PropClass.Tree, 0, 0, 0, 0, 0, 1.0),
            new(PropClass.Tree, (int)PropClass.Tree, 0, 1, 1, 0, 0, 1.0),
        };
        Action act = () => GeometryNodesSceneSigner.Mint(TerrainArchetypeId.Grove, 1, dup, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*duplicate-instance*");
    }

    [Fact] public void GnScene_Position_OOR_Refused()
    {
        if (!Active) return;
        var bad = new List<GnPropPlacement>
        {
            new(PropClass.Tree, (int)PropClass.Tree, 0, 999.0, 0, 0, 0, 1.0),
            new(PropClass.Tree, (int)PropClass.Tree, 1, 0,     0, 0, 0, 1.0),
        };
        Action act = () => GeometryNodesSceneSigner.Mint(TerrainArchetypeId.Grove, 1, bad, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*position-oor*");
    }

    [Fact] public void GnScene_Scale_OOR_Refused()
    {
        if (!Active) return;
        var bad = new List<GnPropPlacement>
        {
            new(PropClass.Tree, (int)PropClass.Tree, 0, 0, 0, 0, 0, 0.001),
            new(PropClass.Tree, (int)PropClass.Tree, 1, 0, 0, 0, 0, 1.0),
        };
        Action act = () => GeometryNodesSceneSigner.Mint(TerrainArchetypeId.Grove, 1, bad, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*scale-oor*");
    }

    [Fact] public void GnScene_Tamper_Breaks_Verify()
    {
        if (!Active) return;
        var s = MakeScene();
        var forged = s with { Seed = s.Seed + 1 };
        GeometryNodesSceneSigner.Verify(forged, E, N).Should().BeFalse();
    }

    [Fact] public void Ens_Bind_Verify_RoundTrip()
    {
        if (!Active) return;
        var anchor = MakeAnchor();
        var act    = MakeActivation();
        var scene  = MakeScene();
        var hooks  = new[] { BodyPoseChannel.SpineTilt, BodyPoseChannel.HeadRotation, BodyPoseChannel.LeftHandMudra };
        var ens = EnvironmentNarrativeSnapshotSigner.Bind("beat-001", anchor, act, scene, hooks, D, E, N);
        EnvironmentNarrativeSnapshotSigner.Verify(ens, E, N).Should().BeTrue();
        ens.SceneHashHex.Should().Be(scene.SceneHashBlake2bHex);
        ens.AnchorHashHex.Should().Be(anchor.AnchorHashBlake2bHex);
        ens.ActivationHashHex.Should().Be(act.CanonicalHashBlake2bHex);
        ens.ReasonTrace.Should().HaveCount(4);
    }

    [Fact] public void Ens_Hooks_Sorted_Canonically()
    {
        if (!Active) return;
        var ens = EnvironmentNarrativeSnapshotSigner.Bind("b", MakeAnchor(), MakeActivation(), MakeScene(),
            new[] { BodyPoseChannel.HeadRotation, BodyPoseChannel.SpineTilt, BodyPoseChannel.JawOpen },
            D, E, N);
        ens.PoseHookChannelOrdinals.Should().BeInAscendingOrder();
        ens.PoseHookChannels[0].Should().Be(BodyPoseChannel.SpineTilt);
    }

    [Fact] public void Ens_Refuses_Anchor_Mismatch()
    {
        if (!Active) return;
        // Anchor.Loka = Bhuloka; manually mint activation with different anchor.
        var anchor = MakeAnchor();
        var table  = MakeThresholds();
        var actOtherAnchor = BrfActivationKernel.Step(LokaAnchorId.Ayodhya, GenreId.Devotional, 0.50,
            table, Hex64Of("og"), Hex64Of("ag"), D, E, N);
        var scene = MakeScene();
        var hooks = new[] { BodyPoseChannel.SpineTilt };
        Action act = () => EnvironmentNarrativeSnapshotSigner.Bind("b", anchor, actOtherAnchor, scene, hooks, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*activation-anchor-mismatch*");
    }

    [Fact] public void Ens_Refuses_Unverified_Scene()
    {
        if (!Active) return;
        var scene  = MakeScene();
        var forged = scene with { Seed = scene.Seed + 1 };
        Action act = () => EnvironmentNarrativeSnapshotSigner.Bind("b", MakeAnchor(), MakeActivation(), forged,
            new[] { BodyPoseChannel.SpineTilt }, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*scene-unverified*");
    }

    [Fact] public void Ens_Refuses_Unverified_Activation()
    {
        if (!Active) return;
        var a = MakeActivation();
        var forged = a with { CurrentIntensity = 0.99 };  // breaks mode consistency
        Action act = () => EnvironmentNarrativeSnapshotSigner.Bind("b", MakeAnchor(), forged, MakeScene(),
            new[] { BodyPoseChannel.SpineTilt }, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*activation-unverified*");
    }

    [Fact] public void Ens_Refuses_Duplicate_Pose_Hooks()
    {
        if (!Active) return;
        var dup = new[] { BodyPoseChannel.SpineTilt, BodyPoseChannel.SpineTilt };
        Action act = () => EnvironmentNarrativeSnapshotSigner.Bind("b", MakeAnchor(), MakeActivation(), MakeScene(),
            dup, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*pose-hook-duplicate*");
    }

    [Fact] public void Ens_Tamper_Hash_Breaks_Verify()
    {
        if (!Active) return;
        var ens = EnvironmentNarrativeSnapshotSigner.Bind("b", MakeAnchor(), MakeActivation(), MakeScene(),
            new[] { BodyPoseChannel.SpineTilt }, D, E, N);
        var forged = ens with { BeatId = "different" };
        EnvironmentNarrativeSnapshotSigner.Verify(forged, E, N).Should().BeFalse();
    }

    [Fact] public void Replay_Deterministic_25()
    {
        if (!Active) return;
        var first = EnvironmentNarrativeSnapshotSigner.Bind("b", MakeAnchor(), MakeActivation(), MakeScene(),
            new[] { BodyPoseChannel.SpineTilt, BodyPoseChannel.HeadRotation }, D, E, N);
        for (int i = 0; i < 25; i++)
        {
            var ens = EnvironmentNarrativeSnapshotSigner.Bind("b", MakeAnchor(), MakeActivation(), MakeScene(),
                new[] { BodyPoseChannel.HeadRotation, BodyPoseChannel.SpineTilt }, D, E, N);
            ens.SnapshotHashBlake2bHex.Should().Be(first.SnapshotHashBlake2bHex);
        }
    }
}
