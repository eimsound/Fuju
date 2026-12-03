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
    public void CompositingMatchesW3CFormulasAcrossAll28Modes()
    {
        // Premultiplied inputs: s = 0.6*(0.8, 0.2, 0.4), d = 0.5*(0.2, 0.7, 0.3)
        float sa = 0.6f, da = 0.5f;
        float sr = 0.8f, sg = 0.2f, sb = 0.4f;
        float dr = 0.2f, dg = 0.7f, db = 0.3f;
        ColorF s = new(sr * sa, sg * sa, sb * sa, sa);
        ColorF d = new(dr * da, dg * da, db * da, da);

        // 0..11 Porter-Duff modes
        AssertColorClose(new ColorF(0, 0, 0, 0), Compositing.Composite(0, s, d), "Clear");
        AssertColorClose(s, Compositing.Composite(1, s, d), "Src");
        AssertColorClose(d, Compositing.Composite(2, s, d), "Dst");
        AssertColorClose(new ColorF(s.R + d.R * (1 - sa), s.G + d.G * (1 - sa), s.B + d.B * (1 - sa), sa + da * (1 - sa)), Compositing.Composite(3, s, d), "SrcOver");
        AssertColorClose(new ColorF(s.R * (1 - da) + d.R, s.G * (1 - da) + d.G, s.B * (1 - da) + d.B, sa * (1 - da) + da), Compositing.Composite(4, s, d), "DstOver");
        AssertColorClose(new ColorF(s.R * da, s.G * da, s.B * da, sa * da), Compositing.Composite(5, s, d), "SrcIn");
        AssertColorClose(new ColorF(d.R * sa, d.G * sa, d.B * sa, sa * da), Compositing.Composite(6, s, d), "DstIn");
        AssertColorClose(new ColorF(s.R * (1 - da), s.G * (1 - da), s.B * (1 - da), sa * (1 - da)), Compositing.Composite(7, s, d), "SrcOut");
        AssertColorClose(new ColorF(d.R * (1 - sa), d.G * (1 - sa), d.B * (1 - sa), da * (1 - sa)), Compositing.Composite(8, s, d), "DstOut");
        AssertColorClose(new ColorF(s.R * da + d.R * (1 - sa), s.G * da + d.G * (1 - sa), s.B * da + d.B * (1 - sa), sa * da + da * (1 - sa)), Compositing.Composite(9, s, d), "SrcAtop");
        AssertColorClose(new ColorF(s.R * (1 - da) + d.R * sa, s.G * (1 - da) + d.G * sa, s.B * (1 - da) + d.B * sa, sa * (1 - da) + da * sa), Compositing.Composite(10, s, d), "DstAtop");
        AssertColorClose(new ColorF(s.R * (1 - da) + d.R * (1 - sa), s.G * (1 - da) + d.G * (1 - sa), s.B * (1 - da) + d.B * (1 - sa), sa * (1 - da) + da * (1 - sa)), Compositing.Composite(11, s, d), "Xor");

        // 12 Plus (clamped lighter)
        AssertColorClose(new ColorF(MathF.Min(1, s.R + d.R), MathF.Min(1, s.G + d.G), MathF.Min(1, s.B + d.B), MathF.Min(1, sa + da)), Compositing.Composite(12, s, d), "Plus");

        // 13..23 separable blend modes checked against W3C Cr = (1-da)*cs_p + (1-sa)*cd_p + sa*da*B(cb, cs)
        static float SoftLightRef(float cs, float cb)
        {
            if (cs <= 0.5f)
                return cb - (1 - 2 * cs) * cb * (1 - cb);
            float dd = cb <= 0.25f ? ((16 * cb - 12) * cb + 4) * cb : MathF.Sqrt(cb);
            return cb + (2 * cs - 1) * (dd - cb);
        }
        static float HardLightRef(float cs, float cb) => cs <= 0.5f ? cb * (2 * cs) : cb + (2 * cs - 1) - cb * (2 * cs - 1);

        for (uint mode = 13; mode <= 23; mode++)
        {
            float B(float cb, float cs) => mode switch
            {
                13 => cb + cs - cb * cs,
                14 => HardLightRef(cb, cs),
                15 => MathF.Min(cs, cb),
                16 => MathF.Max(cs, cb),
                17 => cb == 0 ? 0 : cs >= 1 ? 1 : MathF.Min(1, cb / (1 - cs)),
                18 => cb >= 1 ? 1 : cs <= 0 ? 0 : 1 - MathF.Min(1, (1 - cb) / cs),
                19 => HardLightRef(cs, cb),
                20 => SoftLightRef(cs, cb),
                21 => MathF.Abs(cb - cs),
                22 => cb + cs - 2 * cb * cs,
                23 => cs * cb,
                _ => throw new InvalidOperationException(),
            };

            float ra = sa + da - sa * da;
            float cr = (1 - da) * s.R + (1 - sa) * d.R + sa * da * B(dr, sr);
            float cg = (1 - da) * s.G + (1 - sa) * d.G + sa * da * B(dg, sg);
            float cb = (1 - da) * s.B + (1 - sa) * d.B + sa * da * B(db, sb);
            AssertColorClose(new ColorF(cr, cg, cb, ra), Compositing.Composite(mode, s, d), $"mode {mode}");
        }

        // 24..27 non-separable HSL modes + SoftLight cb<=0.25 branch
        ColorF softLow = Compositing.Composite(20, new ColorF(0.8f, 0.8f, 0.8f, 1), new ColorF(0.1f, 0.1f, 0.1f, 1));
        Assert.IsGreaterThan(0.1f, softLow.R);
        Assert.IsLessThan(0.25f, softLow.R);

        // With opaque source and destination inside the unclipped gamut, HSL modes match W3C luminance/saturation invariants.
        ColorF sOpaque = new(0.6f, 0.4f, 0.3f, 1f);
        ColorF dOpaque = new(0.4f, 0.5f, 0.45f, 1f);
        float Lum(ColorF c) => 0.3f * c.R + 0.59f * c.G + 0.11f * c.B;
        float Sat(ColorF c) => MathF.Max(c.R, MathF.Max(c.G, c.B)) - MathF.Min(c.R, MathF.Min(c.G, c.B));

        ColorF hue = Compositing.Composite(24, sOpaque, dOpaque);
        ColorF sat = Compositing.Composite(25, sOpaque, dOpaque);
        ColorF col = Compositing.Composite(26, sOpaque, dOpaque);
        ColorF lum = Compositing.Composite(27, sOpaque, dOpaque);
        Assert.AreEqual(Lum(dOpaque), Lum(hue), 0.02f, "Hue keeps destination luminosity");
        Assert.AreEqual(Sat(dOpaque), Sat(hue), 0.02f, "Hue keeps destination saturation");
        Assert.AreEqual(Lum(dOpaque), Lum(sat), 0.02f, "Saturation keeps destination luminosity");
        Assert.AreEqual(Sat(sOpaque), Sat(sat), 0.02f, "Saturation takes source saturation");
        Assert.AreEqual(Lum(dOpaque), Lum(col), 0.02f, "Color keeps destination luminosity");
        Assert.AreEqual(Lum(sOpaque), Lum(lum), 0.02f, "Luminosity takes source luminosity");
        Assert.AreEqual(1f, hue.A, 1e-5f);
        Assert.AreEqual(1f, lum.A, 1e-5f);

        // Out-of-gamut saturation preserves destination luminosity while clamping channels cleanly into [0, 1].
        ColorF satClipped = Compositing.Composite(25, new ColorF(0.95f, 0.05f, 0.05f, 1f), new ColorF(0.1f, 0.15f, 0.12f, 1f));
        Assert.IsTrue(satClipped.R is >= 0f and <= 1f && satClipped.G is >= 0f and <= 1f && satClipped.B is >= 0f and <= 1f);
        Assert.AreEqual(Lum(new ColorF(0.1f, 0.15f, 0.12f, 1f)), Lum(satClipped), 0.02f);

        // Zero-alpha source/dest stays finite (no NaN/Inf from unpremultiply divide by zero).
        for (uint mode = 0; mode <= 27; mode++)
        {
            ColorF r = Compositing.Composite(mode, default, d);
            Assert.IsTrue(float.IsFinite(r.R) && float.IsFinite(r.G) && float.IsFinite(r.B) && float.IsFinite(r.A), $"mode {mode} finite");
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

    private static void AssertColorClose(in ColorF expected, in ColorF actual, string label)
    {
        Assert.AreEqual(expected.R, actual.R, 1e-4f, label + " R");
        Assert.AreEqual(expected.G, actual.G, 1e-4f, label + " G");
        Assert.AreEqual(expected.B, actual.B, 1e-4f, label + " B");
        Assert.AreEqual(expected.A, actual.A, 1e-4f, label + " A");
    }
}
