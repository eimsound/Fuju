using Fuju.HarfRust;
using Fuju.Typography;

namespace Fuju.Linux.Tests.Typography;

/// <summary>
/// W3C Compositing and Blending math (<see cref="Compositing"/>) plus COLRv1 <see cref="ColorGlyphPainter"/>
/// foreground inheritance, gradient extend modes (pad/repeat/reflect), nested clips, and cyclic glyph guards.
/// </summary>
[TestClass]
public sealed class ColorGlyphCompositingTests
{
    private static string ColorFontPath
    {
        get
        {
            string temp = Path.Combine(Path.GetTempPath(), "fuju-color-comp-font-" + Environment.ProcessId);
            Directory.CreateDirectory(temp);
            string target = Path.Combine(temp, "test_glyphs-glyf_colr_1.ttf");
            if (!File.Exists(target))
            {
                using Stream stream = typeof(ColorGlyphCompositingTests).Assembly.GetManifestResourceStream("ColorFonts.test_glyphs-glyf_colr_1.ttf")!;
                using FileStream file = File.Create(target);
                stream.CopyTo(file);
            }
            return target;
        }
    }

    [TestMethod]
    public void PainterAppliesForegroundExtendModesNestedClipsAndCyclicGuard()
    {
        string path = ColorFontPath;
        string[] names = GlyphNames(path);
        using FontFace face = FontFace.Open(path, 0)!;
        using var painter = new ColorGlyphPainter();

        // Foreground colour glyphs report UsesForeground=true and change pixel output when foreground changes.
        int fgGlyph = FindGlyph(names, "foreground_color");
        ColorGlyphBitmap red = painter.Paint(face.DefaultFont, face, (ushort)fgGlyph, 64, 0, new Color(1, 0, 0, 1));
        ColorGlyphBitmap blue = painter.Paint(face.DefaultFont, face, (ushort)fgGlyph, 64, 0, new Color(0, 0, 1, 1));
        Assert.IsTrue(red.UsesForeground);
        Assert.IsTrue(blue.UsesForeground);
        Assert.IsFalse(red.Pixels.AsSpan().SequenceEqual(blue.Pixels));

        // Linear gradient extend modes: Pad, Repeat, Reflect produce distinct pixel patterns on the test font.
        int padGlyph = FindGlyph(names, "extend_mode_pad");
        int repeatGlyph = FindGlyph(names, "extend_mode_repeat");
        int reflectGlyph = FindGlyph(names, "extend_mode_reflect");
        ColorGlyphBitmap pad = painter.Paint(face.DefaultFont, face, (ushort)padGlyph, 64, 0, new Color(0, 0, 0, 1));
        ColorGlyphBitmap repeat = painter.Paint(face.DefaultFont, face, (ushort)repeatGlyph, 64, 0, new Color(0, 0, 0, 1));
        ColorGlyphBitmap reflect = painter.Paint(face.DefaultFont, face, (ushort)reflectGlyph, 64, 0, new Color(0, 0, 0, 1));
        Assert.IsFalse(pad.Pixels.AsSpan().SequenceEqual(repeat.Pixels), "pad vs repeat differ");
        Assert.IsFalse(repeat.Pixels.AsSpan().SequenceEqual(reflect.Pixels), "repeat vs reflect differ");

        // Nested clips produce non-empty intersection and cyclic glyph refs terminate cleanly with empty bitmap.
        int clipGlyph = FindGlyph(names, "clip");
        ColorGlyphBitmap clipped = painter.Paint(face.DefaultFont, face, (ushort)clipGlyph, 64, 0, new Color(0, 0, 0, 1));
        Assert.IsGreaterThan(0, clipped.Width);

        int cycleGlyph = FindGlyph(names, "cycle");
        ColorGlyphBitmap cycle = painter.Paint(face.DefaultFont, face, (ushort)cycleGlyph, 64, 0, new Color(0, 0, 0, 1));
        Assert.AreEqual(0, cycle.Width);
        Assert.IsNull(cycle.Pixels);
    }

    private static int FindGlyph(string[] names, string substring)
    {
        for (int i = 1; i < names.Length; i++)
        {
            if (names[i].Contains(substring, StringComparison.Ordinal))
                return i;
        }
        Assert.Fail($"Test glyph matching '{substring}' not found in test_glyphs-glyf_colr_1.ttf");
        return 0;
    }

    private static string[] GlyphNames(string path)
    {
        byte[] font = File.ReadAllBytes(path);
        static int U16(byte[] b, int at) => (b[at] << 8) | b[at + 1];
        static int U32(byte[] b, int at) => (b[at] << 24) | (b[at + 1] << 16) | (b[at + 2] << 8) | b[at + 3];
        int tables = U16(font, 4), post = -1;
        for (int i = 0; i < tables; i++)
        {
            if (font[12 + (16 * i)] == 'p' && font[13 + (16 * i)] == 'o' && font[14 + (16 * i)] == 's' && font[15 + (16 * i)] == 't')
                post = U32(font, 12 + (16 * i) + 8);
        }
        int count = U16(font, post + 32);
        var custom = new List<string>();
        int at = post + 34 + (2 * count);
        while (at < font.Length && custom.Count < count)
        {
            int length = font[at];
            custom.Add(System.Text.Encoding.ASCII.GetString(font, at + 1, length));
            at += 1 + length;
        }
        string[] names = new string[count];
        for (int g = 0; g < count; g++)
        {
            int index = U16(font, post + 34 + (2 * g));
            names[g] = index < 258 ? "standard" + index : index - 258 < custom.Count ? custom[index - 258] : "?";
        }
        return names;
    }
}
