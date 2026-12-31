using Fuju.Apple.Typography.Interop;

namespace Fuju.Apple.Typography;

/// <summary>
/// The one place that decides how glyphs look: anti-aliasing, font smoothing and subpixel positioning.
/// Every bitmap context that draws text for the text system, and the reference rendering the tests compare
/// against, is configured here.
/// </summary>
/// <remarks>
/// <para>
/// <b>Anti-aliasing.</b> Grayscale only. The target is an alpha-only context, so Core Graphics cannot
/// produce LCD (per-channel) coverage; macOS has not drawn LCD text since 10.14 anyway.
/// </para>
/// <para>
/// <b>Font smoothing (stem darkening).</b> On by default, because that is what Core Text does for native
/// text: a freshly created bitmap context smooths fonts, and AppKit text is drawn that way. Smoothing
/// dilates the outlines, nearly the same for dark and for light fill colours. The amount Core Graphics applies
/// depends a little on the fill colour, which <see cref="Fuju.Typography.ITextSystem.RasterizeGlyph"/> does
/// not receive, so the level for a black fill is used for every colour. The user can turn smoothing off
/// system-wide with <c>defaults write -g AppleFontSmoothing -int 0</c>; that preference is honoured, as
/// AppKit and Zed's GPUI honour it. Revisit this decision here and nowhere else.
/// </para>
/// <para>
/// <b>Subpixel positioning.</b> Glyphs are drawn at the exact fractional position requested; Core
/// Graphics' own quantisation of positions is disabled so that the caller's subpixel bucket is the only one. The
/// exception is a baseline on a whole pixel, which <see cref="GlyphRasterizer"/> draws 1/256 of a pixel off it: there Core
/// Text fits a small glyph to the pixel rows, and a glyph's shape does not depend on where it lands.
/// </para>
/// </remarks>
internal static unsafe class GlyphRendering
{
    /// <summary>Whether glyphs are drawn with font smoothing, read once from the user's global preferences.</summary>
    public static readonly bool FontSmoothing = ReadFontSmoothingPreference();

    /// <summary>Configures a freshly created alpha-only bitmap context for drawing glyph coverage.</summary>
    public static void Configure(void* context)
    {
        CoreGraphics.CGContextSetAllowsAntialiasing(context, 1);
        CoreGraphics.CGContextSetShouldAntialias(context, 1);

        byte smoothing = FontSmoothing ? (byte)1 : (byte)0;
        CoreGraphics.CGContextSetAllowsFontSmoothing(context, smoothing);
        CoreGraphics.CGContextSetShouldSmoothFonts(context, smoothing);

        CoreGraphics.CGContextSetAllowsFontSubpixelPositioning(context, 1);
        CoreGraphics.CGContextSetShouldSubpixelPositionFonts(context, 1);
        CoreGraphics.CGContextSetAllowsFontSubpixelQuantization(context, 0);
        CoreGraphics.CGContextSetShouldSubpixelQuantizeFonts(context, 0);

        // In an alpha-only context only the alpha of the fill matters for coverage; the gray value selects
        // the smoothing level a black fill would get.
        CoreGraphics.CGContextSetGrayFillColor(context, 0, 1);
        CoreGraphics.CGContextSetTextMatrix(context, CGAffineTransform.Identity);
    }

    /// <summary>False only when the global <c>AppleFontSmoothing</c> preference is set to 0.</summary>
    private static bool ReadFontSmoothingPreference()
    {
        void* key = CF.CreateString("AppleFontSmoothing");
        void* value = CF.CFPreferencesCopyAppValue(key, DataSymbols.kCFPreferencesAnyApplication);
        CF.Release(key);
        if (value == null)
        {
            return true;
        }

        long level = 1;
        if (CF.CFGetTypeID(value) == CF.CFNumberGetTypeID())
        {
            CF.CFNumberGetValue(value, CF.kCFNumberSInt64Type, &level);
        }

        CF.Release(value);
        return level != 0;
    }
}
