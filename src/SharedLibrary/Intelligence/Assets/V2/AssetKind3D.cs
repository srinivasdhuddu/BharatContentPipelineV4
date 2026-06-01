// AL1 — Asset Library v2 · 3D-only KIND taxonomy.
//
// Distinct from SharedLibrary.Contracts.Asset.V1.AssetKind (which carries
// the manifest planner taxonomy: Character/Background/Prop/Voice/Bgm/Other).
// This enum is the on-disk + ai.AssetRegistry classification for the
// Stage-1 asset library — strictly 3D / cinematic visual assets.
//
// Operator scope (locked at v2 plan): "Assets in the sense 3D only it can
// handles for environments, materials, nature, vfx".  No slideshow/voice/bgm/mp4.

namespace SharedLibrary.Intelligence.Assets.V2;

/// <summary>
/// 11 in-scope KINDs for the asset library v2.  String-converted on the EF
/// entity side as lowercase-snake (matches on-disk folder names verbatim).
/// </summary>
public enum AssetKind3D
{
    /// <summary>Rigged character (.blend with armature).</summary>
    Rig         = 0,
    /// <summary>HDRI environment (.hdr / .exr).</summary>
    EnvHdri     = 1,
    /// <summary>Material / shader graph (.blend material).</summary>
    Material    = 2,
    /// <summary>Nature set — trees, rocks, foliage cluster.</summary>
    NatureSet   = 3,
    /// <summary>VFX asset — particle / fluid / smoke setup.</summary>
    Vfx         = 4,
    /// <summary>Prop — non-rigged static mesh.</summary>
    Prop        = 5,
    /// <summary>Decal — projected detail texture.</summary>
    Decal       = 6,
    /// <summary>Standalone texture (PBR set or single map).</summary>
    Texture     = 7,
    /// <summary>Look-up-table for grading (.cube / .3dl).</summary>
    Lut         = 8,
    /// <summary>Reference plate — 2D image / video reference for layout.</summary>
    RefPlate    = 9,
    /// <summary>Pre-rendered 3D sprite (billboard / matte impostor).</summary>
    Sprite3D    = 10,
}

/// <summary>Pure static helpers for <see cref="AssetKind3D"/> · stateless · reason-traced.</summary>
public static class AssetKind3DExtensions
{
    private const string Ns = "asset.kind3d";

    /// <summary>
    /// Canonical lowercase-snake folder name for this kind.
    /// Used by <c>AssetPathContract</c> as the 1st path segment.
    /// </summary>
    public static string ToFolderName(this AssetKind3D kind) => kind switch
    {
        AssetKind3D.Rig         => "rig",
        AssetKind3D.EnvHdri     => "env_hdri",
        AssetKind3D.Material    => "material",
        AssetKind3D.NatureSet   => "nature_set",
        AssetKind3D.Vfx         => "vfx",
        AssetKind3D.Prop        => "prop",
        AssetKind3D.Decal       => "decal",
        AssetKind3D.Texture     => "texture",
        AssetKind3D.Lut         => "lut",
        AssetKind3D.RefPlate    => "refplate",
        AssetKind3D.Sprite3D    => "sprite_3d",
        _ => throw new System.ArgumentOutOfRangeException(
            nameof(kind), kind, $"{Ns}: unknown AssetKind3D value"),
    };

    /// <summary>Inverse of <see cref="ToFolderName"/>.  Returns null on unknown folder.</summary>
    public static AssetKind3D? TryFromFolderName(string folder) => folder switch
    {
        "rig"         => AssetKind3D.Rig,
        "env_hdri"    => AssetKind3D.EnvHdri,
        "material"    => AssetKind3D.Material,
        "nature_set"  => AssetKind3D.NatureSet,
        "vfx"         => AssetKind3D.Vfx,
        "prop"        => AssetKind3D.Prop,
        "decal"       => AssetKind3D.Decal,
        "texture"     => AssetKind3D.Texture,
        "lut"         => AssetKind3D.Lut,
        "refplate"    => AssetKind3D.RefPlate,
        "sprite_3d"   => AssetKind3D.Sprite3D,
        _             => null,
    };

    /// <summary>All 11 in-scope KINDs in declaration order.</summary>
    public static readonly System.Collections.Generic.IReadOnlyList<AssetKind3D> All =
    [
        AssetKind3D.Rig, AssetKind3D.EnvHdri, AssetKind3D.Material,
        AssetKind3D.NatureSet, AssetKind3D.Vfx, AssetKind3D.Prop,
        AssetKind3D.Decal, AssetKind3D.Texture, AssetKind3D.Lut,
        AssetKind3D.RefPlate, AssetKind3D.Sprite3D,
    ];
}
