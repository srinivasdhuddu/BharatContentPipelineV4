// Bharat Cinema OS - PAE - SceneSpecPythonEmitter tests.
//
// Coverage:
//   Determinism:
//     * Identical SceneSpec -> byte-identical script bytes + hash.
//     * Different ShotId -> different script hash.
//     * Different env id -> different script hash.
//   Float-safety:
//     * Script bytes are pure ASCII (no host-locale digit weirdness,
//       no UTF-8 BOM).
//     * Script contains no C#-side float literal — every cm value
//       appears as "<int> / 100.0" so the integer fact is preserved.
//   Required Blender API surface (presence checks against emitted text):
//     * import bpy, import math.
//     * primitive_plane_add (ground).
//     * bpy.data.lights.new POINT type (×3 for key/fill/rim).
//     * bpy.data.cameras.new + TRACK_TO constraint.
//     * One char.<role> empty per character.
//     * One prop.<slot> empty per prop, parented to "Props" collection.
//   Header trace lines: PlanHash / ShotId / EnvRecipeHash /
//   MaterialBindingHash / SceneHash all echoed.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.Pae.V1;
using Xunit;

namespace IntegrationTests.Pae;

[Trait("Phase", "Pae-Scene-Emitter")]
public sealed class SceneSpecPythonEmitterTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;
    private const string Utc = "2026-05-04T12:00:00Z";
    private const string PlanHash =
        "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string MatBind =
        "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";

    private static SceneSpec MakeSpec(
        EnvironmentArchetypeId env = EnvironmentArchetypeId.VillageSquare,
        string shotId = "shot-001",
        int attention = 40,
        int propSeed = 17)
    {
        var input = new SceneInput(
            PlanHashBlake2b: PlanHash,
            ShotId: shotId,
            Environment: env,
            MaterialBindingHashBlake2b: MatBind,
            Blocking: new[]
            {
                new SceneBlocking("hero", "h-hash", 0, 0, 0),
                new SceneBlocking("ally", "a-hash", 120, 80, 90),
            },
            FocalRole: "hero",
            AttentionIntensity: attention,
            PropSeed: propSeed,
            CreatedUtcIso: Utc);
        return SceneComposer.Compose(input, D, E, N);
    }

    [Fact]
    public void Emit_IsByteIdenticalForIdenticalSpec()
    {
        var s = MakeSpec();
        var a = SceneSpecPythonEmitter.Emit(s);
        var b = SceneSpecPythonEmitter.Emit(s);
        a.Should().BeEquivalentTo(b);
        SceneSpecPythonEmitter.Hash(a).Should().Be(SceneSpecPythonEmitter.Hash(b));
    }

    [Fact]
    public void Emit_DifferentShotId_ChangesHash()
    {
        var a = SceneSpecPythonEmitter.Emit(MakeSpec(shotId: "shot-001"));
        var b = SceneSpecPythonEmitter.Emit(MakeSpec(shotId: "shot-002"));
        SceneSpecPythonEmitter.Hash(a).Should().NotBe(SceneSpecPythonEmitter.Hash(b));
    }

    [Fact]
    public void Emit_DifferentEnvironment_ChangesHash()
    {
        var a = SceneSpecPythonEmitter.Emit(
            MakeSpec(env: EnvironmentArchetypeId.VillageSquare));
        var b = SceneSpecPythonEmitter.Emit(
            MakeSpec(env: EnvironmentArchetypeId.MountainValley));
        SceneSpecPythonEmitter.Hash(a).Should().NotBe(SceneSpecPythonEmitter.Hash(b));
    }

    [Fact]
    public void Script_IsAsciiOnly()
    {
        var bytes = SceneSpecPythonEmitter.Emit(MakeSpec());
        foreach (var b in bytes)
            b.Should().BeLessThan((byte)128);
    }

    [Fact]
    public void Script_HasNoBom()
    {
        var bytes = SceneSpecPythonEmitter.Emit(MakeSpec());
        bytes.Length.Should().BeGreaterThan(3);
        // UTF-8 BOM = 0xEF 0xBB 0xBF.
        (bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            .Should().BeFalse();
    }

    [Fact]
    public void Script_NoFloatLiteralsForCmValues()
    {
        var text = Encoding.UTF8.GetString(
            SceneSpecPythonEmitter.Emit(MakeSpec()));
        // Every cm value must be emitted as integer "/ 100.0", never
        // as a precomputed decimal. A bare "0.40" or "1.20" in the
        // bpy locations would mean a float crept into the C# side.
        // Allow the divisor "100.0" and the energy divisor "683.0"
        // and "1.0" used as light color tuple.
        var lines = text.Split('\n');
        foreach (var line in lines)
        {
            // Skip header trace lines.
            if (line.StartsWith("#")) continue;
            // location lines must contain "/ 100.0" if they have a
            // decimal at all.
            if (line.Contains("location") || line.Contains("size="))
            {
                var hasDecimal = System.Text.RegularExpressions.Regex.IsMatch(
                    line, @"\b\d+\.\d+\b");
                if (hasDecimal)
                {
                    line.Should().Contain("100.0",
                        "every cm dimension must be deferred-divide " +
                        "(integer / 100.0), never a precomputed float");
                }
            }
        }
    }

    [Fact]
    public void Script_ContainsRequiredBlenderApi()
    {
        var text = Encoding.UTF8.GetString(
            SceneSpecPythonEmitter.Emit(MakeSpec()));
        text.Should().Contain("import bpy");
        text.Should().Contain("import math");
        text.Should().Contain("bpy.ops.mesh.primitive_plane_add");
        text.Should().Contain("bpy.data.lights.new");
        text.Should().Contain("type=\"POINT\"");
        text.Should().Contain("bpy.data.cameras.new");
        text.Should().Contain("TRACK_TO");
    }

    [Fact]
    public void Script_HasThreeLightsOneCameraTwoCharactersAndProps()
    {
        var spec = MakeSpec();
        var text = Encoding.UTF8.GetString(SceneSpecPythonEmitter.Emit(spec));

        // 3 lights (key/fill/rim).
        CountSubstrings(text, "bpy.data.lights.new").Should().Be(3);
        text.Should().Contain("build_light_key()");
        text.Should().Contain("build_light_fill()");
        text.Should().Contain("build_light_rim()");

        // 1 camera.
        CountSubstrings(text, "bpy.data.cameras.new").Should().Be(1);

        // 2 character empties.
        text.Should().Contain("char.hero");
        text.Should().Contain("char.ally");

        // N props.
        CountSubstrings(text, "place_prop_").Should().Be(spec.Props.Count * 2);
    }

    [Fact]
    public void Script_HeaderEchoesTraceFields()
    {
        var spec = MakeSpec();
        var text = Encoding.UTF8.GetString(SceneSpecPythonEmitter.Emit(spec));
        text.Should().Contain("# PlanHash: " + spec.PlanHashBlake2b);
        text.Should().Contain("# ShotId: " + spec.ShotId);
        text.Should().Contain("# EnvRecipeHash: " + spec.EnvironmentRecipeHashBlake2b);
        text.Should().Contain("# MaterialBindingHash: " + spec.MaterialBindingHashBlake2b);
        text.Should().Contain("# SceneHash: " + spec.SceneHashBlake2b);
        text.Should().Contain("# Reason-trace: rcos.scene.emit");
    }

    [Fact]
    public void Hash_NullScript_Throws()
    {
        Action act = () => SceneSpecPythonEmitter.Hash(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    private static int CountSubstrings(string haystack, string needle)
    {
        int count = 0, i = 0;
        while ((i = haystack.IndexOf(needle, i, StringComparison.Ordinal)) >= 0)
        {
            count++;
            i += needle.Length;
        }
        return count;
    }
}
