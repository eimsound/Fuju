using System.Runtime.InteropServices;
using Fuju.Apple.Interop;

namespace Fuju.Apple.Typography.Interop;

/// <summary>The Core Text functions and constants used by the text system.</summary>
/// <remarks>
/// Object parameters are untyped Core Foundation references. "Copy" and "Create" functions return
/// a +1 reference the caller must release; "Get" functions return a borrowed reference.
/// Constants have the SDK headers' values.
/// </remarks>
internal static unsafe partial class CoreText
{
    /// <summary><c>kCTFontUIFontSystem</c>.</summary>
    public const uint kCTFontUIFontSystem = 2;

    /// <summary><c>kCTFontOrientationHorizontal</c>.</summary>
    public const uint kCTFontOrientationHorizontal = 1;

    /// <summary><c>kCTFontTraitItalic</c>.</summary>
    public const uint kCTFontTraitItalic = 1u << 0;

    /// <summary><c>kCTFontTraitBold</c>.</summary>
    public const uint kCTFontTraitBold = 1u << 1;

    /// <summary><c>kCTFontTraitColorGlyphs</c>: the font has <c>sbix</c>, <c>COLR</c> or <c>SVG </c> glyphs.</summary>
    public const uint kCTFontTraitColorGlyphs = 1u << 13;

    /// <summary><c>kCTRunStatusRightToLeft</c>.</summary>
    public const uint kCTRunStatusRightToLeft = 1u << 0;

    // Fonts and descriptors.

    [LibraryImport(Libraries.CoreText)]
    public static partial void* CTFontCreateUIFontForLanguage(uint uiType, double size, void* language);

    [LibraryImport(Libraries.CoreText)]
    public static partial void* CTFontCreateWithFontDescriptor(void* descriptor, double size, CGAffineTransform* matrix);

    [LibraryImport(Libraries.CoreText)]
    public static partial void* CTFontCreateCopyWithAttributes(void* font, double size, CGAffineTransform* matrix, void* attributes);

    [LibraryImport(Libraries.CoreText)]
    public static partial void* CTFontCopyFontDescriptor(void* font);

    [LibraryImport(Libraries.CoreText)]
    public static partial void* CTFontDescriptorCreateWithAttributes(void* attributes);

    [LibraryImport(Libraries.CoreText)]
    public static partial void* CTFontDescriptorCreateCopyWithAttributes(void* original, void* attributes);

    [LibraryImport(Libraries.CoreText)]
    public static partial void* CTFontDescriptorCreateMatchingFontDescriptor(void* descriptor, void* mandatoryAttributes);

    [LibraryImport(Libraries.CoreText)]
    public static partial void* CTFontDescriptorCopyAttribute(void* descriptor, void* attribute);

    [LibraryImport(Libraries.CoreText)]
    public static partial void* CTFontCopyPostScriptName(void* font);

    [LibraryImport(Libraries.CoreText)]
    public static partial void* CTFontCopyFamilyName(void* font);

    [LibraryImport(Libraries.CoreText)]
    public static partial void* CTFontCopyVariation(void* font);

    [LibraryImport(Libraries.CoreText)]
    public static partial void* CTFontManagerCreateFontDescriptorsFromData(void* data);

    [LibraryImport(Libraries.CoreText)]
    public static partial void* CTFontDescriptorCreateCopyWithVariation(void* original, void* variationIdentifier, double variationValue);



    [LibraryImport(Libraries.CoreText)]
    public static partial uint CTFontGetSymbolicTraits(void* font);

    [LibraryImport(Libraries.CoreText)]
    public static partial double CTFontGetSize(void* font);

    [LibraryImport(Libraries.CoreText)]
    public static partial double CTFontGetAscent(void* font);

    [LibraryImport(Libraries.CoreText)]
    public static partial double CTFontGetDescent(void* font);

    [LibraryImport(Libraries.CoreText)]
    public static partial double CTFontGetCapHeight(void* font);

    [LibraryImport(Libraries.CoreText)]
    public static partial double CTFontGetXHeight(void* font);

    [LibraryImport(Libraries.CoreText)]
    public static partial double CTFontGetLeading(void* font);

    [LibraryImport(Libraries.CoreText)]
    public static partial double CTFontGetUnderlinePosition(void* font);

    [LibraryImport(Libraries.CoreText)]
    public static partial double CTFontGetUnderlineThickness(void* font);

    // Typesetters.

    [LibraryImport(Libraries.CoreText)]
    public static partial void* CTTypesetterCreateWithAttributedStringAndOptions(void* attributedString, void* options);

    [LibraryImport(Libraries.CoreText)]
    public static partial void* CTTypesetterCreateLine(void* typesetter, CFRange range);

    [LibraryImport(Libraries.CoreText)]
    public static partial CGRect CTFontGetBoundingRectsForGlyphs(void* font, uint orientation, ushort* glyphs, CGRect* boundingRects, nint count);

    [LibraryImport(Libraries.CoreText)]
    public static partial double CTFontGetAdvancesForGlyphs(void* font, uint orientation, ushort* glyphs, CGSize* advances, nint count);

    [LibraryImport(Libraries.CoreText)]
    public static partial byte CTFontGetGlyphsForCharacters(void* font, char* characters, ushort* glyphs, nint count);

    [LibraryImport(Libraries.CoreText)]
    public static partial void CTFontDrawGlyphs(void* font, ushort* glyphs, CGPoint* positions, nuint count, void* context);

    /// <summary>A glyph's outline as a <c>CGPath</c> (+1), or null when it has none (a bitmap glyph).</summary>
    [LibraryImport(Libraries.CoreText)]
    public static partial void* CTFontCreatePathForGlyph(void* font, ushort glyph, CGAffineTransform* matrix);

    // Lines and runs.

    [LibraryImport(Libraries.CoreText)]
    public static partial void* CTLineCreateWithAttributedString(void* attributedString);

    [LibraryImport(Libraries.CoreText)]
    public static partial double CTLineGetTypographicBounds(void* line, double* ascent, double* descent, double* leading);

    [LibraryImport(Libraries.CoreText)]
    public static partial nint CTLineGetGlyphCount(void* line);

    [LibraryImport(Libraries.CoreText)]
    public static partial void* CTLineGetGlyphRuns(void* line);

    [LibraryImport(Libraries.CoreText)]
    public static partial void CTLineDraw(void* line, void* context);

    [LibraryImport(Libraries.CoreText)]
    public static partial nint CTRunGetGlyphCount(void* run);

    [LibraryImport(Libraries.CoreText)]
    public static partial void* CTRunGetAttributes(void* run);

    [LibraryImport(Libraries.CoreText)]
    public static partial uint CTRunGetStatus(void* run);

    [LibraryImport(Libraries.CoreText)]
    public static partial CFRange CTRunGetStringRange(void* run);

    [LibraryImport(Libraries.CoreText)]
    public static partial ushort* CTRunGetGlyphsPtr(void* run);

    [LibraryImport(Libraries.CoreText)]
    public static partial void CTRunGetGlyphs(void* run, CFRange range, ushort* buffer);

    [LibraryImport(Libraries.CoreText)]
    public static partial CGPoint* CTRunGetPositionsPtr(void* run);

    [LibraryImport(Libraries.CoreText)]
    public static partial void CTRunGetPositions(void* run, CFRange range, CGPoint* buffer);

    [LibraryImport(Libraries.CoreText)]
    public static partial nint* CTRunGetStringIndicesPtr(void* run);

    [LibraryImport(Libraries.CoreText)]
    public static partial void CTRunGetStringIndices(void* run, CFRange range, nint* buffer);
}
