using SharedLibrary.Enums;
using Microsoft.Extensions.Logging;
// using SharedLibrary.Enums; (already imported below)
using SixLabors.Fonts;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Drawing;
using SixLabors.ImageSharp.Drawing.Processing;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using IOPath = System.IO.Path;

namespace AssetFactoryService.Services;

/// <summary>
/// Generates unique YouTube thumbnails per language channel using SixLabors.ImageSharp.
/// Each channel gets a DIFFERENT layout (5 templates) + translated title + niche colors + channel-specific element.
/// This creates visual differentiation to avoid YouTube duplicate content flags.
/// </summary>
public class ThumbnailService : IThumbnailService
{
    private readonly ILogger<ThumbnailService> _logger;
    private readonly string _mediaBasePath;

    /// <summary>
    /// Standard YouTube thumbnail dimensions.
    /// </summary>
    private const int ThumbnailWidth = 1280;
    private const int ThumbnailHeight = 720;

    /// <summary>
    /// JPEG quality for output (90 = high quality with reasonable file size).
    /// </summary>
    private const int JpegQuality = 90;

    /// <summary>
    /// 5 layout templates - assigned based on language index mod 5.
    /// </summary>
    public enum ThumbnailLayout
    {
        CenteredTitle = 0,
        TitleLeftImageRight = 1,
        TitleTopImageBottom = 2,
        SplitScreen = 3,
        OverlayWithBorder = 4
    }

    /// <summary>
    /// Niche-specific color palettes for thumbnail branding.
    /// </summary>
        private static readonly Dictionary<SharedLibrary.Enums.Niche, NicheColors> NicheColorPalettes = new()
    {
            [SharedLibrary.Enums.Niche.HinduPhilosophy] = new NicheColors("#FF6B00", "#8B4513", "#FFD700", "#1A0A00"),
            [SharedLibrary.Enums.Niche.VedasAndUpanishads] = new NicheColors("#DAA520", "#8B0000", "#FFD700", "#0D0D0D"),
            [SharedLibrary.Enums.Niche.IndianHistory] = new NicheColors("#C17817", "#4A2C00", "#F4A460", "#0F0800"),
            [SharedLibrary.Enums.Niche.MoralStories] = new NicheColors("#4CAF50", "#2E7D32", "#FFD54F", "#0A1A0A"),
            [SharedLibrary.Enums.Niche.TechForBharat] = new NicheColors("#2196F3", "#0D47A1", "#FF6B00", "#0A0A1A"),
            [SharedLibrary.Enums.Niche.HinduScriptureLongForm] = new NicheColors("#FF9800", "#E65100", "#FFF9C4", "#1A0F00"),
            [SharedLibrary.Enums.Niche.SocialInspiration] = new NicheColors("#E91E63", "#9C27B0", "#FFEB3B", "#121212"),
            [SharedLibrary.Enums.Niche.IndianCulture] = new NicheColors("#FF5722", "#795548", "#FFCC02", "#1A1208")
    };

    /// <summary>
    /// Channel-specific decorative elements.
    /// Om symbol (ॐ) for Hindi/Sanskrit-related channels, regional flowers for others.
    /// </summary>
    private static readonly Dictionary<Language, string> ChannelSymbols = new()
    {
        [Language.English] = "🪷",    // Lotus
        [Language.Hindi] = "ॐ",       // Om symbol
        [Language.Telugu] = "🌺",     // Hibiscus (Andhra Pradesh state flower-like)
        [Language.Tamil] = "🌸",      // Cherry blossom (represents Gloriosa lily)
        [Language.Kannada] = "🪻",    // Lotus variant
        [Language.Malayalam] = "🌼",  // White flower (Kanikonna-like)
        [Language.Bengali] = "🌹",    // Rose (Shiuli-like)
        [Language.Marathi] = "ॐ",     // Om symbol (Marathi uses Devanagari)
        [Language.Gujarati] = "🌻",   // Sunflower (marigold-like)
        [Language.Punjabi] = "🌷",    // Tulip (representing Punjab's flowers)
        [Language.Odia] = "🪷"        // Lotus (Odisha's association)
    };

    /// <summary>
    /// Default media storage path (cross-platform compatible).
    /// Can be overridden via constructor parameter or configuration.
    /// </summary>
    private static readonly string DefaultMediaPath = IOPath.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "BharatPipeline", "media");

    public ThumbnailService(ILogger<ThumbnailService> logger, string? mediaBasePath = null)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _mediaBasePath = !string.IsNullOrWhiteSpace(mediaBasePath) ? mediaBasePath : DefaultMediaPath;
    }

    /// <inheritdoc />
    public async Task<string> GenerateUniqueThumbnailAsync(
        Guid scriptId,
        string title,
            Language language,
            SharedLibrary.Enums.Niche niche,
        string? backgroundImagePath = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(title);

        _logger.LogInformation(
            "Generating thumbnail for script {ScriptId}, language {Language}, niche {Niche}",
            scriptId, language, niche);

        // Determine layout based on language index (mod 5 for 5 templates)
        var layout = (ThumbnailLayout)((int)language % 5);
        _logger.LogDebug("Using layout {Layout} for language {Language}", layout, language);

        // Get niche colors
            var colors = NicheColorPalettes.GetValueOrDefault(niche, NicheColorPalettes[SharedLibrary.Enums.Niche.HinduPhilosophy]);

        // Get channel symbol
        var symbol = ChannelSymbols.GetValueOrDefault(language, "🪷");

        // Create output directory
        var outputDir = IOPath.Combine(_mediaBasePath, scriptId.ToString(), "thumbnails");
        Directory.CreateDirectory(outputDir);
        var outputPath = IOPath.Combine(outputDir, $"thumbnail_{language}.jpg");

        // Generate the thumbnail
        using var image = new Image<Rgba32>(ThumbnailWidth, ThumbnailHeight);

        // Apply layout-specific rendering
        await RenderThumbnailAsync(image, layout, title, colors, symbol, backgroundImagePath, cancellationToken);

        // Save as JPEG
        var encoder = new SixLabors.ImageSharp.Formats.Jpeg.JpegEncoder { Quality = JpegQuality };
        await image.SaveAsJpegAsync(outputPath, encoder, cancellationToken);

        _logger.LogInformation("Thumbnail saved to {OutputPath}", outputPath);
        return outputPath;
    }

    /// <inheritdoc />
    public async Task<Dictionary<Language, string>> GenerateAllThumbnailsAsync(
        Guid scriptId,
        Dictionary<Language, string> titles,
            SharedLibrary.Enums.Niche niche,
        string? backgroundImagePath = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(titles);

        _logger.LogInformation(
            "Generating thumbnails for {Count} languages, script {ScriptId}",
            titles.Count, scriptId);

        var results = new Dictionary<Language, string>();

        foreach (var (language, title) in titles)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                var path = await GenerateUniqueThumbnailAsync(
                    scriptId, title, language, niche, backgroundImagePath, cancellationToken);
                results[language] = path;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to generate thumbnail for language {Language}", language);
                // Continue with other languages
            }
        }

        _logger.LogInformation(
            "Generated {SuccessCount}/{TotalCount} thumbnails",
            results.Count, titles.Count);

        return results;
    }

    /// <summary>
    /// Renders the thumbnail using the specified layout template.
    /// </summary>
    private async Task RenderThumbnailAsync(
        Image<Rgba32> image,
        ThumbnailLayout layout,
        string title,
        NicheColors colors,
        string symbol,
        string? backgroundImagePath,
        CancellationToken cancellationToken)
    {
        // Load background image if provided
        Image<Rgba32>? backgroundImage = null;
        if (!string.IsNullOrEmpty(backgroundImagePath) && File.Exists(backgroundImagePath))
        {
            try
            {
                backgroundImage = await Image.LoadAsync<Rgba32>(backgroundImagePath, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to load background image, using solid color");
            }
        }

        try
        {
            switch (layout)
            {
                case ThumbnailLayout.CenteredTitle:
                    RenderCenteredTitleLayout(image, title, colors, symbol, backgroundImage);
                    break;
                case ThumbnailLayout.TitleLeftImageRight:
                    RenderTitleLeftImageRightLayout(image, title, colors, symbol, backgroundImage);
                    break;
                case ThumbnailLayout.TitleTopImageBottom:
                    RenderTitleTopImageBottomLayout(image, title, colors, symbol, backgroundImage);
                    break;
                case ThumbnailLayout.SplitScreen:
                    RenderSplitScreenLayout(image, title, colors, symbol, backgroundImage);
                    break;
                case ThumbnailLayout.OverlayWithBorder:
                    RenderOverlayWithBorderLayout(image, title, colors, symbol, backgroundImage);
                    break;
            }
        }
        finally
        {
            backgroundImage?.Dispose();
        }
    }

    /// <summary>
    /// Layout 1: Centered title with gradient background and symbol above title.
    /// </summary>
    private void RenderCenteredTitleLayout(
        Image<Rgba32> image,
        string title,
        NicheColors colors,
        string symbol,
        Image<Rgba32>? background)
    {
        var backgroundColor = Rgba32.ParseHex(colors.Background);
        var primaryColor = Rgba32.ParseHex(colors.Primary);
        var accentColor = Rgba32.ParseHex(colors.Accent);

        image.Mutate(ctx =>
        {
            // Fill with gradient or background
            if (background != null)
            {
                background.Mutate(b => b.Resize(ThumbnailWidth, ThumbnailHeight));
                ctx.DrawImage(background, new Point(0, 0), 0.6f); // Dimmed background
                // Add dark overlay for text readability
                ctx.Fill(new SolidBrush(new Rgba32(0, 0, 0, 180)),
                    new RectangleF(0, 0, ThumbnailWidth, ThumbnailHeight));
            }
            else
            {
                // Gradient from background to slightly lighter
                ctx.Fill(new SolidBrush(backgroundColor));
                // Add subtle gradient effect using rectangles
                for (int i = 0; i < 10; i++)
                {
                    var alpha = (byte)(30 - i * 3);
                    ctx.Fill(new SolidBrush(new Rgba32(primaryColor.R, primaryColor.G, primaryColor.B, alpha)),
                        new RectangleF(0, ThumbnailHeight - 100 - i * 30, ThumbnailWidth, 30));
                }
            }

            // Draw symbol centered above title
            var symbolFont = GetSymbolFont(72);
            var symbolSize = TextMeasurer.MeasureBounds(symbol, new TextOptions(symbolFont));
            var symbolX = (ThumbnailWidth - symbolSize.Width) / 2;
            ctx.DrawText(symbol, symbolFont, accentColor, new PointF(symbolX, 200));

            // Draw title centered
            var titleFont = GetTitleFont(64);
            var titleOptions = new RichTextOptions(titleFont)
            {
                Origin = new PointF(ThumbnailWidth / 2f, ThumbnailHeight / 2f + 50),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                WrappingLength = ThumbnailWidth - 100
            };
            ctx.DrawText(titleOptions, title, new SolidBrush(Color.White));

            // Draw accent underline
            var underlineY = ThumbnailHeight / 2f + 130;
            ctx.Fill(new SolidBrush(accentColor),
                new RectangleF(ThumbnailWidth / 2f - 150, underlineY, 300, 6));
        });
    }

    /// <summary>
    /// Layout 2: Title on left (60%), image/symbol on right (40%).
    /// </summary>
    private void RenderTitleLeftImageRightLayout(
        Image<Rgba32> image,
        string title,
        NicheColors colors,
        string symbol,
        Image<Rgba32>? background)
    {
        var backgroundColor = Rgba32.ParseHex(colors.Background);
        var primaryColor = Rgba32.ParseHex(colors.Primary);
        var secondaryColor = Rgba32.ParseHex(colors.Secondary);
        var accentColor = Rgba32.ParseHex(colors.Accent);

        var leftWidth = (int)(ThumbnailWidth * 0.6);
        var rightWidth = ThumbnailWidth - leftWidth;

        image.Mutate(ctx =>
        {
            // Left panel - solid with gradient
            ctx.Fill(new SolidBrush(backgroundColor));

            // Right panel - image or accent color
            if (background != null)
            {
                using var cropped = background.Clone(b => b.Resize(rightWidth, ThumbnailHeight));
                ctx.DrawImage(cropped, new Point(leftWidth, 0), 1f);
            }
            else
            {
                ctx.Fill(new SolidBrush(secondaryColor),
                    new RectangleF(leftWidth, 0, rightWidth, ThumbnailHeight));
            }

            // Diagonal separator
            var path = new PathBuilder()
                .AddLine(new PointF(leftWidth - 50, 0), new PointF(leftWidth + 50, 0))
                .AddLine(new PointF(leftWidth + 50, 0), new PointF(leftWidth - 50, ThumbnailHeight))
                .AddLine(new PointF(leftWidth - 50, ThumbnailHeight), new PointF(leftWidth - 100, ThumbnailHeight))
                .AddLine(new PointF(leftWidth - 100, ThumbnailHeight), new PointF(leftWidth - 50, 0))
                .Build();
            ctx.Fill(new SolidBrush(primaryColor), path);

            // Title on left with padding
            var titleFont = GetTitleFont(56);
            var titleOptions = new RichTextOptions(titleFont)
            {
                Origin = new PointF(60, ThumbnailHeight / 2f),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                WrappingLength = leftWidth - 150
            };
            ctx.DrawText(titleOptions, title, new SolidBrush(Color.White));

            // Symbol in corner
            var symbolFont = GetSymbolFont(80);
            ctx.DrawText(symbol, symbolFont, accentColor, new PointF(60, 50));
        });
    }

    /// <summary>
    /// Layout 3: Title on top (40%), image on bottom (60%).
    /// </summary>
    private void RenderTitleTopImageBottomLayout(
        Image<Rgba32> image,
        string title,
        NicheColors colors,
        string symbol,
        Image<Rgba32>? background)
    {
        var backgroundColor = Rgba32.ParseHex(colors.Background);
        var primaryColor = Rgba32.ParseHex(colors.Primary);
        var accentColor = Rgba32.ParseHex(colors.Accent);

        var topHeight = (int)(ThumbnailHeight * 0.4);
        var bottomHeight = ThumbnailHeight - topHeight;

        image.Mutate(ctx =>
        {
            // Top panel - branded color
            ctx.Fill(new SolidBrush(primaryColor),
                new RectangleF(0, 0, ThumbnailWidth, topHeight));

            // Bottom panel - image or background
            if (background != null)
            {
                using var cropped = background.Clone(b => b.Resize(ThumbnailWidth, bottomHeight));
                ctx.DrawImage(cropped, new Point(0, topHeight), 1f);
            }
            else
            {
                ctx.Fill(new SolidBrush(backgroundColor),
                    new RectangleF(0, topHeight, ThumbnailWidth, bottomHeight));
            }

            // Title in top section
            var titleFont = GetTitleFont(52);
            var titleOptions = new RichTextOptions(titleFont)
            {
                Origin = new PointF(ThumbnailWidth / 2f, topHeight / 2f),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                WrappingLength = ThumbnailWidth - 120
            };
            ctx.DrawText(titleOptions, title, new SolidBrush(Color.White));

            // Symbol in top-right corner
            var symbolFont = GetSymbolFont(64);
            ctx.DrawText(symbol, symbolFont, accentColor, new PointF(ThumbnailWidth - 100, 20));

            // Accent bar at junction
            ctx.Fill(new SolidBrush(accentColor),
                new RectangleF(0, topHeight - 4, ThumbnailWidth, 8));
        });
    }

    /// <summary>
    /// Layout 4: Vertical split screen - left color panel, right image.
    /// </summary>
    private void RenderSplitScreenLayout(
        Image<Rgba32> image,
        string title,
        NicheColors colors,
        string symbol,
        Image<Rgba32>? background)
    {
        var backgroundColor = Rgba32.ParseHex(colors.Background);
        var primaryColor = Rgba32.ParseHex(colors.Primary);
        var secondaryColor = Rgba32.ParseHex(colors.Secondary);
        var accentColor = Rgba32.ParseHex(colors.Accent);

        var halfWidth = ThumbnailWidth / 2;

        image.Mutate(ctx =>
        {
            // Left half - gradient background
            ctx.Fill(new SolidBrush(backgroundColor),
                new RectangleF(0, 0, halfWidth, ThumbnailHeight));

            // Add gradient stripes
            for (int i = 0; i < 5; i++)
            {
                var alpha = (byte)(100 - i * 15);
                ctx.Fill(new SolidBrush(new Rgba32(primaryColor.R, primaryColor.G, primaryColor.B, alpha)),
                    new RectangleF(0, i * (ThumbnailHeight / 5), halfWidth, ThumbnailHeight / 5));
            }

            // Right half - image or secondary color
            if (background != null)
            {
                using var cropped = background.Clone(b => b.Resize(halfWidth, ThumbnailHeight));
                ctx.DrawImage(cropped, new Point(halfWidth, 0), 1f);
            }
            else
            {
                ctx.Fill(new SolidBrush(secondaryColor),
                    new RectangleF(halfWidth, 0, halfWidth, ThumbnailHeight));
            }

            // Vertical divider
            ctx.Fill(new SolidBrush(accentColor),
                new RectangleF(halfWidth - 4, 0, 8, ThumbnailHeight));

            // Title on left side, vertically centered
            var titleFont = GetTitleFont(48);
            var titleOptions = new RichTextOptions(titleFont)
            {
                Origin = new PointF(halfWidth / 2f, ThumbnailHeight / 2f),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                WrappingLength = halfWidth - 80
            };
            ctx.DrawText(titleOptions, title, new SolidBrush(Color.White));

            // Large symbol at bottom-left
            var symbolFont = GetSymbolFont(96);
            ctx.DrawText(symbol, symbolFont, accentColor, new PointF(40, ThumbnailHeight - 130));
        });
    }

    /// <summary>
    /// Layout 5: Full background image with colored border overlay and title.
    /// </summary>
    private void RenderOverlayWithBorderLayout(
        Image<Rgba32> image,
        string title,
        NicheColors colors,
        string symbol,
        Image<Rgba32>? background)
    {
        var backgroundColor = Rgba32.ParseHex(colors.Background);
        var primaryColor = Rgba32.ParseHex(colors.Primary);
        var accentColor = Rgba32.ParseHex(colors.Accent);

        const int borderWidth = 20;

        image.Mutate(ctx =>
        {
            // Full background
            if (background != null)
            {
                background.Mutate(b => b.Resize(ThumbnailWidth, ThumbnailHeight));
                ctx.DrawImage(background, new Point(0, 0), 1f);
                // Dark overlay for text readability
                ctx.Fill(new SolidBrush(new Rgba32(0, 0, 0, 150)),
                    new RectangleF(0, 0, ThumbnailWidth, ThumbnailHeight));
            }
            else
            {
                ctx.Fill(new SolidBrush(backgroundColor));
            }

            // Colored border frame
            // Top border
            ctx.Fill(new SolidBrush(primaryColor),
                new RectangleF(0, 0, ThumbnailWidth, borderWidth));
            // Bottom border
            ctx.Fill(new SolidBrush(primaryColor),
                new RectangleF(0, ThumbnailHeight - borderWidth, ThumbnailWidth, borderWidth));
            // Left border
            ctx.Fill(new SolidBrush(primaryColor),
                new RectangleF(0, 0, borderWidth, ThumbnailHeight));
            // Right border
            ctx.Fill(new SolidBrush(primaryColor),
                new RectangleF(ThumbnailWidth - borderWidth, 0, borderWidth, ThumbnailHeight));

            // Inner accent border
            const int innerBorderWidth = 6;
            const int innerOffset = borderWidth + 10;
            ctx.Fill(new SolidBrush(accentColor),
                new RectangleF(innerOffset, innerOffset,
                    ThumbnailWidth - 2 * innerOffset, innerBorderWidth)); // Top
            ctx.Fill(new SolidBrush(accentColor),
                new RectangleF(innerOffset, ThumbnailHeight - innerOffset - innerBorderWidth,
                    ThumbnailWidth - 2 * innerOffset, innerBorderWidth)); // Bottom
            ctx.Fill(new SolidBrush(accentColor),
                new RectangleF(innerOffset, innerOffset,
                    innerBorderWidth, ThumbnailHeight - 2 * innerOffset)); // Left
            ctx.Fill(new SolidBrush(accentColor),
                new RectangleF(ThumbnailWidth - innerOffset - innerBorderWidth, innerOffset,
                    innerBorderWidth, ThumbnailHeight - 2 * innerOffset)); // Right

            // Centered title
            var titleFont = GetTitleFont(58);
            var titleOptions = new RichTextOptions(titleFont)
            {
                Origin = new PointF(ThumbnailWidth / 2f, ThumbnailHeight / 2f),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                WrappingLength = ThumbnailWidth - 150
            };
            ctx.DrawText(titleOptions, title, new SolidBrush(Color.White));

            // Symbol in corner
            var symbolFont = GetSymbolFont(72);
            ctx.DrawText(symbol, symbolFont, accentColor,
                new PointF(ThumbnailWidth - 100, ThumbnailHeight - 100));
        });
    }

    /// <summary>
    /// Gets a font for title text. Falls back to system fonts if custom fonts unavailable.
    /// </summary>
    private static Font GetTitleFont(float size)
    {
        try
        {
            // Try to use Noto Sans which supports Indian scripts
            if (SystemFonts.TryGet("Noto Sans", out var family))
            {
                return family.CreateFont(size, FontStyle.Bold);
            }
            // Fallback to Arial or other common font
            if (SystemFonts.TryGet("Arial", out family))
            {
                return family.CreateFont(size, FontStyle.Bold);
            }
            // Use first available system font
            return SystemFonts.CreateFont(SystemFonts.Families.First().Name, size, FontStyle.Bold);
        }
        catch
        {
            // Ultimate fallback - will throw if no fonts available at all (rare)
            return SystemFonts.CreateFont(SystemFonts.Families.First().Name, size, FontStyle.Bold);
        }
    }

    /// <summary>
    /// Gets a font for symbol/emoji rendering.
    /// </summary>
    private static Font GetSymbolFont(float size)
    {
        try
        {
            // Try emoji-capable fonts
            if (SystemFonts.TryGet("Noto Color Emoji", out var family))
            {
                return family.CreateFont(size);
            }
            if (SystemFonts.TryGet("Segoe UI Emoji", out family))
            {
                return family.CreateFont(size);
            }
            // Fall back to regular font (may not render emojis correctly)
            return GetTitleFont(size);
        }
        catch
        {
            return GetTitleFont(size);
        }
    }

    /// <summary>
    /// Color palette for a specific niche.
    /// </summary>
    private record NicheColors(string Primary, string Secondary, string Accent, string Background);
}
