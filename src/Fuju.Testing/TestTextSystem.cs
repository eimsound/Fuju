using System.Numerics;
using Fuju.Typography.Unicode;
using Fuju.Typography;

namespace Fuju.Testing;

/// <summary>
/// A text system with fixed metrics and no fonts, the same on every machine: every UTF-16 code unit is one glyph
/// whose index is the code unit, advancing by half the font size (a font with id 3, "wide", advances by the whole
/// size); the ascent is 0.8 and the descent 0.2 of the size. A glyph rasterises to a fully covered box as wide as its
/// advance and as tall as the ascent, in device pixels; a space has no ink. A right-to-left run's glyphs are laid out
/// from its end, so that the visual order is reversed, as a real shaper does.
/// </summary>
/// <remarks>
/// <para>
/// With <see cref="ColorGlyphs"/>, emoji become colour glyphs, as an emoji font makes them: see that property.
/// </para>
/// <para>
/// Every family name, the generic ones included, resolves to the same faces, and OpenType features and variable axes
/// change no glyph or advance: a test sees what reached the text system in <see cref="Runs"/> (each run's
/// <see cref="ShapingRun.Features"/>) and <see cref="Descriptors"/> (each description's
/// <see cref="FontDescriptor.Variations"/> and <see cref="FontDescriptor.OpticalSizing"/>). Letter spacing is the core's
/// and shows in the layout's widths.
/// </para>
/// </remarks>
/// <remarks>
/// Layout and captured images that use it do not depend on the fonts of the machine, so reference images made
/// on one system compare equal on every other. To see real text, pass the platform's text system
/// (<see cref="TestOptions.TextSystem"/>) and keep such references per system.
/// </remarks>
public sealed class TestTextSystem : ITextSystem
{
    /// <summary>The advance of every glyph of a regular font, as a fraction of the font size.</summary>
    public const float AdvanceRatio = 0.5f;

    /// <summary>The ascent, as a fraction of the font size.</summary>
    public const float AscentRatio = 0.8f;

    /// <summary>The descent, as a fraction of the font size.</summary>
    public const float DescentRatio = 0.2f;

    /// <summary>The capital height, as a fraction of the font size.</summary>
    public const float CapHeightRatio = 0.7f;

    /// <summary>The x-height, as a fraction of the font size.</summary>
    public const float XHeightRatio = 0.54f;

    /// <summary>The number of runs shaped.</summary>
    public int ShapeCalls { get; private set; }

    /// <summary>The number of glyphs rasterised.</summary>
    public int RasterizeCalls { get; private set; }

    /// <summary>Overrides the rasterised glyph size, in device pixels, when set.</summary>
    public (int Width, int Height)? GlyphSizeOverride { get; set; }

    /// <summary>The runs shaped, in order, when set to a list.</summary>
    public List<ShapingRun>? Runs { get; set; }

    /// <summary>The descriptions resolved, in order, when set to a list.</summary>
    public List<FontDescriptor>? Descriptors { get; set; }

    /// <summary>The face of colour glyphs, when <see cref="ColorGlyphs"/> is set.</summary>
    public static FontId ColorFont => new(5);

    /// <summary>
    /// Whether emoji are colour glyphs (default false). When set, an emoji sequence (a pictograph in emoji presentation,
    /// with its variation selector, skin tone modifiers, tags and zero-width-joined pictographs; a pair of regional
    /// indicators; a keycap) is one glyph of <see cref="ColorFont"/>, as wide as the font size, whose index is a hash of
    /// the sequence. It rasterises as a colour glyph (<see cref="GlyphBitmap.ColorGlyph"/>): a box as wide as the font
    /// size and as tall as the ascent, its top half and bottom half in two colours chosen by the glyph index, its edge
    /// pixels half transparent; a keycap's centre is in the foreground colour (<see cref="ColorGlyphBitmap.UsesForeground"/>).
    /// A pictograph followed by U+FE0E, or one whose default presentation is text with nothing after it, stays text.
    /// </summary>
    public bool ColorGlyphs { get; set; }

    /// <summary>
    /// Whether glyphs have outlines (<see cref="AppendGlyphOutline"/>); false for a text system that cannot give them,
    /// under which text drawn through a turn falls back to the glyph atlas. True by default.
    /// </summary>
    public bool Outlines { get; set; } = true;

    /// <summary>The number of colour glyphs rasterised.</summary>
    public int RasterizeColorCalls { get; private set; }

    /// <summary>The faces of the fonts the application loaded (<see cref="Fuju.Theming.FontFamily.FromBytes"/>), in order.</summary>
    /// <remarks>They are recorded only: every family resolves to the same box face, loaded or not.</remarks>
    public List<FontFaceInfo> AddedFaces { get; } = [];

    /// <inheritdoc/>
    public void AddFont(ReadOnlySpan<byte> data) => AddedFaces.AddRange(FontFaceInfo.Read(data));

    /// <inheritdoc/>
    /// <remarks>Weights of 600 and more resolve to font 2, italic to font 4, everything else to font 1.</remarks>
    public FontId ResolveFont(in FontDescriptor descriptor)
    {
        Descriptors?.Add(descriptor);
        return new(descriptor.Weight >= 600 ? 2 : descriptor.Italic ? 4 : 1);
    }

    /// <inheritdoc/>
    public FontMetrics GetFontMetrics(FontId font, float size) =>
        new(size * AscentRatio, size * DescentRatio, 0, size * 0.1f, size / 14, size * 0.3f, size / 14)
        {
            CapHeight = size * CapHeightRatio,
            XHeight = size * XHeightRatio,
        };

    /// <summary>The advance of every glyph of a font at a size.</summary>
    public static float Advance(FontId font, float size) => font.Value == 3 ? size : size * AdvanceRatio;

    /// <inheritdoc/>
    public void ShapeRun(ReadOnlySpan<char> text, in ShapingRun run, GlyphBuffer output)
    {
        ArgumentNullException.ThrowIfNull(output);
        ShapeCalls++;
        Runs?.Add(run);
        float advance = Advance(run.Font, run.Size);
        output.Reserve(run.Length);
        if (ColorGlyphs && ShapeWithColorGlyphs(text, run, output, advance))
            return;
        for (int k = 0; k < run.Length; k++)
        {
            int logical = run.IsRightToLeft ? run.Start + run.Length - 1 - k : run.Start + k;
            output.Add(new ShapedGlyph { Font = run.Font, Glyph = text[logical], X = k * advance, Y = 0, Cluster = logical });
        }

        output.EndRun(run.Length * advance);
    }

    /// <summary>Shapes a line left to right in one font, for tests that want a whole line.</summary>
    public ShapedLine ShapeLine(ReadOnlySpan<char> text, FontId font, float size)
    {
        var glyphs = new ShapedGlyph[text.Length];
        float advance = Advance(font, size);
        for (int i = 0; i < text.Length; i++)
            glyphs[i] = new ShapedGlyph { Font = font, Glyph = text[i], X = i * advance, Y = 0, Cluster = i };
        return new ShapedLine(glyphs, text.Length * advance, size * AscentRatio, size * DescentRatio);
    }

    /// <inheritdoc/>
    public GlyphBitmap RasterizeGlyph(FontId font, ushort glyph, float size, float scale, float subpixelX, float subpixelY, int tone)
    {
        RasterizeCalls++;
        if (font == ColorFont)
            return GlyphBitmap.ColorGlyph;
        if (glyph == ' ')
            return new GlyphBitmap(0, 0, 0, 0, []);

        (int width, int height) = GlyphSizeOverride
            ?? ((int)MathF.Ceiling(Advance(font, size) * scale), (int)MathF.Ceiling(size * AscentRatio * scale));
        var coverage = new byte[width * height];
        coverage.AsSpan().Fill(255);
        return new GlyphBitmap(width, height, 0, -height, coverage);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The outline is the box <see cref="RasterizeGlyph"/> fills, as wide as the advance and as tall as the ascent, one
    /// contour drawn clockwise on screen; a space has none, and a colour glyph no outline.
    /// </remarks>
    public bool AppendGlyphOutline(FontId font, ushort glyph, float size, PathBuilder path, in Matrix3x2 transform)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (font == ColorFont || !Outlines)
            return false;
        if (glyph == ' ')
            return true;
        float width = Advance(font, size), ascent = size * AscentRatio;
        Vector2 a = Vector2.Transform(new Vector2(0, -ascent), transform);
        Vector2 b = Vector2.Transform(new Vector2(width, -ascent), transform);
        Vector2 c = Vector2.Transform(new Vector2(width, 0), transform);
        Vector2 d = Vector2.Transform(new Vector2(0, 0), transform);
        path.MoveTo(a.X, a.Y).LineTo(b.X, b.Y).LineTo(c.X, c.Y).LineTo(d.X, d.Y).Close();
        return true;
    }

    /// <inheritdoc/>
    /// <remarks>See <see cref="ColorGlyphs"/> for what a colour glyph looks like.</remarks>
    public ColorGlyphBitmap RasterizeColorGlyph(FontId font, ushort glyph, float size, float scale, float subpixelX, float subpixelY, Color foreground)
    {
        if (font != ColorFont)
            return default;
        RasterizeColorCalls++;
        int width = (int)MathF.Ceiling(size * scale);
        int height = (int)MathF.Ceiling(size * AscentRatio * scale);
        bool keycap = (glyph & 1) != 0;
        Color top = Palette[glyph % Palette.Length];
        Color bottom = Palette[(glyph / Palette.Length + 1 + glyph % Palette.Length) % Palette.Length];
        byte[] pixels = new byte[width * height * 4];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                Color c = y < height / 2 ? top : bottom;
                if (keycap && x >= width / 4 && x < width - width / 4 && y >= height / 4 && y < height - height / 4)
                    c = foreground;
                float a = x == 0 || y == 0 || x == width - 1 || y == height - 1 ? 0.5f : 1;
                int i = ((y * width) + x) * 4;
                pixels[i] = (byte)MathF.Round(c.R * a * 255);
                pixels[i + 1] = (byte)MathF.Round(c.G * a * 255);
                pixels[i + 2] = (byte)MathF.Round(c.B * a * 255);
                pixels[i + 3] = (byte)MathF.Round(a * 255);
            }
        }

        return new ColorGlyphBitmap(width, height, 0, -height, pixels, keycap);
    }

    // Ours: the test font's colour glyphs, distinct colours for tests to tell apart, not a design value.
    private static readonly Color[] Palette =
    [
        new(1, 0, 0, 1), new(0, 0.6f, 0, 1), new(0, 0, 1, 1), new(1, 0.8f, 0, 1), new(0.6f, 0, 0.8f, 1), new(0, 0.7f, 0.8f, 1),
    ];

    private readonly List<(int Start, int Length, ushort Glyph, bool Color)> _clusters = [];

    /// <summary>Shapes a run whose emoji sequences become colour glyphs. Returns false, having added nothing, if it has none.</summary>
    private bool ShapeWithColorGlyphs(ReadOnlySpan<char> text, in ShapingRun run, GlyphBuffer output, float advance)
    {
        _clusters.Clear();
        bool any = false;
        int end = run.Start + run.Length;
        for (int i = run.Start; i < end;)
        {
            int length = EmojiSequenceLength(text[..end], i, out ushort glyph);
            if (length > 0)
            {
                _clusters.Add((i, length, glyph, true));
                any = true;
                i += length;
            }
            else
            {
                _clusters.Add((i, 1, text[i], false));
                i++;
            }
        }

        if (!any)
            return false;
        float x = 0;
        for (int k = 0; k < _clusters.Count; k++)
        {
            (int start, _, ushort glyph, bool color) = _clusters[run.IsRightToLeft ? _clusters.Count - 1 - k : k];
            FontId font = color ? ColorFont : run.Font;
            output.Add(new ShapedGlyph { Font = font, Glyph = glyph, X = x, Y = 0, Cluster = start });
            x += color ? run.Size : advance;
        }

        output.EndRun(x);
        return true;
    }

    /// <summary>The length of the emoji sequence that starts at <paramref name="i"/>, or zero for none; and its glyph.</summary>
    private static int EmojiSequenceLength(ReadOnlySpan<char> text, int i, out ushort glyph)
    {
        glyph = 0;
        int cp = CodePoint(text, i, out int n);
        int j = i + n;
        bool regional = cp is >= 0x1F1E6 and <= 0x1F1FF;
        bool keycapBase = cp is >= '0' and <= '9' or '#' or '*';
        if (!regional && !keycapBase && !UnicodeProperties.IsExtendedPictographic(cp))
            return 0;

        bool emoji = UnicodeProperties.IsEmojiPresentation(cp);
        bool keycap = false;
        if (regional)
        {
            if (j < text.Length && CodePoint(text, j, out int m) is >= 0x1F1E6 and <= 0x1F1FF)
            {
                j += m;
                emoji = true;
            }
            else
            {
                return 0;
            }
        }

        while (j < text.Length)
        {
            int next = CodePoint(text, j, out int m);
            if (next == 0xFE0E)
                return 0; // Text presentation.
            if (next == 0xFE0F || UnicodeProperties.IsEmojiModifier(next) || next is >= 0xE0020 and <= 0xE007F)
            {
                emoji = true;
                j += m;
            }
            else if (next == 0x20E3)
            {
                keycap = emoji = true;
                j += m;
            }
            else if (next == 0x200D && j + 1 < text.Length && UnicodeProperties.IsExtendedPictographic(CodePoint(text, j + 1, out int p)))
            {
                emoji = true;
                j += 1 + p;
            }
            else
            {
                break;
            }
        }

        if (!emoji || keycapBase && !keycap)
            return 0;

        // FNV-1a over the code units, odd for a keycap and even otherwise, never zero.
        uint hash = 2166136261;
        foreach (char c in text[i..j])
            hash = (hash ^ c) * 16777619;
        int h = (int)((hash ^ (hash >> 16)) & 0xFFFE) | (keycap ? 1 : 0);
        glyph = (ushort)(h == 0 ? 2 : h);
        return j - i;
    }

    private static int CodePoint(ReadOnlySpan<char> text, int i, out int length)
    {
        if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
        {
            length = 2;
            return char.ConvertToUtf32(text[i], text[i + 1]);
        }

        length = 1;
        return text[i];
    }
}
