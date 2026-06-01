// Bharat Cinema OS - Phase B substrate. Dimensional-style dial (8 styles).
// Source of truth: src/MyBrotherMemory/03_OUTPUT_MATRIX.md section 7.

namespace SharedLibrary.Intelligence.Cinema.V1;

/// <summary>
/// 8 dimensional styles. Tag values match the matrix dim-* slugs.
/// </summary>
public enum DimensionalStyle
{
    Dim3DFull = 1,
    Dim25DParallax = 2,
    Dim3DPlus25D = 3,
    Dim2DFlat = 4,
    DimStereo3DSbs = 5,
    DimStereo3DAnaglyph = 6,
    DimDepthRgbPair = 7,
    DimVolumetricLight = 8,
}

public static class DimensionalStyleExtensions
{
    public const string Ns = "cinema.dial.dimension";
    public const int ExpectedCount = 8;

    public static string Tag(this DimensionalStyle s) => s switch
    {
        DimensionalStyle.Dim3DFull            => "dim-3d-full",
        DimensionalStyle.Dim25DParallax       => "dim-2.5d-parallax",
        DimensionalStyle.Dim3DPlus25D         => "dim-3d-plus-2.5d",
        DimensionalStyle.Dim2DFlat            => "dim-2d-flat",
        DimensionalStyle.DimStereo3DSbs       => "dim-stereo-3d-sbs",
        DimensionalStyle.DimStereo3DAnaglyph  => "dim-stereo-3d-anaglyph",
        DimensionalStyle.DimDepthRgbPair      => "dim-depth-rgb-pair",
        DimensionalStyle.DimVolumetricLight   => "dim-volumetric-light",
        _ => throw new System.InvalidOperationException(Ns + "|unknown-style"),
    };

    /// <summary>Tag -> enum round-trip. Returns false on null/empty/unknown.</summary>
    public static bool TryParse(string? tag, out DimensionalStyle result)
    {
        result = default;
        if (string.IsNullOrWhiteSpace(tag)) return false;
        foreach (var s in System.Enum.GetValues<DimensionalStyle>())
        {
            if (s.Tag().Equals(tag, System.StringComparison.Ordinal))
            {
                result = s;
                return true;
            }
        }
        return false;
    }

    /// <summary>Tag -> enum round-trip. Throws on null/empty/unknown with Ns|parse|unknown-tag:&lt;tag&gt;.</summary>
    public static DimensionalStyle Parse(string tag)
    {
        if (TryParse(tag, out var result)) return result;
        throw new System.InvalidOperationException(Ns + "|parse|unknown-tag:" + (tag ?? string.Empty));
    }
}
