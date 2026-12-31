using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using Fuju.Apple.Typography.Interop;
using Fuju.Typography;

namespace Fuju.Apple.Typography;

/// <summary>
/// The macOS and iOS text system: font matching, shaping and glyph rasterisation on Core Text.
/// </summary>
/// <remarks>
/// <para>
/// <b>Fonts.</b> <see cref="ResolveFont"/> matches a family by name, then the weight and slant within it;
/// a missing family, or a null or empty one, selects the system interface font (San Francisco) with the
/// requested weight and slant. A weight of zero or less means 400, because <c>new FontDescriptor()</c> is
/// <c>default</c> and carries weight 0; weights are clamped to 100 to 900 and mapped onto Core Text's weight
/// trait by interpolating AppKit's named weights. Ids are indices into a table owned by this instance; id 0 is always the
/// regular system font, so <c>default(FontId)</c> is usable. Fallback faces chosen by Core Text during
/// shaping are added to the same table, and two descriptors that select the same face share an id.
/// </para>
/// <para>
/// <b>Shaping.</b> <see cref="ShapeRun"/> typesets one run of one level with a <c>CTTypesetter</c> whose
/// embedding level is forced to the run's, so Core Text does not reorder; it performs script itemisation, font
/// fallback, ligatures and kerning. Glyphs are returned in visual (left-to-right) order, as Core Text stores them;
/// positions are in logical pixels from the run's left edge, y down from the baseline. <see cref="ShapeLine"/>,
/// outside the contract, shapes a whole line in one <c>CTLine</c> with Core Text's own reordering and the first
/// strong character's direction; its <see cref="ShapedLine.Ascent"/> and <see cref="ShapedLine.Descent"/> are
/// those of the line, which include fallback fonts, and are never less than those of the requested font.
/// </para>
/// <para>
/// <b>Rasterisation and the subpixel convention.</b> For a glyph whose origin falls at the device position
/// <c>(X, Y)</c>, y down, call <see cref="RasterizeGlyph"/> with <c>subpixelX = X - floor(X)</c> and
/// <c>subpixelY = Y - floor(Y)</c>, and place the mask's left edge at <c>floor(X) + Left</c> and its top edge at
/// <c>floor(Y) + Top</c>. Masks are tight: their first and last rows and columns contain ink. Offsets
/// outside [0, 1), such as the 1.0 that float rounding can produce, are clamped.
/// See <see cref="GlyphRendering"/> for anti-aliasing and font smoothing.
/// </para>
/// <para>
/// <b>Colour glyphs.</b> Every glyph of a face with colour glyphs (Apple Color Emoji, whose sbix bitmaps Core Text
/// draws itself) is a colour glyph: <see cref="RasterizeGlyph"/> returns <see cref="GlyphBitmap.ColorGlyph"/>, and
/// <see cref="RasterizeColorGlyph"/> draws it with Core Text into a premultiplied sRGB bitmap
/// (<see cref="ColorGlyphRasterizer"/>).
/// </para>
/// <para>
/// <b>Resources.</b> Core Foundation objects created per call are released before the call returns, and each
/// call drains its own autorelease pool, because Core Text autoreleases internal objects (see
/// <see cref="AutoreleasePool"/>) and memory must not depend on whether the calling thread drains one. Fonts,
/// sized fonts and the bitmap context are cached and released by <see cref="Dispose"/>. Apart from the
/// results the contract requires (the <see cref="ShapedLine"/> and its glyph array, the coverage array), calls
/// do not allocate managed memory once warm.
/// </para>
/// <para>Not thread-safe: use one instance from the UI thread only.</para>
/// </remarks>
public sealed unsafe class CoreTextSystem : ITextSystem, IDisposable
{
    private const float LargestBelowOne = 0.99999994f;

    private readonly FontTable _fonts;
    private readonly GlyphRasterizer _rasterizer = new();
    private ColorGlyphRasterizer? _colorRasterizer;
    private GlyphPathSink? _pathSink; // Made on the first AppendGlyphOutline.

    private ushort[] _glyphScratch = new ushort[64];
    private CGPoint[] _positionScratch = new CGPoint[64];
    private nint[] _indexScratch = new nint[64];
    private ShapedGlyph[] _runScratch = new ShapedGlyph[64];
    private void* _leftToRightOptions;
    private void* _rightToLeftOptions;
    private bool _disposed;

    /// <summary>Creates a text system with only the system font registered.</summary>
    /// <remarks>
    /// Loads AppKit first, if it is not loaded yet: fonts Core Text creates without it would later break
    /// AppKit's own (see <see cref="Fuju.Apple.Interop.UIFramework"/>).
    /// </remarks>
    public CoreTextSystem()
    {
        Fuju.Apple.Interop.UIFramework.EnsureLoaded();
        _fonts = new FontTable();
        _leftToRightOptions = CreateLevelOptions(0);
        _rightToLeftOptions = CreateLevelOptions(1);
    }

    /// <summary>Typesetter options that force one embedding level on every character.</summary>
    private static void* CreateLevelOptions(int level)
    {
        void* key = DataSymbols.kCTTypesetterOptionForcedEmbeddingLevel;
        void* value = CF.CFNumberCreate(null, CF.kCFNumberSInt32Type, &level);
        void* options = CF.CFDictionaryCreate(
            null, &key, &value, 1, DataSymbols.kCFTypeDictionaryKeyCallBacks, DataSymbols.kCFTypeDictionaryValueCallBacks);
        CF.Release(value);
        return options;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Ascent, descent and leading are Core Text's for the face at the size; the underline position and thickness
    /// are the font's (<c>post</c> table); Core Text reports no strikethrough metrics, so the strikethrough is centred
    /// at half the x-height with the underline's thickness, as AppKit draws it.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The font is not from this text system, or the size is not positive and finite.</exception>
    public FontMetrics GetFontMetrics(FontId font, float size)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ValidatePositive(size, nameof(size));
        using var pool = AutoreleasePool.Push();
        void* f = _fonts.GetSized(font, size).Font;
        float thickness = (float)CoreText.CTFontGetUnderlineThickness(f);
        if (!(thickness > 0))
            thickness = Math.Max(size / 14, 1f / 2);
        return new FontMetrics(
            (float)CoreText.CTFontGetAscent(f),
            (float)CoreText.CTFontGetDescent(f),
            (float)Math.Max(0, CoreText.CTFontGetLeading(f)),
            -(float)CoreText.CTFontGetUnderlinePosition(f),
            thickness,
            (float)CoreText.CTFontGetXHeight(f) / 2,
            thickness)
        {
            CapHeight = (float)CoreText.CTFontGetCapHeight(f),
            XHeight = (float)CoreText.CTFontGetXHeight(f),
        };
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The run is typeset on its own, with <c>kCTTypesetterOptionForcedEmbeddingLevel</c> set to the parity of its
    /// level, so Core Text does not run the bidirectional algorithm and the direction is the one the core resolved.
    /// Core Text itemises scripts and falls back to other faces itself. The run's language goes on the attributed string
    /// (<c>kCTLanguageAttributeName</c>), which decides the cascade for Han ideographs (Hiragino for <c>ja</c>, PingFang SC
    /// for <c>zh-Hans</c>, PingFang TC for <c>zh-Hant</c>, Apple SD Gothic Neo for <c>ko</c>); without one, the user's
    /// preferred languages decide. Context outside the run is not used.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The run lies outside the text, the font is not from this text system, or the size is not positive and finite.</exception>
    public void ShapeRun(ReadOnlySpan<char> text, in ShapingRun run, GlyphBuffer output)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(output);
        ValidatePositive(run.Size, nameof(run));
        if ((uint)run.Start > (uint)text.Length || (uint)run.Length > (uint)(text.Length - run.Start))
            throw new ArgumentOutOfRangeException(nameof(run), "The run lies outside the text.");
        if (run.Length == 0)
        {
            output.EndRun(0);
            return;
        }

        using var pool = AutoreleasePool.Push();
        SizedFont sized = _fonts.GetSized(run.Font, run.Size, run.Language, run.Features);
        void* str = CF.CreateString(text.Slice(run.Start, run.Length));
        void* attributed = CF.CFAttributedStringCreate(null, str, sized.Attributes);
        void* typesetter = CoreText.CTTypesetterCreateWithAttributedStringAndOptions(attributed, run.IsRightToLeft ? _rightToLeftOptions : _leftToRightOptions);
        void* line = typesetter == null ? null : CoreText.CTTypesetterCreateLine(typesetter, new CFRange(0, 0));
        if (line != null && run.Features is { } features && FallsBack(line, sized.Font))
        {
            // Core Text gives the faces it falls back to none of the font's feature settings: the text is set again
            // with each of them named, each with the settings.
            void* refonted = Refont(attributed, line, sized.Font, features);
            CF.Release(line);
            CF.Release(typesetter);
            CF.Release(attributed);
            attributed = refonted;
            typesetter = CoreText.CTTypesetterCreateWithAttributedStringAndOptions(attributed, run.IsRightToLeft ? _rightToLeftOptions : _leftToRightOptions);
            line = typesetter == null ? null : CoreText.CTTypesetterCreateLine(typesetter, new CFRange(0, 0));
        }

        try
        {
            if (line == null)
            {
                // Core Text declines some very long runs (the core keeps runs short, so this is a safety net).
                output.EndRun(0);
                return;
            }

            double width = CoreText.CTLineGetTypographicBounds(line, null, null, null);
            int total = (int)CoreText.CTLineGetGlyphCount(line);
            if (_runScratch.Length < total)
                _runScratch = new ShapedGlyph[Math.Max(total, _runScratch.Length * 2)];
            void* runs = CoreText.CTLineGetGlyphRuns(line);
            nint runCount = CF.CFArrayGetCount(runs);
            int next = 0;
            for (nint r = 0; r < runCount; r++)
                next = ReadRun(CF.CFArrayGetValueAtIndex(runs, r), run.Font, sized.Font, _runScratch, next);

            output.Reserve(next);
            for (int i = 0; i < next; i++)
            {
                ShapedGlyph g = _runScratch[i];
                g.Cluster += run.Start;
                output.Add(g);
            }

            output.EndRun((float)width);
        }
        finally
        {
            CF.Release(line);
            CF.Release(typesetter);
            CF.Release(attributed);
            CF.Release(str);
        }
    }

    /// <summary>Whether a line has runs in a face other than the one it was set in.</summary>
    private static bool FallsBack(void* line, void* font)
    {
        void* runs = CoreText.CTLineGetGlyphRuns(line);
        nint count = CF.CFArrayGetCount(runs);
        for (nint r = 0; r < count; r++)
        {
            void* runFont = CF.CFDictionaryGetValue(CoreText.CTRunGetAttributes(CF.CFArrayGetValueAtIndex(runs, r)), DataSymbols.kCTFontAttributeName);
            if (runFont != font && CF.CFEqual(runFont, font) == 0)
                return true;
        }

        return false;
    }

    /// <summary>
    /// A copy of the text (+1) whose runs in faces other than <paramref name="font"/> name their face, with the features.
    /// </summary>
    private static void* Refont(void* attributed, void* line, void* font, FontFeatures features)
    {
        void* copy = CF.CFAttributedStringCreateMutableCopy(null, 0, attributed);
        void* runs = CoreText.CTLineGetGlyphRuns(line);
        nint count = CF.CFArrayGetCount(runs);
        for (nint r = 0; r < count; r++)
        {
            void* glyphRun = CF.CFArrayGetValueAtIndex(runs, r);
            void* runFont = CF.CFDictionaryGetValue(CoreText.CTRunGetAttributes(glyphRun), DataSymbols.kCTFontAttributeName);
            if (runFont == null || runFont == font || CF.CFEqual(runFont, font) != 0)
                continue;
            void* featured = FontTable.CreateFeatured(runFont, features);
            CF.CFAttributedStringSetAttribute(copy, CoreText.CTRunGetStringRange(glyphRun), DataSymbols.kCTFontAttributeName, featured);
            CF.Release(featured);
        }

        return copy;
    }

    /// <summary>The number of faces registered, including fallback faces found while shaping.</summary>
    internal int FontCount => _fonts.Count;

    /// <summary>Whether a face draws colour glyphs, which <see cref="RasterizeColorGlyph"/> draws.</summary>
    internal bool IsColorFont(FontId font) => _fonts.IsColor(font);

    /// <summary>The PostScript name of a face. Allocates; for diagnostics and tests.</summary>
    internal string GetPostScriptName(FontId font) => _fonts.PostScriptName(font);

    /// <summary>The Core Text font for a face at a size. Borrowed; for tests that draw reference images.</summary>
    internal void* GetCoreTextFont(FontId font, float size) => _fonts.GetSized(font, size).Font;

    /// <inheritdoc/>
    /// <remarks>
    /// Core Text makes a descriptor for each face (<c>CTFontManagerCreateFontDescriptorsFromData</c>); they take part in
    /// no system matching and are not registered, so the table matches their families first, by name, then slant, then
    /// weight class. Fallback for characters the font lacks is Core Text's cascade for that font.
    /// </remarks>
    /// <exception cref="ArgumentException">The data is not a font Core Text can read.</exception>
    public void AddFont(ReadOnlySpan<byte> data)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        using var pool = AutoreleasePool.Push();
        _fonts.AddFont(data);
    }

    /// <inheritdoc/>
    public FontId ResolveFont(in FontDescriptor descriptor)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        using var pool = AutoreleasePool.Push();
        return _fonts.Resolve(descriptor);
    }

    /// <inheritdoc/>
    public bool HasFamily(string family)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(family);
        using var pool = AutoreleasePool.Push();
        return _fonts.HasFamily(family);
    }

    /// <summary>
    /// Shapes a whole line in one <c>CTLine</c>, with Core Text's own bidirectional reordering and a paragraph
    /// direction taken from the first strong character. Not part of <see cref="ITextSystem"/>: the core lays text out
    /// with <see cref="ShapeRun"/>; this remains for tests and diagnostics that compare with Core Text's own layout.
    /// </summary>
    /// <param name="text">The text. Line breaks in it are not interpreted.</param>
    /// <param name="font">The requested font.</param>
    /// <param name="size">The font size, in logical pixels.</param>
    /// <exception cref="ArgumentOutOfRangeException">The font is not from this text system, or the size is not positive and finite.</exception>
    public ShapedLine ShapeLine(ReadOnlySpan<char> text, FontId font, float size)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ValidatePositive(size, nameof(size));
        using var pool = AutoreleasePool.Push();
        SizedFont sized = _fonts.GetSized(font, size);
        float fontAscent = (float)CoreText.CTFontGetAscent(sized.Font);
        float fontDescent = (float)CoreText.CTFontGetDescent(sized.Font);
        if (text.IsEmpty)
        {
            return new ShapedLine([], 0, fontAscent, fontDescent);
        }

        void* str = CF.CreateString(text);
        void* attributed = CF.CFAttributedStringCreate(null, str, sized.Attributes);
        void* line = CoreText.CTLineCreateWithAttributedString(attributed);
        try
        {
            double ascent, descent, leading;
            double width = CoreText.CTLineGetTypographicBounds(line, &ascent, &descent, &leading);
            var glyphs = new ShapedGlyph[CoreText.CTLineGetGlyphCount(line)];

            void* runs = CoreText.CTLineGetGlyphRuns(line);
            nint runCount = CF.CFArrayGetCount(runs);
            int next = 0;
            for (nint r = 0; r < runCount; r++)
            {
                void* run = CF.CFArrayGetValueAtIndex(runs, r);
                next = ReadRun(run, font, sized.Font, glyphs, next);
            }

            return new ShapedLine(glyphs, (float)width, Math.Max((float)ascent, fontAscent), Math.Max((float)descent, fontDescent));
        }
        finally
        {
            CF.Release(line);
            CF.Release(attributed);
            CF.Release(str);
        }
    }

    /// <inheritdoc/>
    /// <remarks>The level of font smoothing Core Graphics draws the colour with (<see cref="GlyphRendering.ToneOf"/>).</remarks>
    public int GetGlyphTone(Color foreground) => GlyphRendering.ToneOf(foreground);

    /// <inheritdoc/>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The font is not from this text system, the size or scale is not positive and finite, or the
    /// subpixel offset is not a number.
    /// </exception>
    public GlyphBitmap RasterizeGlyph(FontId font, ushort glyph, float size, float scale, float subpixelX, float subpixelY, int tone)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ValidatePositive(size, nameof(size));
        ValidatePositive(scale, nameof(scale));
        if (float.IsNaN(subpixelX))
        {
            throw new ArgumentOutOfRangeException(nameof(subpixelX), subpixelX, "The subpixel offset must be a number.");
        }

        if (float.IsNaN(subpixelY))
        {
            throw new ArgumentOutOfRangeException(nameof(subpixelY), subpixelY, "The subpixel offset must be a number.");
        }

        if (_fonts.IsColor(font))
        {
            return GlyphBitmap.ColorGlyph;
        }

        using var pool = AutoreleasePool.Push();
        SizedFont sized = _fonts.GetSized(font, size);
        return _rasterizer.Rasterize(sized.Font, glyph, scale, Math.Clamp(subpixelX, 0f, LargestBelowOne), Math.Clamp(subpixelY, 0f, LargestBelowOne), tone);
    }

    /// <inheritdoc/>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The font is not from this text system, the size or scale is not positive and finite, or the
    /// subpixel offset is not a number.
    /// </exception>
    public ColorGlyphBitmap RasterizeColorGlyph(FontId font, ushort glyph, float size, float scale, float subpixelX, float subpixelY, Color foreground)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ValidatePositive(size, nameof(size));
        ValidatePositive(scale, nameof(scale));
        if (float.IsNaN(subpixelX))
        {
            throw new ArgumentOutOfRangeException(nameof(subpixelX), subpixelX, "The subpixel offset must be a number.");
        }

        if (float.IsNaN(subpixelY))
        {
            throw new ArgumentOutOfRangeException(nameof(subpixelY), subpixelY, "The subpixel offset must be a number.");
        }

        using var pool = AutoreleasePool.Push();
        SizedFont sized = _fonts.GetSized(font, size);
        return (_colorRasterizer ??= new ColorGlyphRasterizer()).Rasterize(
            sized.Font, glyph, scale, Math.Clamp(subpixelX, 0f, LargestBelowOne), Math.Clamp(subpixelY, 0f, LargestBelowOne), foreground);
    }

    /// <inheritdoc/>
    /// <remarks>The outline is Core Text's (<c>CTFontCreatePathForGlyph</c>) of the face at the size.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The font is not from this text system, or the size is not positive and finite.</exception>
    public bool AppendGlyphOutline(FontId font, ushort glyph, float size, PathBuilder path, in Matrix3x2 transform)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ValidatePositive(size, nameof(size));
        ArgumentNullException.ThrowIfNull(path);
        if (_fonts.IsColor(font))
        {
            return false;
        }

        using var pool = AutoreleasePool.Push();
        SizedFont sized = _fonts.GetSized(font, size);
        var flip = new CGAffineTransform { A = 1, D = -1 }; // Core Text's y up to the glyph's y down.
        void* outline = CoreText.CTFontCreatePathForGlyph(sized.Font, glyph, &flip);
        if (outline == null)
        {
            return true; // A glyph without ink; a face's bitmap glyphs are its colour ones.
        }

        GlyphPathSink sink = _pathSink ??= new GlyphPathSink();
        sink.Begin(path, transform);
        try
        {
            CoreGraphics.CGPathApply(outline, (void*)GCHandle.ToIntPtr(sink.Handle), &GlyphPathSink.Apply);
            sink.End();
        }
        finally
        {
            sink.Clear();
            CoreGraphics.CGPathRelease(outline);
        }

        return true;
    }

    /// <summary>
    /// Appends a <c>CGPath</c>'s elements to a path through a transform, closing every contour. The callback catches
    /// what the path throws (a coordinate that is not finite) and <see cref="End"/> throws it, so that nothing unwinds
    /// into Core Graphics.
    /// </summary>
    private sealed class GlyphPathSink
    {
        private PathBuilder? _path;
        private Matrix3x2 _transform;
        private bool _open;
        private ExceptionDispatchInfo? _failure;

        public GlyphPathSink() => Handle = GCHandle.Alloc(this);

        public GCHandle Handle { get; }

        public void Begin(PathBuilder path, Matrix3x2 transform)
        {
            _path = path;
            _transform = transform;
            _open = false;
            _failure = null;
        }

        /// <summary>Closes the last contour and throws what the callback caught.</summary>
        public void End()
        {
            _failure?.Throw();
            if (_open)
            {
                _path!.Close();
            }
        }

        public void Clear()
        {
            _path = null;
            _failure = null;
        }

        private Vector2 Map(CGPoint p) => Vector2.Transform(new Vector2((float)p.X, (float)p.Y), _transform);

        [UnmanagedCallersOnly]
        public static void Apply(void* info, CGPathElement* element)
        {
            var sink = Unsafe.As<GlyphPathSink>(GCHandle.FromIntPtr((nint)info).Target!);
            if (sink._failure is not null)
            {
                return;
            }

            try
            {
                PathBuilder path = sink._path!;
                CGPoint* p = element->Points;
                switch (element->Type)
                {
                    case CoreGraphics.kCGPathElementMoveToPoint:
                        if (sink._open)
                        {
                            path.Close();
                        }

                        Vector2 m = sink.Map(p[0]);
                        path.MoveTo(m.X, m.Y);
                        sink._open = true;
                        break;
                    case CoreGraphics.kCGPathElementAddLineToPoint:
                        Vector2 l = sink.Map(p[0]);
                        path.LineTo(l.X, l.Y);
                        sink._open = true;
                        break;
                    case CoreGraphics.kCGPathElementAddQuadCurveToPoint:
                        Vector2 qc = sink.Map(p[0]), q = sink.Map(p[1]);
                        path.QuadTo(qc.X, qc.Y, q.X, q.Y);
                        sink._open = true;
                        break;
                    case CoreGraphics.kCGPathElementAddCurveToPoint:
                        Vector2 c1 = sink.Map(p[0]), c2 = sink.Map(p[1]), c = sink.Map(p[2]);
                        path.CubicTo(c1.X, c1.Y, c2.X, c2.Y, c.X, c.Y);
                        sink._open = true;
                        break;
                    case CoreGraphics.kCGPathElementCloseSubpath:
                        if (sink._open)
                        {
                            path.Close();
                        }

                        sink._open = false;
                        break;
                }
            }
            catch (Exception e)
            {
                sink._failure = ExceptionDispatchInfo.Capture(e);
            }
        }
    }

    /// <summary>Releases every Core Text and Core Graphics object the text system holds.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _rasterizer.Dispose();
        _colorRasterizer?.Dispose();
        _pathSink?.Handle.Free();
        _fonts.Dispose();
        CF.Release(_leftToRightOptions);
        CF.Release(_rightToLeftOptions);
        _leftToRightOptions = _rightToLeftOptions = null;
    }

    /// <summary>Appends one run's glyphs to <paramref name="glyphs"/> from index <paramref name="start"/>.</summary>
    private int ReadRun(void* run, FontId requested, void* requestedSized, ShapedGlyph[] glyphs, int start)
    {
        // The runs' glyph counts sum to the line's; the bound only keeps a broken invariant from overrunning.
        int count = Math.Min((int)CoreText.CTRunGetGlyphCount(run), glyphs.Length - start);
        if (count <= 0)
        {
            return start;
        }

        void* runFont = CF.CFDictionaryGetValue(CoreText.CTRunGetAttributes(run), DataSymbols.kCTFontAttributeName);
        FontId face = _fonts.MapRunFont(runFont, requested, requestedSized);

        if (_glyphScratch.Length < count)
        {
            int capacity = Math.Max(count, _glyphScratch.Length * 2);
            _glyphScratch = new ushort[capacity];
            _positionScratch = new CGPoint[capacity];
            _indexScratch = new nint[capacity];
        }

        fixed (ushort* glyphScratch = _glyphScratch)
        fixed (CGPoint* positionScratch = _positionScratch)
        fixed (nint* indexScratch = _indexScratch)
        {
            // The direct pointers are available only when Core Text happens to store the run that way.
            var all = new CFRange(0, 0);
            ushort* ids = CoreText.CTRunGetGlyphsPtr(run);
            if (ids == null)
            {
                CoreText.CTRunGetGlyphs(run, all, glyphScratch);
                ids = glyphScratch;
            }

            CGPoint* positions = CoreText.CTRunGetPositionsPtr(run);
            if (positions == null)
            {
                CoreText.CTRunGetPositions(run, all, positionScratch);
                positions = positionScratch;
            }

            nint* indices = CoreText.CTRunGetStringIndicesPtr(run);
            if (indices == null)
            {
                CoreText.CTRunGetStringIndices(run, all, indexScratch);
                indices = indexScratch;
            }

            // Core Text positions are y-up from the baseline; the contract is y-down.
            for (int i = 0; i < count; i++)
            {
                ref ShapedGlyph g = ref glyphs[start + i];
                g.Font = face;
                g.Glyph = ids[i];
                g.X = (float)positions[i].X;
                g.Y = (float)-positions[i].Y;
                g.Cluster = (int)indices[i];
            }
        }

        return start + count;
    }

    private static void ValidatePositive(float value, string name)
    {
        if (!(value > 0 && float.IsFinite(value)))
        {
            throw new ArgumentOutOfRangeException(name, value, "Must be positive and finite.");
        }
    }
}
