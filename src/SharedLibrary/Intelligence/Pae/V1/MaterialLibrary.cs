// Bharat Cinema OS - MaterialLibrary §3.2.
//
// Pure-static resolver for the five locked EEVEE-Next stylized
// material packets defined in 13_PROCEDURAL_ASSET_NOTE.md §3.2:
//
//   MP-TeluguPainterly-N1    -> warm ochre/turmeric, paper grain.
//   MP-MythicGold-N1         -> high-rim gold, deep maroon shadow.
//   MP-ChildStorybook-N1     -> pastel, thick outline, soft SSS.
//   MP-DevotionalAura-N1     -> saffron-cream, strong rim halo.
//   MP-SliceOfLifeNaturalN1  -> low-saturation natural, no outline.
//
// All parameters are intentionally integers — no floats in the
// canonical form — so cache keys and binding hashes are exact and
// byte-identical across runs and platforms. The library itself is
// stateless; recipes are returned by value.
//
// Reason-trace Ns = "rcos.mat".

using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Pae.V1;

public static class MaterialLibrary
{
    public const string Ns = "rcos.mat";

    public static MaterialRecipe Resolve(MaterialPacketId id) => id switch
    {
        MaterialPacketId.TeluguPainterlyN1 => new MaterialRecipe(
            Id: MaterialPacketId.TeluguPainterlyN1,
            Name: "MP-TeluguPainterly-N1",
            HighlightR: 244, HighlightG: 214, HighlightB: 138,
            MidR: 196, MidG: 142, MidB: 78,
            ShadowR: 92, ShadowG: 52, ShadowB: 28,
            RimIntensity: 35,
            SssApproxStrength: 22,
            OutlineThicknessPx: 2,
            PaperGrainSeed: 17041,
            Schema: MaterialRecipe.SchemaTag),

        MaterialPacketId.MythicGoldN1 => new MaterialRecipe(
            Id: MaterialPacketId.MythicGoldN1,
            Name: "MP-MythicGold-N1",
            HighlightR: 255, HighlightG: 224, HighlightB: 128,
            MidR: 210, MidG: 156, MidB: 48,
            ShadowR: 72, ShadowG: 18, ShadowB: 22,
            RimIntensity: 78,
            SssApproxStrength: 15,
            OutlineThicknessPx: 1,
            PaperGrainSeed: 17042,
            Schema: MaterialRecipe.SchemaTag),

        MaterialPacketId.ChildStorybookN1 => new MaterialRecipe(
            Id: MaterialPacketId.ChildStorybookN1,
            Name: "MP-ChildStorybook-N1",
            HighlightR: 252, HighlightG: 236, HighlightB: 214,
            MidR: 218, MidG: 188, MidB: 200,
            ShadowR: 124, ShadowG: 104, ShadowB: 152,
            RimIntensity: 12,
            SssApproxStrength: 58,
            OutlineThicknessPx: 5,
            PaperGrainSeed: 17043,
            Schema: MaterialRecipe.SchemaTag),

        MaterialPacketId.DevotionalAuraN1 => new MaterialRecipe(
            Id: MaterialPacketId.DevotionalAuraN1,
            Name: "MP-DevotionalAura-N1",
            HighlightR: 255, HighlightG: 244, HighlightB: 196,
            MidR: 240, MidG: 180, MidB: 84,
            ShadowR: 132, ShadowG: 64, ShadowB: 22,
            RimIntensity: 92,
            SssApproxStrength: 30,
            OutlineThicknessPx: 1,
            PaperGrainSeed: 17044,
            Schema: MaterialRecipe.SchemaTag),

        MaterialPacketId.SliceOfLifeNaturalN1 => new MaterialRecipe(
            Id: MaterialPacketId.SliceOfLifeNaturalN1,
            Name: "MP-SliceOfLifeNatural-N1",
            HighlightR: 220, HighlightG: 214, HighlightB: 198,
            MidR: 164, MidG: 152, MidB: 132,
            ShadowR: 68, ShadowG: 60, ShadowB: 54,
            RimIntensity: 8,
            SssApproxStrength: 18,
            OutlineThicknessPx: 0,
            PaperGrainSeed: 17045,
            Schema: MaterialRecipe.SchemaTag),

        _ => throw new InvalidOperationException(
            $"{Ns}|unknown-packet|id={(int)id}"),
    };

    /// <summary>
    /// Canonical Blake2b-256 hex of the resolved recipe. This is the
    /// `MaterialId` half of the (AssetId, MaterialId) cache key
    /// promised in §3.2.
    /// </summary>
    public static string RecipeHash(MaterialPacketId id)
    {
        var recipe = Resolve(id);
        var bytes = CanonicalJson(recipe);
        var hash = Blake2bHash.Hash(bytes, 32);
        return Convert.ToHexString(hash.Digest);
    }

    /// <summary>
    /// All five locked packet ids in declared order. Useful for
    /// fixture iteration and registry self-tests.
    /// </summary>
    public static MaterialPacketId[] All() => new[]
    {
        MaterialPacketId.TeluguPainterlyN1,
        MaterialPacketId.MythicGoldN1,
        MaterialPacketId.ChildStorybookN1,
        MaterialPacketId.DevotionalAuraN1,
        MaterialPacketId.SliceOfLifeNaturalN1,
    };

    internal static byte[] CanonicalJson(MaterialRecipe r)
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
