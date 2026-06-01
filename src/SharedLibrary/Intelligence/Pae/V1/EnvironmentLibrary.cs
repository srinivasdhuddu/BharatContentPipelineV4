// Bharat Cinema OS - EnvironmentLibrary §3.3a.
//
// Pure-static resolver for the five locked parametric environment
// archetypes defined in 13_PROCEDURAL_ASSET_NOTE.md §3.3:
//
//   ForestPond        outdoor, low ground (pond cutout), soft fog.
//   VillageSquare     flat ground, warm key light, prop-dense.
//   TempleCourtyard   stone ground, high ambient, sparse props.
//   PalaceHall        indoor proxy, no fog, dim ambient + strong key.
//   MountainValley    expansive ground, cool sky, low prop density.
//
// All parameters are intentionally integers — no floats in the
// canonical form — so cache keys and binding hashes are exact and
// byte-identical across runs. Library is stateless; recipes
// returned by value.
//
// Reason-trace Ns = "rcos.env".

using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Pae.V1;

public static class EnvironmentLibrary
{
    public const string Ns = "rcos.env";

    public static EnvironmentRecipe Resolve(EnvironmentArchetypeId id) => id switch
    {
        EnvironmentArchetypeId.ForestPond => new EnvironmentRecipe(
            Id: EnvironmentArchetypeId.ForestPond,
            Name: "forest-pond",
            GroundExtentCm: 4000,
            GroundElevationCm: -40,
            SkyTintR: 168, SkyTintG: 196, SkyTintB: 188,
            AmbientLightLumens: 240,
            KeyLightAzimuthDeg: 132,
            KeyLightElevationDeg: 38,
            KeyLightLumens: 4200,
            FogDensityMilli: 32,
            PropDensityPerHundredM2: 18,
            LayoutSeed: 23001,
            Schema: EnvironmentRecipe.SchemaTag),

        EnvironmentArchetypeId.VillageSquare => new EnvironmentRecipe(
            Id: EnvironmentArchetypeId.VillageSquare,
            Name: "village-square",
            GroundExtentCm: 3000,
            GroundElevationCm: 0,
            SkyTintR: 232, SkyTintG: 214, SkyTintB: 168,
            AmbientLightLumens: 380,
            KeyLightAzimuthDeg: 96,
            KeyLightElevationDeg: 52,
            KeyLightLumens: 5400,
            FogDensityMilli: 8,
            PropDensityPerHundredM2: 36,
            LayoutSeed: 23002,
            Schema: EnvironmentRecipe.SchemaTag),

        EnvironmentArchetypeId.TempleCourtyard => new EnvironmentRecipe(
            Id: EnvironmentArchetypeId.TempleCourtyard,
            Name: "temple-courtyard",
            GroundExtentCm: 2400,
            GroundElevationCm: 0,
            SkyTintR: 220, SkyTintG: 200, SkyTintB: 156,
            AmbientLightLumens: 460,
            KeyLightAzimuthDeg: 88,
            KeyLightElevationDeg: 64,
            KeyLightLumens: 4800,
            FogDensityMilli: 4,
            PropDensityPerHundredM2: 10,
            LayoutSeed: 23003,
            Schema: EnvironmentRecipe.SchemaTag),

        EnvironmentArchetypeId.PalaceHall => new EnvironmentRecipe(
            Id: EnvironmentArchetypeId.PalaceHall,
            Name: "palace-hall",
            GroundExtentCm: 1800,
            GroundElevationCm: 0,
            SkyTintR: 24, SkyTintG: 16, SkyTintB: 32,
            AmbientLightLumens: 140,
            KeyLightAzimuthDeg: 60,
            KeyLightElevationDeg: 28,
            KeyLightLumens: 6200,
            FogDensityMilli: 0,
            PropDensityPerHundredM2: 14,
            LayoutSeed: 23004,
            Schema: EnvironmentRecipe.SchemaTag),

        EnvironmentArchetypeId.MountainValley => new EnvironmentRecipe(
            Id: EnvironmentArchetypeId.MountainValley,
            Name: "mountain-valley",
            GroundExtentCm: 6000,
            GroundElevationCm: 0,
            SkyTintR: 192, SkyTintG: 212, SkyTintB: 232,
            AmbientLightLumens: 320,
            KeyLightAzimuthDeg: 144,
            KeyLightElevationDeg: 42,
            KeyLightLumens: 4600,
            FogDensityMilli: 18,
            PropDensityPerHundredM2: 6,
            LayoutSeed: 23005,
            Schema: EnvironmentRecipe.SchemaTag),

        _ => throw new InvalidOperationException(
            $"{Ns}|unknown-archetype|id={(int)id}"),
    };

    /// <summary>
    /// Canonical Blake2b-256 hex of the resolved recipe. This is
    /// the EnvironmentId half of any future scene cache key.
    /// </summary>
    public static string RecipeHash(EnvironmentArchetypeId id)
    {
        var recipe = Resolve(id);
        var bytes = CanonicalJson(recipe);
        var hash = Blake2bHash.Hash(bytes, 32);
        return Convert.ToHexString(hash.Digest);
    }

    /// <summary>
    /// All five locked archetype ids in declared order.
    /// </summary>
    public static EnvironmentArchetypeId[] All() => new[]
    {
        EnvironmentArchetypeId.ForestPond,
        EnvironmentArchetypeId.VillageSquare,
        EnvironmentArchetypeId.TempleCourtyard,
        EnvironmentArchetypeId.PalaceHall,
        EnvironmentArchetypeId.MountainValley,
    };

    internal static byte[] CanonicalJson(EnvironmentRecipe r)
    {
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            NumberHandling = JsonNumberHandling.Strict,
            Converters = { new JsonStringEnumConverter() },
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, r, opts);
        return ms.ToArray();
    }
}
