using System.Runtime.InteropServices;

namespace Fuju.Windows.Typography.Interop;

/// <summary>Constants from the Windows SDK headers (<c>dwrite_3.h</c>, <c>winuser.h</c>, <c>winnt.h</c>, <c>winerror.h</c>).</summary>
/// <remarks>Every constant has the header's name.</remarks>
internal static class DW
{
    public const int S_OK = 0;
    public const int DWRITE_FACTORY_TYPE_SHARED = 0;
    public const int DWRITE_FONT_WEIGHT_NORMAL = 400;
    public const int DWRITE_FONT_STRETCH_NORMAL = 5;
    public const int DWRITE_INFORMATIONAL_STRING_WIN32_SUBFAMILY_NAMES = 12;
    public const int DWRITE_INFORMATIONAL_STRING_TYPOGRAPHIC_SUBFAMILY_NAMES = 14;
    public const int DWRITE_FONT_STYLE_NORMAL = 0;
    public const int DWRITE_FONT_STYLE_ITALIC = 2;
    public const int DWRITE_FONT_SIMULATIONS_BOLD = 1;
    public const int DWRITE_FONT_SIMULATIONS_OBLIQUE = 2;
    public const int DWRITE_WORD_WRAPPING_NO_WRAP = 1;
    public const int DWRITE_READING_DIRECTION_LEFT_TO_RIGHT = 0;
    public const int DWRITE_READING_DIRECTION_RIGHT_TO_LEFT = 1;
    public const int DWRITE_MEASURING_MODE_NATURAL = 0;
    public const int DWRITE_RENDERING_MODE_NATURAL_SYMMETRIC = 5;
    public const int DWRITE_GRID_FIT_MODE_DEFAULT = 0;
    public const int DWRITE_GRID_FIT_MODE_DISABLED = 1;
    public const int DWRITE_GRID_FIT_MODE_ENABLED = 2;
    public const int DWRITE_TEXT_ANTIALIAS_MODE_GRAYSCALE = 1;
    public const int DWRITE_TEXTURE_ALIASED_1x1 = 0;
    public const int DWRITE_OUTLINE_THRESHOLD_ANTIALIASED = 0;
    public const int DWRITE_INFORMATIONAL_STRING_FULL_NAME = 16;
    public const int DWRITE_INFORMATIONAL_STRING_POSTSCRIPT_NAME = 17;
    public const int DWRITE_GLYPH_IMAGE_FORMATS_TRUETYPE = 1;
    public const int DWRITE_GLYPH_IMAGE_FORMATS_CFF = 2;
    public const int DWRITE_GLYPH_IMAGE_FORMATS_COLR = 4;
    public const int DWRITE_GLYPH_IMAGE_FORMATS_SVG = 8;
    public const int DWRITE_GLYPH_IMAGE_FORMATS_PNG = 16;
    public const int DWRITE_GLYPH_IMAGE_FORMATS_JPEG = 32;
    public const int DWRITE_GLYPH_IMAGE_FORMATS_TIFF = 64;
    public const int DWRITE_GLYPH_IMAGE_FORMATS_PREMULTIPLIED_B8G8R8A8 = 128;
    public const int DWRITE_GLYPH_IMAGE_FORMATS_COLR_PAINT_TREE = 256;
    public const int DWRITE_PAINT_FEATURE_LEVEL_COLR_V1 = 2;
    public const int DWRITE_PAINT_ATTRIBUTES_USES_TEXT_COLOR = 2;
    public const int D2D1_FACTORY_TYPE_SINGLE_THREADED = 0;
    public const int D2D1_RENDER_TARGET_TYPE_SOFTWARE = 1;
    public const int DXGI_FORMAT_B8G8R8A8_UNORM = 87;
    public const int D2D1_ALPHA_MODE_PREMULTIPLIED = 1;
    public const int D2D1_ANTIALIAS_MODE_ALIASED = 1;
    public const int D2D1_TEXT_ANTIALIAS_MODE_GRAYSCALE = 2;
    public const int D2D1_COLOR_BITMAP_GLYPH_SNAP_OPTION_DEFAULT = 0;
    public const int SPI_GETNONCLIENTMETRICS = 41;
    public const int LOCALE_NAME_MAX_LENGTH = 85;
    public const int LF_FACESIZE = 32;
    public const int DWRITE_E_NOCOLOR = -2003283956;
    public const int E_NOINTERFACE = -2147467262;
    public const int E_FAIL = -2147467259;
}

/// <summary>Interface ids, named after their interfaces.</summary>
internal static class Iids
{
    public static readonly Guid IUnknown = new(0x00000000, 0x0000, 0x0000, 0xc0, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x46);
    public static readonly Guid IDWriteFactory4 = new(0x4b0b5bd3, 0x0797, 0x4549, 0x8a, 0xc5, 0xfe, 0x91, 0x5c, 0xc5, 0x38, 0x56);
    public static readonly Guid IDWriteFactory5 = new(0x958db99a, 0xbe2a, 0x4f09, 0xaf, 0x7d, 0x65, 0x18, 0x98, 0x03, 0xd1, 0xd3);
    public static readonly Guid IDWritePixelSnapping = new(0xeaf3a2da, 0xecf4, 0x4d24, 0xb6, 0x44, 0xb3, 0x4f, 0x68, 0x42, 0x02, 0x4b);
    public static readonly Guid IDWriteTextRenderer = new(0xef8a8135, 0x5cc6, 0x45fe, 0x88, 0x25, 0xc5, 0xa0, 0x72, 0x4e, 0xb8, 0x19);
    public static readonly Guid IDWriteFontFace2 = new(0xd8b768ff, 0x64bc, 0x4e66, 0x98, 0x2b, 0xec, 0x8e, 0x87, 0xf6, 0x93, 0xf7);
    public static readonly Guid IDWriteFontFace3 = new(0xd37d7598, 0x09be, 0x4222, 0xa2, 0x36, 0x20, 0x81, 0x34, 0x1c, 0xc1, 0xf2);
    public static readonly Guid IDWriteFontFace5 = new(0x98eff3a5, 0xb667, 0x479a, 0xb1, 0x45, 0xe2, 0xfa, 0x5b, 0x9f, 0xdc, 0x29);
    public static readonly Guid IDWriteTextFormat3 = new(0x6d3b5641, 0xe550, 0x430d, 0xa8, 0x5b, 0xb7, 0xbf, 0x48, 0xa9, 0x34, 0x27);
    public static readonly Guid IDWriteRenderingParams1 = new(0x94413cf4, 0xa6fc, 0x4248, 0x8b, 0x50, 0x66, 0x74, 0x34, 0x8f, 0xca, 0xd3);
    public static readonly Guid IDWriteFactory8 = new(0xee0a7fb5, 0xdef4, 0x4c23, 0xa4, 0x54, 0xc9, 0xc7, 0xdc, 0x87, 0x83, 0x98);
    public static readonly Guid ID2D1Factory1 = new(0xbb12d362, 0xdaee, 0x4b9a, 0xaa, 0x1d, 0x14, 0xba, 0x40, 0x1c, 0xfa, 0x1f);
    public static readonly Guid ID2D1DeviceContext4 = new(0x8c427831, 0x3d90, 0x4476, 0xb6, 0x47, 0xc4, 0xfa, 0xe3, 0x49, 0xe4, 0xdb);
    public static readonly Guid ID2D1DeviceContext7 = new(0xec891cf7, 0x9b69, 0x4851, 0x9d, 0xef, 0x4e, 0x09, 0x15, 0x77, 0x1e, 0x62);
    public static readonly Guid IDWriteFontFace7 = new(0x3945b85b, 0xbc95, 0x40f7, 0xb7, 0x2c, 0x8b, 0x73, 0xbf, 0xc7, 0xe1, 0x3b);
    public static readonly Guid ID2D1SimplifiedGeometrySink = new(0x2cd9069e, 0x12e2, 0x11dc, 0x9f, 0xed, 0x00, 0x11, 0x43, 0xa0, 0x55, 0xf9);
}

/// <summary><c>D2D1_POINT_2F</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct D2D1_POINT_2F
{
    public float X;
    public float Y;
}

/// <summary><c>D2D1_BEZIER_SEGMENT</c>: a cubic curve's two control points and its end, from the current point.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct D2D1_BEZIER_SEGMENT
{
    public D2D1_POINT_2F Point1;
    public D2D1_POINT_2F Point2;
    public D2D1_POINT_2F Point3;
}

/// <summary><c>DWRITE_GLYPH_OFFSET</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct DWRITE_GLYPH_OFFSET
{
    public float AdvanceOffset;
    public float AscenderOffset;
}

/// <summary><c>DWRITE_GLYPH_RUN</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct DWRITE_GLYPH_RUN
{
    public IDWriteFontFace* FontFace;
    public float FontEmSize;
    public uint GlyphCount;
    public ushort* GlyphIndices;
    public float* GlyphAdvances;
    public DWRITE_GLYPH_OFFSET* GlyphOffsets;
    public int IsSideways;
    public uint BidiLevel;
}

/// <summary><c>DWRITE_GLYPH_RUN_DESCRIPTION</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct DWRITE_GLYPH_RUN_DESCRIPTION
{
    public char* LocaleName;
    public char* String;
    public uint StringLength;
    public ushort* ClusterMap;
    public uint TextPosition;
}

/// <summary><c>DWRITE_FONT_METRICS</c>, in font design units.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct DWRITE_FONT_METRICS
{
    public ushort DesignUnitsPerEm;
    public ushort Ascent;
    public ushort Descent;
    public short LineGap;
    public ushort CapHeight;
    public ushort XHeight;
    public short UnderlinePosition;
    public ushort UnderlineThickness;
    public short StrikethroughPosition;
    public ushort StrikethroughThickness;
}

/// <summary><c>DWRITE_GLYPH_METRICS</c>, in font design units.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct DWRITE_GLYPH_METRICS
{
    public int LeftSideBearing;
    public uint AdvanceWidth;
    public int RightSideBearing;
    public int TopSideBearing;
    public uint AdvanceHeight;
    public int BottomSideBearing;
    public int VerticalOriginY;
}

/// <summary><c>DWRITE_MATRIX</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct DWRITE_MATRIX
{
    public float M11;
    public float M12;
    public float M21;
    public float M22;
    public float Dx;
    public float Dy;
}

/// <summary><c>DWRITE_TEXT_RANGE</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct DWRITE_TEXT_RANGE
{
    public uint StartPosition;
    public uint Length;
}

/// <summary><c>DWRITE_FONT_AXIS_VALUE</c>: an axis's tag, its first character in the lowest byte, and its value.</summary>
internal struct DWRITE_FONT_AXIS_VALUE
{
    public uint AxisTag;
    public float Value;
}

/// <summary><c>DWRITE_FONT_AXIS_RANGE</c>: an axis's tag and the values it takes.</summary>
internal struct DWRITE_FONT_AXIS_RANGE
{
    public uint AxisTag;
    public float MinValue;
    public float MaxValue;
}

/// <summary>
/// <c>DWRITE_FONT_FEATURE</c>: a feature's tag, its first character in the lowest byte
/// (<c>DWRITE_MAKE_OPENTYPE_TAG</c>), and its value.
/// </summary>
internal struct DWRITE_FONT_FEATURE
{
    public uint NameTag;
    public uint Parameter;
}

/// <summary><c>DWRITE_TEXT_METRICS</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct DWRITE_TEXT_METRICS
{
    public float Left;
    public float Top;
    public float Width;
    public float WidthIncludingTrailingWhitespace;
    public float Height;
    public float LayoutWidth;
    public float LayoutHeight;
    public uint MaxBidiReorderingDepth;
    public uint LineCount;
}

/// <summary><c>LOGFONTW</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct LOGFONTW
{
    public int Height;
    public int Width;
    public int Escapement;
    public int Orientation;
    public int Weight;
    public byte Italic;
    public byte Underline;
    public byte StrikeOut;
    public byte CharSet;
    public byte OutPrecision;
    public byte ClipPrecision;
    public byte Quality;
    public byte PitchAndFamily;
    public fixed char FaceName[DW.LF_FACESIZE];
}

/// <summary><c>NONCLIENTMETRICSW</c>, including <c>iPaddedBorderWidth</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct NONCLIENTMETRICSW
{
    public uint Size;
    public int BorderWidth;
    public int ScrollWidth;
    public int ScrollHeight;
    public int CaptionWidth;
    public int CaptionHeight;
    public LOGFONTW CaptionFont;
    public int SmallCaptionWidth;
    public int SmallCaptionHeight;
    public LOGFONTW SmallCaptionFont;
    public int MenuWidth;
    public int MenuHeight;
    public LOGFONTW MenuFont;
    public LOGFONTW StatusFont;
    public LOGFONTW MessageFont;
    public int PaddedBorderWidth;
}
