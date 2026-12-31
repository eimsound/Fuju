using Fuju.HarfRust;
using Fuju.Typography;

namespace Fuju.Linux.Typography;

/// <summary>
/// The Linux text system: the system's fonts through fontconfig, shaping with HarfRust, outlines from Skrifa and
/// rasterisation with the core's exact-area rasteriser.
/// </summary>
/// <remarks>
/// <para>
/// <b>Fonts.</b> <see cref="ResolveFont"/> asks fontconfig (<see cref="FontCatalog"/>) for the family, weight and slant;
/// a null or empty family, or one fontconfig does not have, selects the interface font: the desktop's
/// (<see cref="SetInterfaceFamily"/>, which the platform calls with GNOME's or KDE's setting) when fontconfig has it, else
/// fontconfig's <c>sans-serif</c>. A weight of zero or less means 400. Variable faces are set to the requested weight on their
/// <c>wght</c> axis (and to italic on <c>ital</c> or <c>slnt</c> when no italic face exists); a face whose weight or
/// slant falls short gets a synthetic bold (requested weight 600 or more, face 500 or less) or oblique, only then (see
/// <see cref="GlyphRendering"/>). Ids index a table owned by this instance; id 0 is the regular interface font the text
/// system started with, so <c>default(FontId)</c> is usable, and descriptions that end at the same face with the same
/// settings share an id. An id keeps its face for the instance's lifetime: a new interface font resolves to new ids, while
/// text laid out with the old ones still draws until the core lays it out again.
/// </para>
/// <para>
/// <b>Shaping.</b> <see cref="ShapeRun"/> itemises the run by script (<see cref="Fuju.Typography.Unicode.ScriptItemizer"/>), cuts each script
/// run into pieces of one face, choosing per cluster the run's font when it has every character and otherwise the first
/// face of fontconfig's fallback list that has them (with the script's language, so that Han text gets a Japanese face
/// in a paragraph with kana, and emoji presentation gets the colour emoji face), and shapes each piece with HarfRust in
/// the run's direction, with the whole paragraph as context, so that Arabic joins across a change of style. Pieces are
/// appended in visual order. Positions are exact in font units and scaled to logical pixels.
/// </para>
/// <para>
/// <b>Rasterisation.</b> <see cref="RasterizeGlyph"/> draws the glyph's outline (glyf, CFF, CFF2; variations applied)
/// through HarfRust's draw callbacks straight into an <see cref="Fuju.Typography.Rasterization.OutlineRasterizer"/>, at the requested subpixel origin,
/// and corrects the coverage (<see cref="GlyphRendering"/>). The subpixel convention is the contract's: pass
/// <c>X - floor(X)</c> and put the mask's left edge at <c>floor(X) + Left</c>; values outside [0, 1) are clamped.
/// </para>
/// <para>
/// <b>Colour glyphs</b> (COLR versions 0 and 1, CBDT and sbix bitmap strikes) are shaped, positioned and found by
/// fallback like any other; <see cref="RasterizeGlyph"/> returns <see cref="GlyphBitmap.ColorGlyph"/> for them and
/// <see cref="RasterizeColorGlyph"/> paints them (<see cref="ColorGlyphPainter"/>). Fedora ships its emoji as COLR
/// version 1, Ubuntu as CBDT bitmaps. A glyph that only an <c>SVG </c> table colours is drawn from its outline.
/// </para>
/// <para>
/// <b>Without fontconfig or fonts</b> the text system still works: every font is an empty face whose characters have
/// half an em of advance and no ink, so layout does not collapse, and nothing is drawn.
/// </para>
/// <para>
/// <b>Resources.</b> Faces (files mapped read-only), HarfRust fonts and buffers and fontconfig's fallback lists are kept
/// and released by <see cref="Dispose"/>. Once warm, calls allocate nothing apart from the coverage array the contract
/// requires and the caches' growth on first sight of a face, font or character.
/// </para>
/// <para>Not thread-safe: use one instance from the UI thread only.</para>
/// </remarks>
public sealed class LinuxTextSystem : ITextSystem, IDisposable
{
    private readonly HarfRustTextSystem _inner;

    /// <summary>Opens fontconfig and resolves the interface font.</summary>
    public LinuxTextSystem()
    {
        FontCatalog? catalog = FontCatalog.Open(out string? error);
        _inner = new HarfRustTextSystem(catalog, error);
    }

    /// <summary>Why the system's fonts are not available (no fontconfig), or null when they are.</summary>
    public string? UnavailableReason => _inner.UnavailableReason;

    /// <summary>
    /// Makes <paramref name="family"/> the interface font (what a description without a family, or with one fontconfig
    /// does not have, resolves to), or fontconfig's <c>sans-serif</c> again for null or a family fontconfig does not have.
    /// Returns whether that changed what such descriptions resolve to; ids already handed out keep their faces.
    /// </summary>
    internal bool SetInterfaceFamily(string? family) => _inner.SetInterfaceFamily(family);

    /// <inheritdoc/>
    /// <remarks>
    /// The file is copied into memory the text system owns until it is disposed, and each face is opened from it with
    /// HarfRust, as fontconfig's files are; fontconfig itself knows nothing of it. A family is matched by its names,
    /// then slant, then weight class, before fontconfig is asked; characters the font lacks fall back through
    /// fontconfig's lists for the family's name.
    /// </remarks>
    /// <exception cref="ArgumentException">The data is not a font HarfRust can open.</exception>
    public void AddFont(ReadOnlySpan<byte> data) => _inner.AddFont(data);

    /// <inheritdoc/>
    public FontId ResolveFont(in FontDescriptor descriptor) => _inner.ResolveFont(descriptor);

    /// <inheritdoc/>
    public bool HasFamily(string family) => _inner.HasFamily(family);

    /// <inheritdoc/>
    public bool AppendGlyphOutline(FontId font, ushort glyph, float size, PathBuilder path, in System.Numerics.Matrix3x2 transform) =>
        _inner.AppendGlyphOutline(font, glyph, size, path, transform);

    /// <inheritdoc/>
    /// <remarks>From the face's tables (see <see cref="FontFace"/>), scaled to the size.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The font is not from this text system, or the size is not positive and finite.</exception>
    public FontMetrics GetFontMetrics(FontId font, float size) => _inner.GetFontMetrics(font, size);

    /// <inheritdoc/>
    /// <exception cref="ArgumentOutOfRangeException">The run lies outside the text, the font is not from this text system, or the size is not positive and finite.</exception>
    public void ShapeRun(ReadOnlySpan<char> text, in ShapingRun run, GlyphBuffer output) => _inner.ShapeRun(text, run, output);

    /// <inheritdoc/>
    public GlyphCorrection GlyphCorrection => _inner.GlyphCorrection;

    /// <inheritdoc/>
    /// <exception cref="ArgumentOutOfRangeException">The font is not from this text system, or the size or scale is not positive and finite.</exception>
    public GlyphBitmap RasterizeGlyph(FontId font, ushort glyph, float size, float scale, float subpixelX, float subpixelY, int tone) =>
        _inner.RasterizeGlyph(font, glyph, size, scale, subpixelX, subpixelY, tone);

    /// <inheritdoc/>
    /// <remarks>
    /// Through HarfRust's paint callbacks into <see cref="ColorGlyphPainter"/>: COLR versions 0 and 1 and CBDT and sbix
    /// PNG strikes. Bitmap strikes are chosen for the device size and resampled to it.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The font is not from this text system, or the size or scale is not positive and finite.</exception>
    public ColorGlyphBitmap RasterizeColorGlyph(FontId font, ushort glyph, float size, float scale, float subpixelX, float subpixelY, Color foreground) =>
        _inner.RasterizeColorGlyph(font, glyph, size, scale, subpixelX, subpixelY, foreground);

    /// <summary>The face behind a font, for tests: its file, index and the settings the font applies.</summary>
    internal (string? Path, int Index, float Weight, bool SyntheticBold, bool SyntheticItalic, bool ColourFace) Describe(FontId font) =>
        _inner.Describe(font);

    /// <summary>The family fontconfig gave the face behind a font.</summary>
    internal string FamilyOf(FontId font) => _inner.FamilyOf(font);

    /// <summary>Releases every face, font, buffer and fallback list.</summary>
    public void Dispose() => _inner.Dispose();
}
