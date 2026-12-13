using System.Runtime.InteropServices;
using Fuju.Apple.Interop;

namespace Fuju.Apple.Typography.Interop;

/// <summary><c>CGPoint</c>: two <c>CGFloat</c> (double on 64-bit) coordinates.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct CGPoint
{
    public double X;
    public double Y;

    public CGPoint(double x, double y)
    {
        X = x;
        Y = y;
    }
}

/// <summary><c>CGSize</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct CGSize
{
    public double Width;
    public double Height;
}

/// <summary><c>CGRect</c>: an origin and a size, y up in Core Graphics coordinates.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct CGRect
{
    public CGPoint Origin;
    public CGSize Size;
}

/// <summary><c>CGAffineTransform</c>: <c>{ a, b, c, d, tx, ty }</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct CGAffineTransform
{
    public double A;
    public double B;
    public double C;
    public double D;
    public double Tx;
    public double Ty;

    public static CGAffineTransform Identity => new() { A = 1, D = 1 };
}

/// <summary><c>CGPathElement</c>: a <c>CGPathElementType</c> and its points (one, two for a quadratic curve, three for a cubic).</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct CGPathElement
{
    public int Type;
    public CGPoint* Points;
}

/// <summary>The Core Graphics functions used by the text system.</summary>
/// <remarks>
/// C <c>bool</c> parameters are declared as <see cref="byte"/> so that no marshalling code is generated.
/// Struct layouts and constants are the SDK headers'.
/// </remarks>
internal static unsafe partial class CoreGraphics
{
    /// <summary><c>kCGImageAlphaOnly</c>: one 8-bit alpha channel, no colour.</summary>
    public const uint kCGImageAlphaOnly = 7;

    [LibraryImport(Libraries.CoreGraphics)]
    public static partial void* CGBitmapContextCreate(void* data, nuint width, nuint height, nuint bitsPerComponent, nuint bytesPerRow, void* space, uint bitmapInfo);

    [LibraryImport(Libraries.CoreGraphics)]
    public static partial void CGContextRelease(void* context);

    /// <summary><c>CGPathElementType</c>: <c>kCGPathElementMoveToPoint</c>.</summary>
    public const int kCGPathElementMoveToPoint = 0;

    /// <summary><c>kCGPathElementAddLineToPoint</c>.</summary>
    public const int kCGPathElementAddLineToPoint = 1;

    /// <summary><c>kCGPathElementAddQuadCurveToPoint</c>.</summary>
    public const int kCGPathElementAddQuadCurveToPoint = 2;

    /// <summary><c>kCGPathElementAddCurveToPoint</c>.</summary>
    public const int kCGPathElementAddCurveToPoint = 3;

    /// <summary><c>kCGPathElementCloseSubpath</c>.</summary>
    public const int kCGPathElementCloseSubpath = 4;

    /// <summary>Calls a function for each element of a path, in order.</summary>
    [LibraryImport(Libraries.CoreGraphics)]
    public static partial void CGPathApply(void* path, void* info, delegate* unmanaged<void*, CGPathElement*, void> function);

    [LibraryImport(Libraries.CoreGraphics)]
    public static partial void CGPathRelease(void* path);

    [LibraryImport(Libraries.CoreGraphics)]
    public static partial void CGContextSetAllowsAntialiasing(void* context, byte allows);

    [LibraryImport(Libraries.CoreGraphics)]
    public static partial void CGContextSetShouldAntialias(void* context, byte should);

    [LibraryImport(Libraries.CoreGraphics)]
    public static partial void CGContextSetAllowsFontSmoothing(void* context, byte allows);

    [LibraryImport(Libraries.CoreGraphics)]
    public static partial void CGContextSetShouldSmoothFonts(void* context, byte should);

    [LibraryImport(Libraries.CoreGraphics)]
    public static partial void CGContextSetAllowsFontSubpixelPositioning(void* context, byte allows);

    [LibraryImport(Libraries.CoreGraphics)]
    public static partial void CGContextSetShouldSubpixelPositionFonts(void* context, byte should);

    [LibraryImport(Libraries.CoreGraphics)]
    public static partial void CGContextSetAllowsFontSubpixelQuantization(void* context, byte allows);

    [LibraryImport(Libraries.CoreGraphics)]
    public static partial void CGContextSetShouldSubpixelQuantizeFonts(void* context, byte should);

    [LibraryImport(Libraries.CoreGraphics)]
    public static partial void CGContextSetGrayFillColor(void* context, double gray, double alpha);

    [LibraryImport(Libraries.CoreGraphics)]
    public static partial void CGContextSaveGState(void* context);

    [LibraryImport(Libraries.CoreGraphics)]
    public static partial void CGContextRestoreGState(void* context);

    [LibraryImport(Libraries.CoreGraphics)]
    public static partial void CGContextScaleCTM(void* context, double sx, double sy);

    [LibraryImport(Libraries.CoreGraphics)]
    public static partial void CGContextSetTextMatrix(void* context, CGAffineTransform transform);

    [LibraryImport(Libraries.CoreGraphics)]
    public static partial void CGContextSetTextPosition(void* context, double x, double y);
}
