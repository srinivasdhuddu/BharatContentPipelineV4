// Bharat Cinema OS - PAE - MaterialSlotBinderPythonEmitter tests.
//
// Coverage:
//   Determinism:
//     * Identical (scene, binding, recipe) -> byte-identical script + hash.
//     * Different focal role -> different script hash.
//     * Different packet -> different script hash.
//   Float-safety:
//     * Pure ASCII, no UTF-8 BOM.
//   Required API surface (presence in emitted text):
//     * import bpy.
//     * GROUP_NAME = "NG.<PacketName>".
//     * MATERIAL_NAME = "MAT.<PacketName>.<role>".
//     * OBJECT_NAME = "char.<role>".
//     * ShaderNodeGroup creation.
//     * ShaderNodeOutputMaterial creation.
//     * obj.material_slots / obj.data.materials.append branches.
//     * Runtime guards: missing-node-group, missing-char-object,
//       asset-request-hash-mismatch.
//   Refusals (no quiet downgrade):
//     * Null args -> ArgumentNullException.
//     * recipe.Id != binding.PacketId -> recipe-packet-mismatch.
//     * binding.RecipeHash != MaterialLibrary.RecipeHash(packet)
//       -> binding-recipe-hash-mismatch.
//     * binding.RequestHash not present in scene characters
//       -> binding-target-not-in-scene.
//   Trace header echoes: PacketId, PacketName, BindingHash,
//   RecipeHash, FocalRole, FocalAssetRequestHash.

using System;
using System.Numerics;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.Pae.V1;
using Xunit;

namespace IntegrationTests.Pae;

[Trait("Phase", "Pae-Material-Slot-Binder")]
public sealed class MaterialSlotBinderPythonEmitterTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;
    private const string Utc = "2026-05-04T12:00:00Z";
    private const string PlanHash =
        "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string MatBind =
        "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";

    private static SceneSpec MakeScene(
        string heroHash = "h-hash",
        string allyHash = "a-hash",
        string materialBindingHash = MatBind)
    {
        var input = new SceneInput(
            PlanHashBlake2b: PlanHash,
            ShotId: "shot-001",
            Environment: EnvironmentArchetypeId.VillageSquare,
            MaterialBindingHashBlake2b: materialBindingHash,
            Blocking: new[]
            {
                new SceneBlocking("hero", heroHash, 0, 0, 0),
                new SceneBlocking("ally", allyHash, 120, 80, 90),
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

    [Fact]
    public void Emit_IsByteIdenticalForIdenticalInputs()
    {
        var scene = MakeScene();
        var binding = MakeBinding("h-hash");
        var recipe = MaterialLibrary.Resolve(binding.PacketId);
        var a = MaterialSlotBinderPythonEmitter.Emit(scene, binding, recipe);
        var b = MaterialSlotBinderPythonEmitter.Emit(scene, binding, recipe);
        a.Should().BeEquivalentTo(b);
        MaterialSlotBinderPythonEmitter.Hash(a)
            .Should().Be(MaterialSlotBinderPythonEmitter.Hash(b));
    }

    [Fact]
    public void Emit_DifferentFocalRole_ChangesHash()
    {
        var scene = MakeScene();
        var heroBinding = MakeBinding("h-hash");
        var allyBinding = MakeBinding("a-hash");
        var recipe = MaterialLibrary.Resolve(heroBinding.PacketId);
        var heroScript = MaterialSlotBinderPythonEmitter.Emit(scene, heroBinding, recipe);
        var allyScript = MaterialSlotBinderPythonEmitter.Emit(scene, allyBinding, recipe);
        MaterialSlotBinderPythonEmitter.Hash(heroScript)
            .Should().NotBe(MaterialSlotBinderPythonEmitter.Hash(allyScript));
    }

    [Fact]
    public void Emit_DifferentPacket_ChangesHash()
    {
        var scene = MakeScene();
        var b1 = MakeBinding("h-hash", MaterialPacketId.TeluguPainterlyN1);
        var b2 = MakeBinding("h-hash", MaterialPacketId.MythicGoldN1);
        var r1 = MaterialLibrary.Resolve(b1.PacketId);
        var r2 = MaterialLibrary.Resolve(b2.PacketId);
        var s1 = MaterialSlotBinderPythonEmitter.Emit(scene, b1, r1);
        var s2 = MaterialSlotBinderPythonEmitter.Emit(scene, b2, r2);
        MaterialSlotBinderPythonEmitter.Hash(s1)
            .Should().NotBe(MaterialSlotBinderPythonEmitter.Hash(s2));
    }

    [Fact]
    public void Script_IsAsciiOnly()
    {
        var bytes = MaterialSlotBinderPythonEmitter.Emit(
            MakeScene(), MakeBinding("h-hash"),
            MaterialLibrary.Resolve(MaterialPacketId.TeluguPainterlyN1));
        foreach (var b in bytes)
            b.Should().BeLessThan((byte)128);
    }

    [Fact]
    public void Script_HasNoBom()
    {
        var bytes = MaterialSlotBinderPythonEmitter.Emit(
            MakeScene(), MakeBinding("h-hash"),
            MaterialLibrary.Resolve(MaterialPacketId.TeluguPainterlyN1));
        bytes.Length.Should().BeGreaterThan(3);
        (bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            .Should().BeFalse();
    }

    [Fact]
    public void Script_HasRequiredApiSurface()
    {
        var binding = MakeBinding("h-hash");
        var recipe = MaterialLibrary.Resolve(binding.PacketId);
        var text = Encoding.UTF8.GetString(
            MaterialSlotBinderPythonEmitter.Emit(MakeScene(), binding, recipe));
        text.Should().Contain("import bpy");
        text.Should().Contain("GROUP_NAME = \"NG." + recipe.Name + "\"");
        text.Should().Contain("MATERIAL_NAME = \"MAT." + recipe.Name + ".hero\"");
        text.Should().Contain("OBJECT_NAME = \"char.hero\"");
        text.Should().Contain("ShaderNodeGroup");
        text.Should().Contain("ShaderNodeOutputMaterial");
        text.Should().Contain("obj.material_slots");
        text.Should().Contain("obj.data.materials.append(mat)");
        text.Should().Contain("missing-node-group");
        text.Should().Contain("missing-char-object");
        text.Should().Contain("asset-request-hash-mismatch");
    }

    [Fact]
    public void Script_EchoesTraceHeader()
    {
        var binding = MakeBinding("h-hash", MaterialPacketId.MythicGoldN1);
        var recipe = MaterialLibrary.Resolve(binding.PacketId);
        var text = Encoding.UTF8.GetString(
            MaterialSlotBinderPythonEmitter.Emit(MakeScene(), binding, recipe));
        text.Should().Contain("rcos.mat.slot");
        text.Should().Contain("PacketId: " + ((int)binding.PacketId));
        text.Should().Contain("PacketName: " + recipe.Name);
        text.Should().Contain("BindingHash: " + binding.BindingHashBlake2b);
        text.Should().Contain("RecipeHash: " + binding.RecipeHashBlake2b);
        text.Should().Contain("FocalRole: hero");
        text.Should().Contain("FocalAssetRequestHash: h-hash");
    }

    // ----- refusals -----

    [Fact]
    public void Emit_NullScene_Throws()
    {
        Action act = () => MaterialSlotBinderPythonEmitter.Emit(
            null!, MakeBinding("h-hash"),
            MaterialLibrary.Resolve(MaterialPacketId.TeluguPainterlyN1));
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Emit_NullBinding_Throws()
    {
        Action act = () => MaterialSlotBinderPythonEmitter.Emit(
            MakeScene(), null!,
            MaterialLibrary.Resolve(MaterialPacketId.TeluguPainterlyN1));
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Emit_NullRecipe_Throws()
    {
        Action act = () => MaterialSlotBinderPythonEmitter.Emit(
            MakeScene(), MakeBinding("h-hash"), null!);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Emit_RecipePacketMismatch_Refuses()
    {
        var binding = MakeBinding("h-hash", MaterialPacketId.TeluguPainterlyN1);
        var otherRecipe = MaterialLibrary.Resolve(MaterialPacketId.MythicGoldN1);
        Action act = () => MaterialSlotBinderPythonEmitter.Emit(MakeScene(), binding, otherRecipe);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.mat.slot*recipe-packet-mismatch*");
    }

    [Fact]
    public void Emit_BindingRecipeHashMismatch_Refuses()
    {
        var binding = MakeBinding("h-hash") with { RecipeHashBlake2b = new string('0', 64) };
        var recipe = MaterialLibrary.Resolve(binding.PacketId);
        Action act = () => MaterialSlotBinderPythonEmitter.Emit(MakeScene(), binding, recipe);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.mat.slot*binding-recipe-hash-mismatch*");
    }

    [Fact]
    public void Emit_BindingTargetNotInScene_Refuses()
    {
        var scene = MakeScene(); // hero=h-hash, ally=a-hash
        var orphanBinding = MakeBinding("unknown-hash");
        var recipe = MaterialLibrary.Resolve(orphanBinding.PacketId);
        Action act = () => MaterialSlotBinderPythonEmitter.Emit(scene, orphanBinding, recipe);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*rcos.mat.slot*binding-target-not-in-scene*request=unknown-hash*");
    }

    [Fact]
    public void Hash_Null_Throws()
    {
        Action act = () => MaterialSlotBinderPythonEmitter.Hash(null!);
        act.Should().Throw<ArgumentNullException>();
    }
}
