using System.Runtime.InteropServices;
using Fuju.Apple.Interop;
using Fuju.Apple.Typography;
using Fuju.Apple.Typography.Interop;
using CGPoint = Fuju.Apple.Typography.Interop.CGPoint;
using Fuju.Typography;

namespace Fuju.Apple.Tests.Typography;

/// <summary>The mask of a colour's tone is the coverage Core Graphics gives a glyph it draws in that colour itself.</summary>
[TestClass]
public sealed unsafe partial class GlyphToneTests
{
    private const int Side = 40;
    private const uint PremultipliedLast = 1; // kCGImageAlphaPremultipliedLast

    [LibraryImport(Libraries.CoreGraphics)]
    private static partial void* CGColorSpaceCreateWithName(void* name);

    [LibraryImport(Libraries.CoreGraphics)]
    private static partial void CGColorSpaceRelease(void* space);

    [LibraryImport(Libraries.CoreGraphics)]
    private static partial void CGContextSetFillColorSpace(void* context, void* space);

    [LibraryImport(Libraries.CoreGraphics)]
    private static partial void CGContextSetFillColor(void* context, double* components);

    [TestMethod]
    public void AColoursMaskIsTheCoverageCoreGraphicsDrawsItWith()
    {
        const float Size = 14;
        using var text = new CoreTextSystem();
        FontId font = text.ResolveFont(new FontDescriptor());
        var shaped = new GlyphBuffer();
        text.ShapeRun("g", new ShapingRun(0, 1, font, Size, 0), shaped);
        ShapedGlyph glyph = shaped.Glyphs[0];
        using var fonts = new FontTable();
        void* sized = fonts.GetSized(fonts.Resolve(new FontDescriptor()), Size).Font;

        // Both sides of every tone's edge in gray, and colours whose channels weigh differently.
        byte[] grays = [0, 99, 100, 164, 165, 207, 208, 240, 241, 255];
        List<Color> colors = [.. grays.Select(g => Color.Rgb(g, g, g))];
        colors.AddRange([Color.Rgb(255, 0, 0), Color.Rgb(0, 255, 0), Color.Rgb(0, 0, 255), Color.Rgb(0, 120, 212), Color.Rgb(255, 220, 0)]);
        foreach (Color color in colors)
        {
            GlyphBitmap mask = text.RasterizeGlyph(font, glyph.Glyph, Size, 1, 0, 0.5f, text.GetGlyphTone(color));
            byte[] drawn = Draw(sized, glyph.Glyph, color);
            for (int y = 0; y < mask.Height; y++)
            {
                for (int x = 0; x < mask.Width; x++)
                {
                    int alpha = drawn[((Side / 2 + mask.Top + y) * Side + Side / 2 + mask.Left + x) * 4 + 3];
                    Assert.AreEqual(alpha, mask.Coverage[y * mask.Width + x], 1, $"({color.R}, {color.G}, {color.B}) at {x}, {y}");
                }
            }
        }
    }

    /// <summary>The glyph drawn in a colour into a transparent sRGB bitmap, its origin in the middle, half a pixel down: on a whole pixel Core Text would fit its outline (<see cref="GlyphFittingTests"/>).</summary>
    private static byte[] Draw(void* font, ushort glyph, Color color)
    {
        nint library = NativeLibrary.Load(Libraries.CoreGraphics);
        void* space = CGColorSpaceCreateWithName(*(void**)NativeLibrary.GetExport(library, "kCGColorSpaceSRGB"));
        byte[] pixels = new byte[Side * Side * 4];
        fixed (byte* data = pixels)
        {
            void* context = CoreGraphics.CGBitmapContextCreate(data, Side, Side, 8, Side * 4, space, PremultipliedLast);
            GlyphRendering.Configure(context);
            CGContextSetFillColorSpace(context, space);
            double* components = stackalloc double[4] { color.R, color.G, color.B, 1 };
            CGContextSetFillColor(context, components);
            var origin = new CGPoint(Side / 2, (Side / 2) - 0.5);
            CoreText.CTFontDrawGlyphs(font, &glyph, &origin, 1, context);
            CoreGraphics.CGContextRelease(context);
        }

        CGColorSpaceRelease(space);
        return pixels;
    }
}
