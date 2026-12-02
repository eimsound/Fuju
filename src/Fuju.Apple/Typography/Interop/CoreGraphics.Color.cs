using System.Runtime.InteropServices;
using Fuju.Apple.Interop;

namespace Fuju.Apple.Typography.Interop;

/// <summary>The Core Graphics functions that only colour glyphs use.</summary>
internal static unsafe partial class CoreGraphics
{
    /// <summary><c>kCGImageAlphaPremultipliedLast</c>: red, green, blue, then alpha, premultiplied.</summary>
    public const uint kCGImageAlphaPremultipliedLast = 1;

    /// <summary><c>kCGBitmapByteOrder32Big</c>: the components in memory in the order named (R, G, B, A).</summary>
    public const uint kCGBitmapByteOrder32Big = 4 << 12;

    [LibraryImport(Libraries.CoreGraphics)]
    public static partial void* CGColorSpaceCreateWithName(void* name);

    [LibraryImport(Libraries.CoreGraphics)]
    public static partial void CGColorSpaceRelease(void* space);

    [LibraryImport(Libraries.CoreGraphics)]
    public static partial void CGContextSetRGBFillColor(void* context, double red, double green, double blue, double alpha);
}
