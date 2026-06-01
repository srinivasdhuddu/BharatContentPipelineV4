// Bharat Cinema OS - PAE - MaterialRecipePythonEmitter §3.2 tests.
//
// Coverage:
//   Determinism:
//     * Identical MaterialRecipe -> byte-identical script + hash.
//     * Different MaterialPacketId -> different script hash for
//       all C(5,2)=10 pairings.
//   Float-safety:
//     * Script bytes are pure ASCII.
//     * No UTF-8 BOM at byte 0.
//     * Every 0..255 channel appears as "<int> / 255.0" — no
//       precomputed-decimal channel values.
//     * Every 0..100 strength appears as "<int> / 100.0" — no
//       precomputed-decimal strength values.
//   Required Blender API surface (presence checks against text):
//     * import bpy.
//     * bpy.data.node_groups.new with ShaderNodeTree.
//     * One ShaderNodeRGB per slot (Highlight / Mid / Shadow) = 3.
//     * ShaderNodeValToRGB color ramp.
//     * ShaderNodeFresnel.
//     * ShaderNodeSubsurfaceScattering.
//     * ShaderNodeTexNoise.
//     * NodeGroupOutput.
//   Header trace lines: PacketId, PacketName, Schema, Ns.
//   Hash:
//     * Hash(null) throws ArgumentNullException.
//     * Identical bytes -> identical hex.
//   Round-trip via library: each packet from MaterialLibrary.All()
//   emits, all five hashes are distinct.

using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using FluentAssertions;
using SharedLibrary.Intelligence.Pae.V1;
using Xunit;

namespace IntegrationTests.Pae;

[Trait("Phase", "Pae-Material-Emitter")]
public sealed class MaterialRecipePythonEmitterTests
{
    private static MaterialRecipe Recipe(MaterialPacketId id = MaterialPacketId.TeluguPainterlyN1)
        => MaterialLibrary.Resolve(id);

    [Fact]
    public void Emit_IsByteIdenticalForIdenticalRecipe()
    {
        var r = Recipe();
        var a = MaterialRecipePythonEmitter.Emit(r);
        var b = MaterialRecipePythonEmitter.Emit(r);
        a.Should().BeEquivalentTo(b);
        MaterialRecipePythonEmitter.Hash(a).Should().Be(MaterialRecipePythonEmitter.Hash(b));
    }

    [Fact]
    public void Emit_DifferentPackets_AllProduceDistinctHashes()
    {
        var hashes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var id in MaterialLibrary.All())
        {
            var bytes = MaterialRecipePythonEmitter.Emit(MaterialLibrary.Resolve(id));
            hashes.Add(MaterialRecipePythonEmitter.Hash(bytes)).Should().BeTrue(
                $"packet {id} must produce a unique script hash");
        }
        hashes.Should().HaveCount(5);
    }

    [Fact]
    public void Script_IsAsciiOnly()
    {
        var bytes = MaterialRecipePythonEmitter.Emit(Recipe());
        foreach (var b in bytes)
            b.Should().BeLessThan((byte)128);
    }

    [Fact]
    public void Script_HasNoBom()
    {
        var bytes = MaterialRecipePythonEmitter.Emit(Recipe());
        bytes.Length.Should().BeGreaterThan(3);
        (bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            .Should().BeFalse();
    }

    [Fact]
    public void Script_NoFloatLiteralsForColorChannels()
    {
        var text = Encoding.UTF8.GetString(
            MaterialRecipePythonEmitter.Emit(Recipe()));
        // Forbidden: any decimal with a non-zero fractional digit
        // (that would indicate a precomputed channel like 0.957
        // instead of the deferred "244 / 255.0"). Divisors like
        // 255.0 / 100.0 and the alpha 1.0 are fine because their
        // fractional part is just .0 .
        var bad = Regex.Matches(text, @"\b\d+\.\d*[1-9]\d*\b");
        bad.Count.Should().Be(0,
            "no precomputed-decimal channel literals allowed - all colors must be '<int> / 255.0'");
    }

    [Fact]
    public void Script_HasRequiredApiSurface()
    {
        var text = Encoding.UTF8.GetString(
            MaterialRecipePythonEmitter.Emit(Recipe()));
        text.Should().Contain("import bpy");
        text.Should().Contain("bpy.data.node_groups.new");
        text.Should().Contain("ShaderNodeTree");
        text.Should().Contain("ShaderNodeRGB");
        text.Should().Contain("ShaderNodeValToRGB");
        text.Should().Contain("ShaderNodeFresnel");
        text.Should().Contain("ShaderNodeSubsurfaceScattering");
        text.Should().Contain("ShaderNodeTexNoise");
        text.Should().Contain("NodeGroupOutput");
    }

    [Fact]
    public void Script_HasThreeColorSlots()
    {
        var text = Encoding.UTF8.GetString(
            MaterialRecipePythonEmitter.Emit(Recipe()));
        text.Should().Contain("\"Highlight\"");
        text.Should().Contain("\"Mid\"");
        text.Should().Contain("\"Shadow\"");
        // exactly 3 ShaderNodeRGB instances
        Regex.Matches(text, @"ShaderNodeRGB").Count.Should().Be(3);
    }

    [Fact]
    public void Script_EchoesTraceHeader()
    {
        var r = Recipe(MaterialPacketId.MythicGoldN1);
        var text = Encoding.UTF8.GetString(MaterialRecipePythonEmitter.Emit(r));
        text.Should().Contain("rcos.mat.emit");
        text.Should().Contain(MaterialRecipe.SchemaTag);
        text.Should().Contain("PacketName: " + r.Name);
        text.Should().Contain("PacketId: " + ((int)r.Id));
    }

    [Fact]
    public void Script_EmbedsByteAsUnitForChannels()
    {
        var r = Recipe(MaterialPacketId.TeluguPainterlyN1);
        var text = Encoding.UTF8.GetString(MaterialRecipePythonEmitter.Emit(r));
        // TeluguPainterly: HighlightR=244, HighlightG=214, HighlightB=138.
        text.Should().Contain("244 / 255.0");
        text.Should().Contain("214 / 255.0");
        text.Should().Contain("138 / 255.0");
    }

    [Fact]
    public void Script_EmbedsHundredthsForStrengthFields()
    {
        var r = Recipe(MaterialPacketId.TeluguPainterlyN1);
        var text = Encoding.UTF8.GetString(MaterialRecipePythonEmitter.Emit(r));
        // RimIntensity=35, SssApproxStrength=22.
        text.Should().Contain("35 / 100.0");
        text.Should().Contain("22 / 100.0");
    }

    [Fact]
    public void Script_EmbedsIntegerOutlineAndSeed()
    {
        var r = Recipe(MaterialPacketId.TeluguPainterlyN1);
        var text = Encoding.UTF8.GetString(MaterialRecipePythonEmitter.Emit(r));
        // OutlineThicknessPx=2, PaperGrainSeed=17041 (both integer literals).
        text.Should().Contain("outline_thickness_px\"] = 2");
        text.Should().Contain("paper_grain_seed\"] = 17041");
    }

    [Fact]
    public void Hash_Null_Throws()
    {
        Action act = () => MaterialRecipePythonEmitter.Hash(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Emit_Null_Throws()
    {
        Action act = () => MaterialRecipePythonEmitter.Emit(null!);
        act.Should().Throw<ArgumentNullException>();
    }
}
