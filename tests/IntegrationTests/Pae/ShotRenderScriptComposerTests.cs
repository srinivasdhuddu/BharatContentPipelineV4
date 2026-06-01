// Bharat Cinema OS - PAE - ShotRenderScriptComposer tests.
//
// Coverage:
//   Determinism / order:
//     * Identical inputs -> byte-identical script + hash.
//     * Different focal-role binding -> different hash.
//     * Different packet -> different hash.
//     * Segments appear in locked order: material recipe FIRST,
//       scene SECOND, slot binder THIRD.
//     * Segment boundary marker present (3 boundaries, 4 areas).
//   Float-safety:
//     * Pure ASCII, no UTF-8 BOM.
//   Header trace:
//     * Echoes each segment's Ns + segment Blake2b hash.
//     * Echoes SceneHash / BindingHash / RecipeHash.
//   Refusals (mirrors slot binder cross-bind):
//     * Null args -> ArgumentNullException.
//     * recipe-packet-mismatch.
//     * binding-recipe-hash-mismatch.
//   Hash:
//     * Hash(null) throws.

using System;
using System.Numerics;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.Pae.V1;
using Xunit;

namespace IntegrationTests.Pae;

[Trait("Phase", "Pae-Shot-Render-Script-Composer")]
public sealed class ShotRenderScriptComposerTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;
    private const string Utc = "2026-05-04T12:00:00Z";
    private const string PlanHash =
        "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string MatBind =
        "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";

    private static SceneSpec MakeScene()
    {
        var input = new SceneInput(
            PlanHashBlake2b: PlanHash,
            ShotId: "shot-001",
            Environment: EnvironmentArchetypeId.VillageSquare,
            MaterialBindingHashBlake2b: MatBind,
            Blocking: new[]
            {
                new SceneBlocking("hero", "h-hash", 0, 0, 0),
                new SceneBlocking("ally", "a-hash", 120, 80, 90),
            },
            FocalRole: "hero",
            AttentionIntensity: 40,
            PropSeed: 17,
            CreatedUtcIso: Utc);
        return SceneComposer.Compose(input, D, E, N);
    }

    private static MaterialBinding MakeBinding(
        string requestHash,
        MaterialPacketId packet = MaterialPacketId.TeluguPainterlyN1)
    {
        var draft = MaterialBindingSigner.Assemble(requestHash, packet, Utc);
        return MaterialBindingSigner.Sign(draft, D, E, N);
    }

    private static (SceneSpec scene, MaterialBinding binding, MaterialRecipe recipe) Triple(
        string requestHash = "h-hash",
        MaterialPacketId packet = MaterialPacketId.TeluguPainterlyN1)
    {
        var b = MakeBinding(requestHash, packet);
        return (MakeScene(), b, MaterialLibrary.Resolve(b.PacketId));
    }

    [Fact]
    public void Compose_IsByteIdenticalForIdenticalInputs()
    {
        var t = Triple();
        var a = ShotRenderScriptComposer.Compose(t.scene, t.binding, t.recipe);
        var b = ShotRenderScriptComposer.Compose(t.scene, t.binding, t.recipe);
        a.Should().BeEquivalentTo(b);
        ShotRenderScriptComposer.Hash(a).Should().Be(ShotRenderScriptComposer.Hash(b));
    }

    [Fact]
    public void Compose_DifferentFocalRole_ChangesHash()
    {
        var hero = Triple("h-hash");
        var ally = Triple("a-hash");
        var sh = ShotRenderScriptComposer.Compose(hero.scene, hero.binding, hero.recipe);
        var sa = ShotRenderScriptComposer.Compose(ally.scene, ally.binding, ally.recipe);
        ShotRenderScriptComposer.Hash(sh).Should().NotBe(ShotRenderScriptComposer.Hash(sa));
    }

    [Fact]
    public void Compose_DifferentPacket_ChangesHash()
    {
        var t1 = Triple(packet: MaterialPacketId.TeluguPainterlyN1);
        var t2 = Triple(packet: MaterialPacketId.MythicGoldN1);
        var s1 = ShotRenderScriptComposer.Compose(t1.scene, t1.binding, t1.recipe);
        var s2 = ShotRenderScriptComposer.Compose(t2.scene, t2.binding, t2.recipe);
        ShotRenderScriptComposer.Hash(s1).Should().NotBe(ShotRenderScriptComposer.Hash(s2));
    }

    [Fact]
    public void Compose_SegmentsAppearInLockedOrder()
    {
        var t = Triple();
        var text = Encoding.UTF8.GetString(
            ShotRenderScriptComposer.Compose(t.scene, t.binding, t.recipe));
        int matIdx   = text.IndexOf(MaterialRecipePythonEmitter.Ns, StringComparison.Ordinal);
        int sceneIdx = text.IndexOf(SceneSpecPythonEmitter.Ns, StringComparison.Ordinal);
        int slotIdx  = text.IndexOf(MaterialSlotBinderPythonEmitter.Ns, StringComparison.Ordinal);
        // All three Ns markers appear (each in header + each in its own
        // segment's Auto-generated line). Latest occurrence of each
        // marker reflects the segment ordering.
        int matLast   = text.LastIndexOf(MaterialRecipePythonEmitter.Ns, StringComparison.Ordinal);
        int sceneLast = text.LastIndexOf(SceneSpecPythonEmitter.Ns, StringComparison.Ordinal);
        int slotLast  = text.LastIndexOf(MaterialSlotBinderPythonEmitter.Ns, StringComparison.Ordinal);
        matLast.Should().BeGreaterThan(0);
        sceneLast.Should().BeGreaterThan(matLast);
        slotLast.Should().BeGreaterThan(sceneLast);
        // Header lists segments in order too.
        matIdx.Should().BeGreaterThan(0);
        sceneIdx.Should().BeGreaterThan(matIdx);
        slotIdx.Should().BeGreaterThan(sceneIdx);
    }

    [Fact]
    public void Compose_HasThreeSegmentBoundaries()
    {
        var t = Triple();
        var text = Encoding.UTF8.GetString(
            ShotRenderScriptComposer.Compose(t.scene, t.binding, t.recipe));
        int count = 0;
        int idx = 0;
        while ((idx = text.IndexOf("# ---- segment boundary ----", idx, StringComparison.Ordinal)) >= 0)
        {
            count++;
            idx += 1;
        }
        count.Should().Be(3);
    }

    [Fact]
    public void Compose_EchoesPerSegmentHashesInHeader()
    {
        var t = Triple();
        var matHash   = MaterialRecipePythonEmitter.Hash(
            MaterialRecipePythonEmitter.Emit(t.recipe));
        var sceneHash = SceneSpecPythonEmitter.Hash(
            SceneSpecPythonEmitter.Emit(t.scene));
        var slotHash  = MaterialSlotBinderPythonEmitter.Hash(
            MaterialSlotBinderPythonEmitter.Emit(t.scene, t.binding, t.recipe));

        var text = Encoding.UTF8.GetString(
            ShotRenderScriptComposer.Compose(t.scene, t.binding, t.recipe));
        text.Should().Contain("hash=" + matHash);
        text.Should().Contain("hash=" + sceneHash);
        text.Should().Contain("hash=" + slotHash);
        text.Should().Contain("SceneHash: " + t.scene.SceneHashBlake2b);
        text.Should().Contain("BindingHash: " + t.binding.BindingHashBlake2b);
        text.Should().Contain("RecipeHash: " + t.binding.RecipeHashBlake2b);
    }

    [Fact]
    public void Script_IsAsciiOnly()
    {
        var t = Triple();
        var bytes = ShotRenderScriptComposer.Compose(t.scene, t.binding, t.recipe);
        foreach (var b in bytes)
            b.Should().BeLessThan((byte)128);
    }

    [Fact]
    public void Script_HasNoBom()
    {
        var t = Triple();
        var bytes = ShotRenderScriptComposer.Compose(t.scene, t.binding, t.recipe);
        bytes.Length.Should().BeGreaterThan(3);
        (bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            .Should().BeFalse();
    }

    // ----- refusals -----

    [Fact]
    public void Compose_NullScene_Throws()
    {
        var t = Triple();
        Action act = () => ShotRenderScriptComposer.Compose(null!, t.binding, t.recipe);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Compose_NullBinding_Throws()
    {
        var t = Triple();
        Action act = () => ShotRenderScriptComposer.Compose(t.scene, null!, t.recipe);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Compose_NullRecipe_Throws()
    {
        var t = Triple();
        Action act = () => ShotRenderScriptComposer.Compose(t.scene, t.binding, null!);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Compose_RecipePacketMismatch_Refuses()
    {
        var t = Triple(packet: MaterialPacketId.TeluguPainterlyN1);
        var otherRecipe = MaterialLibrary.Resolve(MaterialPacketId.MythicGoldN1);
        Action act = () => ShotRenderScriptComposer.Compose(t.scene, t.binding, otherRecipe);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.shot.script*recipe-packet-mismatch*");
    }

    [Fact]
    public void Compose_BindingRecipeHashMismatch_Refuses()
    {
        var t = Triple();
        var tamperedBinding = t.binding with { RecipeHashBlake2b = new string('0', 64) };
        Action act = () => ShotRenderScriptComposer.Compose(t.scene, tamperedBinding, t.recipe);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.shot.script*binding-recipe-hash-mismatch*");
    }

    [Fact]
    public void Hash_Null_Throws()
    {
        Action act = () => ShotRenderScriptComposer.Hash(null!);
        act.Should().Throw<ArgumentNullException>();
    }
}
