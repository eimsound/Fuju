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
/// <b>Font smoothing (stem darkening).</b> On macOS on by default, because that is what Core Text does for native
/// text: a freshly created bitmap context smooths fonts, and AppKit text is drawn that way. Smoothing dilates the
/// outlines, by an amount that depends on the fill colour and not on what is behind the text: Core Graphics takes the
/// colour's luminance (linear, Rec. 709) to the nearest quarter, so there are five amounts, the least for black and the
/// most for white. A dilated outline is not a function of the undilated coverage, nor a mixture of the masks of black
/// and white, so each amount is a tone with masks of its own (<see cref="ToneOf"/>), which are those Core Graphics
/// blends when it draws the colour itself. At large sizes the amounts of the lighter tones are the same.
/// </para>
/// <para>
/// The user can turn smoothing off system-wide with <c>defaults write -g AppleFontSmoothing -int 0</c>; that
/// preference is honoured, as AppKit and Zed's GPUI honour it. iOS does not smooth text. Without smoothing every colour
/// has the same masks, and there is one tone.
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
    /// <summary>Whether glyphs are drawn with font smoothing: on macOS, unless the user turned it off, read once from the user's global preferences.</summary>
    public static readonly bool FontSmoothing = OperatingSystem.IsMacOS() && ReadFontSmoothingPreference();

    /// <summary>The gamma of the gray space of <c>CGContextSetGrayFillColor</c>.</summary>
    private const double GenericGrayGamma = 1.8;

    /// <summary>Configures a freshly created alpha-only bitmap context for drawing glyph coverage; <see cref="SetTone"/> sets its fill.</summary>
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

        CoreGraphics.CGContextSetTextMatrix(context, CGAffineTransform.Identity);
    }

    /// <summary>The tone Core Graphics draws text of a colour with: its luminance in quarters, from 0 (black) to 4 (white).</summary>
    public static int ToneOf(Color color)
    {
        if (!FontSmoothing)
        {
            return 0;
        }

        // The two commonest colours, without the powers below.
        if (color.R == color.G && color.G == color.B && color.R is 0 or 1)
        {
            return color.R == 0 ? 0 : 4;
        }

        float luminance = (0.2126f * Linear(color.R)) + (0.7152f * Linear(color.G)) + (0.0722f * Linear(color.B));
        return (int)((luminance * 4) + 0.5f);

        static float Linear(float c)
        {
            c = Math.Clamp(c, 0f, 1f);
            return c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f);
        }
    }

    /// <summary>
    /// Sets the fill of an alpha-only context to a colour of a tone. Only the fill's alpha is stored; its gray, in the
    /// generic gray space of gamma 1.8, selects the smoothing.
    /// </summary>
    public static void SetTone(void* context, int tone) =>
        CoreGraphics.CGContextSetGrayFillColor(context, Math.Pow(tone / 4.0, 1 / GenericGrayGamma), 1);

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
