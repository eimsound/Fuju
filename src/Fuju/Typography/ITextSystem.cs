using System.Numerics;
using Fuju.Graphics;
namespace Fuju.Typography;

/// <summary>Identifies a font face known to a text system.</summary>
public readonly struct FontId : IEquatable<FontId>
{
    /// <summary>Wraps a text system's face number.</summary>
    /// <param name="Value">The text system's number for the face.</param>
    public FontId(int Value) => this.Value = Value;

    /// <summary>The text system's number for the face.</summary>
    public int Value { get; init; }

    /// <inheritdoc/>
    public bool Equals(FontId other) => Value == other.Value;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is FontId other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => Value;

    /// <summary>Whether two ids are equal.</summary>
    public static bool operator ==(FontId left, FontId right) => left.Value == right.Value;

    /// <summary>Whether two ids differ.</summary>
    public static bool operator !=(FontId left, FontId right) => left.Value != right.Value;
}

/// <summary>Describes the font an application asks for.</summary>
/// <remarks>
/// <para>
/// <c>default(FontDescriptor)</c> and <c>new FontDescriptor()</c> have a weight of zero, not 400:
/// the parameter defaults belong to the constructor, which neither of them calls.
/// </para>
/// <para>
/// Everything in a description decides the face's outlines and advances, so two descriptions that differ resolve to
/// different faces: the family, weight and slant choose it (or the face's own <see cref="StyleName"/>), and
/// <see cref="Variations"/> and <see cref="OpticalSizing"/> set a variable face's axes. What only chooses among a face's glyphs, its OpenType features, belongs to the run that
/// is shaped (<see cref="ShapingRun.Features"/>).
/// </para>
/// </remarks>
public readonly struct FontDescriptor : IEquatable<FontDescriptor>
{
    /// <summary>Creates a font description.</summary>
    /// <param name="Family">The family name, or <see langword="null"/> for the system's interface font.</param>
    /// <param name="Weight">The weight on the usual 100 to 900 scale; 400 is regular.</param>
    /// <param name="Italic">Whether an italic face is wanted.</param>
    /// <param name="Variations">Settings of a variable face's axes, or <see langword="null"/> for none.</param>
    /// <param name="OpticalSizing">Whether a variable face's optical size follows the font size.</param>
    public FontDescriptor(string? Family = null, int Weight = 400, bool Italic = false, FontVariations? Variations = null,
        OpticalSizing OpticalSizing = OpticalSizing.Auto)
    {
        this.Family = Family;
        this.Weight = Weight;
        this.Italic = Italic;
        this.Variations = Variations is { IsEmpty: false } ? Variations : null;
        this.OpticalSizing = OpticalSizing;
    }

    /// <summary>
    /// The family name, or <see langword="null"/> for the system's interface font. The generic names
    /// <c>"sans-serif"</c>, <c>"serif"</c> and <c>"monospace"</c> (<see cref="Theming.FontFamily.SansSerif"/> and the
    /// others) stand for the system's own family of each kind (see <see cref="ITextSystem.ResolveFont"/>).
    /// </summary>
    public string? Family { get; init; }

    /// <summary>
    /// The weight on the usual 100 to 900 scale; 400 is regular. Zero also means regular, because
    /// <c>default(FontDescriptor)</c> and <c>new FontDescriptor()</c> carry a weight of zero.
    /// </summary>
    public int Weight { get; init; }

    /// <summary>Whether an italic face is wanted.</summary>
    public bool Italic { get; init; }

    /// <summary>
    /// Settings of a variable face's axes, or <see langword="null"/> for none: each applies to a face that has the axis,
    /// clamped to its range, and wins over what <see cref="Weight"/>, <see cref="Italic"/> and <see cref="OpticalSizing"/>
    /// put on the same axis (<c>wght</c>; <c>ital</c> and <c>slnt</c>; <c>opsz</c>).
    /// </summary>
    public FontVariations? Variations { get; init; }

    /// <summary>
    /// Whether a variable face's optical size axis (<c>opsz</c>) follows the font size (the default), or stays at the
    /// face's default. A text system that honours <see cref="OpticalSizing.Auto"/> sets the axis from the size it is
    /// given in each call, so one face id serves every size.
    /// </summary>
    public OpticalSizing OpticalSizing { get; init; }

    /// <summary>
    /// The face's style name as its font names it, such as <c>"Bold Italic"</c> or <c>"SemiBold Condensed"</c>, or
    /// <see langword="null"/>: the typographic subfamily name (name ID 17, else 2), or a variable font's named instance,
    /// compared without regard to case. A face of the family with this name is chosen where the text system finds one;
    /// otherwise <see cref="Weight"/>, <see cref="Italic"/> and <see cref="Variations"/> choose, which
    /// <see cref="FromStyleName"/> sets from the name's words.
    /// </summary>
    public string? StyleName { get; init; }

    /// <summary>
    /// A description of the face a family's style name names, as a document that records fonts by family and style
    /// gives it (a Lottie text layer's <c>fFamily</c> and <c>fStyle</c>): the name itself, and the weight, slant and
    /// width its words give, for a family without a face of that name. The words are those of OpenType's and CSS's
    /// names, in any case, with or without spaces: <c>Thin</c> or <c>Hairline</c> 100, <c>ExtraLight</c> or
    /// <c>UltraLight</c> 200, <c>Light</c> 300, <c>SemiLight</c> 350, <c>Regular</c>, <c>Normal</c>, <c>Book</c> or
    /// <c>Roman</c> 400, <c>Medium</c> 500, <c>SemiBold</c> or <c>DemiBold</c> 600, <c>Bold</c> 700, <c>ExtraBold</c>
    /// or <c>UltraBold</c> 800, <c>Black</c> or <c>Heavy</c> 900, <c>ExtraBlack</c> 950; <c>Italic</c> and
    /// <c>Oblique</c>; <c>UltraCondensed</c> 50 % to <c>UltraExpanded</c> 200 % on the <c>wdth</c> axis
    /// (<c>Narrow</c> is condensed, <c>Wide</c> and <c>Extended</c> expanded).
    /// </summary>
    /// <param name="family">The family name, or <see langword="null"/> for the interface font.</param>
    /// <param name="styleName">The style name, or <see langword="null"/> for the regular face.</param>
    public static FontDescriptor FromStyleName(string? family, string? styleName)
    {
        FontStyleName.Parse(styleName, out int weight, out bool italic, out float width);
        return new FontDescriptor(family, weight, italic, width == 100 ? null : FontVariations.Width(width))
        {
            StyleName = string.IsNullOrWhiteSpace(styleName) ? null : styleName.Trim(),
        };
    }

    /// <inheritdoc/>
    /// <remarks>Family names are compared ordinally, style names without regard to case, variations by content.</remarks>
    public bool Equals(FontDescriptor other) =>
        string.Equals(Family, other.Family, StringComparison.Ordinal) && Weight == other.Weight && Italic == other.Italic &&
        (byte)OpticalSizing == (byte)other.OpticalSizing && FontVariations.Same(Variations, other.Variations) &&
        string.Equals(StyleName, other.StyleName, StringComparison.OrdinalIgnoreCase);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is FontDescriptor other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() =>
        HashCode.Combine(Family is null ? 0 : string.GetHashCode(Family, StringComparison.Ordinal), Weight, Italic, (byte)OpticalSizing,
            FontVariations.HashOf(Variations), StyleName is null ? 0 : string.GetHashCode(StyleName, StringComparison.OrdinalIgnoreCase));

    /// <summary>Whether two descriptions are equal.</summary>
    public static bool operator ==(FontDescriptor left, FontDescriptor right) => left.Equals(right);

    /// <summary>Whether two descriptions differ.</summary>
    public static bool operator !=(FontDescriptor left, FontDescriptor right) => !left.Equals(right);
}

/// <summary>One positioned glyph of a shaped line.</summary>
public struct ShapedGlyph
{
    /// <summary>The font the glyph comes from. Differs from the requested font where fallback was needed.</summary>
    public FontId Font;

    /// <summary>The glyph index inside that font.</summary>
    public ushort Glyph;

    /// <summary>The horizontal position of the glyph origin relative to the line origin, in logical pixels.</summary>
    public float X;

    /// <summary>The vertical position of the glyph origin relative to the baseline, positive downwards.</summary>
    public float Y;

    /// <summary>The UTF-16 index in the source text of the first character this glyph represents.</summary>
    public int Cluster;
}

/// <summary>The result of shaping one line of text.</summary>
public sealed class ShapedLine
{
    /// <summary>Creates a shaped line.</summary>
    public ShapedLine(ShapedGlyph[] glyphs, float width, float ascent, float descent)
    {
        Glyphs = glyphs;
        Width = width;
        Ascent = ascent;
        Descent = descent;
    }

    /// <summary>The glyphs in visual order.</summary>
    public ShapedGlyph[] Glyphs { get; }

    /// <summary>The advance width of the line, in logical pixels.</summary>
    public float Width { get; }

    /// <summary>The distance from the baseline to the top of the line, in logical pixels.</summary>
    public float Ascent { get; }

    /// <summary>The distance from the baseline to the bottom of the line, in logical pixels.</summary>
    public float Descent { get; }
}

/// <summary>
/// A rasterised glyph: an 8-bit coverage mask and where it sits relative to the glyph origin; or, for a colour glyph,
/// <see cref="ColorGlyph"/>, the word that the glyph is drawn by <see cref="ITextSystem.RasterizeColorGlyph"/> instead.
/// </summary>
public readonly struct GlyphBitmap
{
    /// <summary>Creates a glyph bitmap.</summary>
    public GlyphBitmap(int width, int height, int left, int top, byte[] coverage)
    {
        Width = width;
        Height = height;
        Left = left;
        Top = top;
        Coverage = coverage;
    }

    private GlyphBitmap(bool isColor)
    {
        Coverage = [];
        IsColor = isColor;
    }

    /// <summary>
    /// What <see cref="ITextSystem.RasterizeGlyph"/> returns for a colour glyph: no mask, and <see cref="IsColor"/> set,
    /// so that the caller draws the glyph from <see cref="ITextSystem.RasterizeColorGlyph"/>.
    /// </summary>
    public static GlyphBitmap ColorGlyph => new(isColor: true);

    /// <summary>
    /// Whether the glyph is a colour glyph (an emoji, say): it has no coverage mask, and is drawn from
    /// <see cref="ITextSystem.RasterizeColorGlyph"/> in its own colours.
    /// </summary>
    public bool IsColor { get; }

    /// <summary>The width of the mask, in device pixels. Zero for glyphs with no ink, such as a space.</summary>
    public int Width { get; }

    /// <summary>The height of the mask, in device pixels.</summary>
    public int Height { get; }

    /// <summary>The offset from the glyph origin to the left edge of the mask, in device pixels.</summary>
    public int Left { get; }

    /// <summary>The offset from the baseline to the top edge of the mask, in device pixels; negative is above.</summary>
    public int Top { get; }

    /// <summary>Tightly packed rows of coverage, top to bottom; <c>Width * Height</c> bytes, none in the default value.</summary>
    public byte[] Coverage { get => field ?? []; }
}

/// <summary>
/// A rasterised colour glyph: premultiplied RGBA pixels and where they sit relative to the glyph origin, all in device
/// pixels, with the conventions of <see cref="GlyphBitmap"/>.
/// </summary>
/// <remarks><c>default</c> is the empty bitmap: a colour glyph with nothing to draw at this size.</remarks>
public readonly struct ColorGlyphBitmap
{
    /// <summary>Creates a colour glyph bitmap.</summary>
    /// <param name="width">The width, in device pixels.</param>
    /// <param name="height">The height, in device pixels.</param>
    /// <param name="left">The offset from the glyph origin to the left edge, in device pixels; see <see cref="Left"/>.</param>
    /// <param name="top">The offset from the baseline to the top edge, in device pixels; negative is above. See <see cref="Top"/>.</param>
    /// <param name="pixels">Tightly packed rows, top to bottom, of premultiplied sRGB red, green, blue and alpha bytes: <c>Width * Height * 4</c> bytes.</param>
    /// <param name="usesForeground">Whether the pixels depend on the foreground colour the glyph was rasterised with.</param>
    public ColorGlyphBitmap(int width, int height, float left, float top, byte[] pixels, bool usesForeground = false)
    {
        Width = width;
        Height = height;
        Left = left;
        Top = top;
        Pixels = pixels;
        UsesForeground = usesForeground;
    }

    /// <summary>The width, in device pixels. Zero for a glyph with nothing to draw.</summary>
    public int Width { get; }

    /// <summary>The height, in device pixels.</summary>
    public int Height { get; }

    /// <summary>
    /// The offset from the glyph origin to the left edge, in device pixels. A fraction where the system drew the picture
    /// beside where the glyph's origin puts it (Core Text draws a bitmap glyph on whole pixels): the caller draws the
    /// pixels that far from the origin, and so the glyph where it belongs.
    /// </summary>
    public float Left { get; }

    /// <summary>The offset from the baseline to the top edge, in device pixels; negative is above. A fraction as <see cref="Left"/> may be.</summary>
    public float Top { get; }

    /// <summary>
    /// Tightly packed rows, top to bottom, of premultiplied red, green, blue and alpha bytes in the sRGB transfer curve
    /// (the layout of <see cref="Graphics.TextureFormat.Rgba8Premultiplied"/>); <c>Width * Height * 4</c> bytes.
    /// </summary>
    public byte[]? Pixels { get; }

    /// <summary>
    /// Whether the pixels depend on the foreground colour passed to <see cref="ITextSystem.RasterizeColorGlyph"/>: the
    /// glyph has a layer or a colour stop in "the text colour" (palette index <c>0xFFFF</c> of the COLR table). When it
    /// is false, the caller may draw the result in every text colour.
    /// </summary>
    public bool UsesForeground { get; }
}

/// <summary>
/// Font matching, shaping and glyph rasterisation. Each platform supplies its own implementation
/// on its native text stack, or on the bundled one where the platform has none.
/// </summary>
/// <remarks>
/// <para>
/// <b>Division of work.</b> The core lays text out (<c>TextLayout</c>, internal to the core): it splits the text
/// into paragraphs at hard line breaks, resolves each paragraph's bidirectional levels (UAX #9, with the
/// paragraph's own base direction), cuts the paragraph into runs of one requested font, one size and one level,
/// breaks lines (UAX #14, falling back to grapheme clusters), reorders each line visually (rules L1 and L2),
/// places tabs and aligns lines. The text system shapes one such run at a time (<see cref="ShapeRun"/>) and never
/// runs the bidirectional algorithm itself: the run's level is final. Within a run it does what only it can:
/// script itemisation, font fallback for the characters the run's font cannot display, ligatures, kerning, mark
/// placement, and mirroring of paired brackets in right-to-left runs.
/// </para>
/// <para>
/// A text system built on a shaper that takes one font and one script per call (HarfRust) itemises the run by
/// script (<c>Fuju.Typography.Unicode.ScriptItemizer</c>), maps characters to faces through its fallback chain,
/// shapes each piece with the run's direction and appends the pieces in visual order.
/// </para>
/// <para>All methods are called on the UI thread.</para>
/// </remarks>
public interface ITextSystem
{
    /// <summary>Finds the face that best matches a description. Never fails; falls back to the system font.</summary>
    /// <remarks>
    /// <para>
    /// A family added with <see cref="AddFont"/> is found by any of its names (<see cref="FontFaceInfo.Family"/>,
    /// <see cref="FontFaceInfo.LegacyFamily"/>), ignoring case, before an installed family of the same name; within it
    /// the face nearest the weight and slant is chosen (a variable face is set to the weight), as for an installed one.
    /// </para>
    /// <para>
    /// The generic names <c>"sans-serif"</c>, <c>"serif"</c> and <c>"monospace"</c>, in any case, resolve to the system's
    /// own family of that kind, at the weight and slant asked for: the one its own applications use (on Apple systems the
    /// system font's designs, San Francisco, New York and SF Mono; elsewhere the system's configuration of those names, or
    /// its usual families). A system without a family of the kind resolves the name as an unknown one, to the interface font.
    /// </para>
    /// <para>
    /// A description's <see cref="FontDescriptor.Variations"/> and <see cref="FontDescriptor.OpticalSizing"/> set the
    /// axes of the face it resolves to, so descriptions that differ in them are different faces, with ids of their own
    /// whenever the face has any of the axes. A face without the axes may share an id with the description without them.
    /// </para>
    /// </remarks>
    FontId ResolveFont(in FontDescriptor descriptor);

    /// <summary>
    /// Whether the text system has a family by a name, ignoring case: one the application added with
    /// <see cref="AddFont"/> (by any of its names) or one installed, as <see cref="ResolveFont"/> would find it.
    /// </summary>
    /// <remarks>
    /// A generic name (<c>"sans-serif"</c>, <c>"serif"</c>, <c>"monospace"</c>, <c>"system-ui"</c>) is a family when the
    /// system has one of that kind. The answer comes from the system's own lookup, so the family of the interface font,
    /// named, is found although it resolves to the face a description without a family does. The default
    /// implementation, for text systems that tests write, compares the two: a family resolved to a face other than the
    /// interface font's is found.
    /// </remarks>
    /// <param name="family">The family name.</param>
    bool HasFamily(string family) => ResolveFont(new FontDescriptor(family)) != ResolveFont(new FontDescriptor(null));

    /// <summary>
    /// Makes the faces of an application's font available to <see cref="ResolveFont"/>, for this process only: an
    /// OpenType or TrueType file (<c>.otf</c>, <c>.ttf</c>) or a collection (<c>.ttc</c>, <c>.otc</c>), whole, in memory.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The core calls it for each font the application loads (<c>FontFamily.FromBytes</c> and the other factories),
    /// before the next <see cref="ResolveFont"/>, with data it has already checked with <see cref="FontFaceInfo.Read"/>;
    /// a font loaded before the text system exists is passed on when the text system is first used. The text system
    /// copies what it keeps: the caller may reuse the memory afterwards. Faces resolved before the call are kept; a
    /// family that was missing until then must be found by the next <see cref="ResolveFont"/>, so a text system that
    /// remembers misses must forget them here. Characters the font lacks come from the system's fallback as for any
    /// other face.
    /// </para>
    /// <para>
    /// Memory is the only form, so that the contract does not assume files: the web has none, and an application's
    /// fonts usually travel inside its assembly. Each system registers the data with its own text stack (Core Text's
    /// <c>CTFontManagerCreateFontDescriptorsFromData</c>, DirectWrite's in-memory font file loader and font set builder;
    /// the Linux and web text systems open the faces with HarfRust from a copy). Nothing is installed for other
    /// applications.
    /// </para>
    /// </remarks>
    /// <param name="data">The whole font file.</param>
    /// <exception cref="ArgumentException">The system cannot use the data as a font.</exception>
    /// <exception cref="NotSupportedException">The text system cannot load fonts (the default implementation, for text systems that tests write).</exception>
    void AddFont(ReadOnlySpan<byte> data) =>
        throw new NotSupportedException(GetType().Name + " cannot load an application's fonts.");

    /// <summary>The metrics of a face at a size, in logical pixels.</summary>
    /// <param name="font">A face from <see cref="ResolveFont"/>, or a fallback face that shaping reported.</param>
    /// <param name="size">The font size, in logical pixels, as passed to shaping.</param>
    FontMetrics GetFontMetrics(FontId font, float size);

    /// <summary>Shapes one run of text: one requested font and size, one bidirectional level.</summary>
    /// <param name="text">
    /// The whole paragraph the run belongs to. Only <see cref="ShapingRun.Start"/> up to
    /// <see cref="ShapingRun.Start"/> + <see cref="ShapingRun.Length"/> is shaped; the rest is context that a shaper
    /// may use (for Arabic joining across a change of style, say) and must not produce glyphs for.
    /// </param>
    /// <param name="run">
    /// What to shape, and how. Its <see cref="ShapingRun.Features"/> are applied over the shaper's defaults to the run's
    /// glyphs in every face it uses, the requested one and those fallback found.
    /// </param>
    /// <param name="output">
    /// Receives the run, after whatever it already holds: every glyph in visual order (left to right, whatever the
    /// direction) through <see cref="GlyphBuffer.Add"/>, with <see cref="ShapedGlyph.X"/> measured from the run's
    /// left edge, <see cref="ShapedGlyph.Y"/> down from the baseline, and <see cref="ShapedGlyph.Cluster"/> the index
    /// in <paramref name="text"/> of the first character the glyph represents; then the run's advance width through
    /// <see cref="GlyphBuffer.EndRun"/>. A glyph taken from a fallback face carries that face's id. The core sends
    /// no line breaks or tabs.
    /// </param>
    void ShapeRun(ReadOnlySpan<char> text, in ShapingRun run, GlyphBuffer output);

    /// <summary>
    /// What the renderer does to a mask's coverage for the colour the glyph is drawn in; by default nothing. It does not change
    /// while the text system lives, and is part of every scene the core paints (<see cref="Scene.GlyphCorrection"/>).
    /// </summary>
    GlyphCorrection GlyphCorrection => default;

    /// <summary>
    /// Which of its masks of a glyph the platform draws in a colour: 0 for every colour by default. A text system whose
    /// platform changes a glyph's shape with the colour, as Core Graphics' font smoothing does, numbers those shapes; the
    /// core asks for the tone of each colour it draws text in, and <see cref="RasterizeGlyph"/> for the masks of the tones used.
    /// </summary>
    /// <remarks>
    /// Tones are few (they multiply the masks an application caches, colours do not) and from 0 to 15. The answer
    /// depends on the colour alone, not on its alpha.
    /// </remarks>
    /// <param name="foreground">The colour a glyph is drawn in.</param>
    int GetGlyphTone(Color foreground) => 0;

    /// <summary>Rasterises one glyph to a coverage mask.</summary>
    /// <remarks>
    /// <para>
    /// The mask holds the coverage to blend once <see cref="GlyphCorrection"/> is applied to it for the glyph's colour: linear in
    /// area for a text system that gives a correction, the platform's own for one that does not.
    /// </para>
    /// <para>
    /// Placement convention: for a glyph whose origin falls at the device position <c>(X, Y)</c>, y down, pass
    /// <c>subpixelX = X - floor(X)</c> and <c>subpixelY = Y - floor(Y)</c>, and put the mask's left edge at
    /// <c>floor(X) + Left</c> and its top edge at <c>floor(Y) + Top</c>. The mask is of the outline at that exact
    /// position: hinting that would move it onto whole pixels stays off. Glyphs that have no ink return an empty bitmap.
    /// </para>
    /// <para>
    /// A colour glyph (an sbix or CBDT bitmap, a COLR glyph, an SVG document) returns <see cref="GlyphBitmap.ColorGlyph"/>
    /// rather than its silhouette, so that the caller draws it from <see cref="RasterizeColorGlyph"/>; a text system
    /// that draws no colour glyphs returns an empty bitmap for them. Whether a glyph is a colour glyph may depend on
    /// the font size (a font with bitmap strikes for some sizes only) but not on the scale or the subpixel offset: the
    /// core asks once per face, glyph and size.
    /// </para>
    /// </remarks>
    /// <param name="font">The font, as reported by shaping.</param>
    /// <param name="glyph">The glyph index.</param>
    /// <param name="size">The font size, in logical pixels.</param>
    /// <param name="scale">The device pixels per logical pixel of the target surface.</param>
    /// <param name="subpixelX">The horizontal position of the glyph origin within a device pixel, from 0 up to but not including 1.</param>
    /// <param name="subpixelY">The vertical position, y down, of the glyph origin within a device pixel, from 0 up to but not including 1.</param>
    /// <param name="tone">The tone of the colour the glyph is drawn in (<see cref="GetGlyphTone"/>); whether a glyph is a colour glyph does not depend on it.</param>
    GlyphBitmap RasterizeGlyph(FontId font, ushort glyph, float size, float scale, float subpixelX, float subpixelY, int tone);

    /// <summary>
    /// Rasterises a colour glyph, one for which <see cref="RasterizeGlyph"/> returned <see cref="GlyphBitmap.ColorGlyph"/>,
    /// to premultiplied colour pixels in its own colours: as the platform's own text stack draws it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Placement is <see cref="RasterizeGlyph"/>'s. The core draws a colour glyph in its own colours at full opacity,
    /// as Core Text and Direct2D do whatever the alpha of the text colour, ordered with the run's other glyphs, and caches
    /// the result per face, glyph, size and scale; it draws that one image at the glyph's exact position, filtered, and passes a
    /// <paramref name="subpixelX"/> and a <paramref name="subpixelY"/> of zero.
    /// </para>
    /// <para>
    /// <paramref name="foreground"/> is the text colour, opaque, for the parts of a glyph drawn in "the text colour";
    /// a result that used it says so (<see cref="ColorGlyphBitmap.UsesForeground"/>), and is then cached per colour.
    /// The default implementation draws nothing, for a text system without colour glyphs.
    /// </para>
    /// </remarks>
    /// <param name="font">The font, as reported by shaping.</param>
    /// <param name="glyph">The glyph index.</param>
    /// <param name="size">The font size, in logical pixels.</param>
    /// <param name="scale">The device pixels per logical pixel to rasterise at.</param>
    /// <param name="subpixelX">The horizontal position of the glyph origin within a device pixel, from 0 up to but not including 1.</param>
    /// <param name="subpixelY">The vertical position, y down, of the glyph origin within a device pixel, from 0 up to but not including 1.</param>
    /// <param name="foreground">The text colour, for glyphs that use it; opaque.</param>
    ColorGlyphBitmap RasterizeColorGlyph(FontId font, ushort glyph, float size, float scale, float subpixelX, float subpixelY, Color foreground) => default;

    /// <summary>
    /// Rasterises a colour glyph on another thread, with the pixels of <see cref="RasterizeColorGlyph"/>; for a system
    /// that takes so long over one that a screenful would hold up a frame.
    /// </summary>
    /// <remarks>
    /// Called on the UI thread, like every member; the task may complete on any thread. A window then draws one new colour
    /// glyph a frame at once and the others when they are done, and leaves their place empty until then, or shows the glyph
    /// from another size it has.
    /// </remarks>
    /// <param name="font">The font, as reported by shaping.</param>
    /// <param name="glyph">The glyph index.</param>
    /// <param name="size">The font size, in logical pixels.</param>
    /// <param name="scale">The device pixels per logical pixel to rasterise at.</param>
    /// <param name="subpixelX">The horizontal position of the glyph origin within a device pixel, from 0 up to but not including 1.</param>
    /// <param name="subpixelY">The vertical position, y down, of the glyph origin within a device pixel, from 0 up to but not including 1.</param>
    /// <param name="foreground">The text colour, for glyphs that use it; opaque.</param>
    /// <returns>
    /// The glyph; or <see langword="null"/>, the default, where <see cref="RasterizeColorGlyph"/> is quick enough to be
    /// called for every glyph.
    /// </returns>
    Task<ColorGlyphBitmap>? RasterizeColorGlyphAsync(FontId font, ushort glyph, float size, float scale, float subpixelX, float subpixelY, Color foreground) => null;

    /// <summary>
    /// Appends a glyph's outline to a path: the shape <see cref="RasterizeGlyph"/> fills, as contours, for stroking it
    /// or using the text as a shape.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The outline is in logical pixels at <paramref name="size"/>, x to the right and y down, with the glyph's origin
    /// on the baseline at (0, 0), mapped by <paramref name="transform"/> before it is appended; to place a shaped glyph,
    /// translate by the run's baseline origin plus <see cref="ShapedGlyph.X"/> and <see cref="ShapedGlyph.Y"/>. It is the
    /// face the glyph is drawn from at that size (a variable face at the optical size the size gives) with what the
    /// system synthesises: a synthetic oblique is slanted, and a synthetic bold is emboldened as the system draws it:
    /// the outline itself made heavier, with as many contours as the glyph has. Every contour is closed. Nothing is hinted.
    /// </para>
    /// <para>
    /// A glyph without ink (a space) appends nothing and returns <see langword="true"/>. A glyph that has no outline
    /// returns <see langword="false"/> and appends nothing: a colour glyph (<see cref="GlyphBitmap.ColorGlyph"/>), a
    /// glyph the system draws from a source it cannot read outlines from, and every glyph for a text system without
    /// outlines (the default implementation, for text systems that tests write).
    /// </para>
    /// </remarks>
    /// <param name="font">The font, as reported by shaping.</param>
    /// <param name="glyph">The glyph index.</param>
    /// <param name="size">The font size, in logical pixels.</param>
    /// <param name="path">The path the outline is appended to.</param>
    /// <param name="transform">The transform from the glyph's coordinates to the path's.</param>
    /// <returns>Whether the glyph has an outline: <see langword="false"/> when it is drawn some other way.</returns>
    bool AppendGlyphOutline(FontId font, ushort glyph, float size, PathBuilder path, in Matrix3x2 transform) => false;
}
