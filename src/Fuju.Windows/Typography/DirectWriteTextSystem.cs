using System.Buffers;
using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.InteropServices;
using Fuju.Typography;
using Fuju.Windows.Interop;
using Fuju.Windows.Typography.Interop;

namespace Fuju.Windows.Typography;

/// <summary>
/// The Windows text system: font matching, shaping and glyph rasterisation on DirectWrite.
/// </summary>
/// <remarks>
/// <para>
/// <b>Fonts.</b> <see cref="ResolveFont"/> matches a family by name in the system font collection, then the weight
/// and slant within it (<c>IDWriteFontFamily::GetFirstMatchingFont</c>, which synthesises bold or oblique where the
/// family has no such face, as every DirectWrite and GDI application does). A missing family, or a null or empty
/// one, selects the system interface font with the requested weight and slant. The system interface font is the
/// one Windows reports for message boxes and dialogs (<c>SystemParametersInfo(SPI_GETNONCLIENTMETRICS)</c>,
/// <c>lfMessageFont</c>, mapped to a DirectWrite family through <c>IDWriteGdiInterop::CreateFontFromLOGFONT</c>),
/// the same source Qt and Chromium use: "Segoe UI" on English Windows 11, "Microsoft YaHei UI" when the display
/// language is Simplified Chinese. A weight of zero or less means 400, because <c>new FontDescriptor()</c> is
/// <c>default</c> and carries weight 0; weights are clamped to 1 to 999, DirectWrite's scale. Ids are indices into a
/// table owned by this instance; id 0 is always the regular system font, so <c>default(FontId)</c> is usable.
/// Fallback faces chosen by DirectWrite during shaping are added to the same table, and two descriptors that select
/// the same face share an id. See <see cref="FontTable"/> for what makes two faces the same.
/// </para>
/// <para>
/// <b>Shaping.</b> <see cref="ShapeRun"/> lays out the run alone in one <c>IDWriteTextLayout</c> whose reading
/// direction is the run's, drawn through a text renderer that only collects glyph runs. The core has already resolved
/// the run's bidirectional level, so DirectWrite's own bidirectional pass gives every character the run's direction;
/// within the run DirectWrite performs script itemisation, font fallback (the system fallback, steered by the user's
/// default locale), ligatures and kerning. Text outside the run is not used as context. Advances are natural
/// (unhinted) and positions unsnapped. Glyphs are returned in visual (left-to-right) order; positions are in logical
/// pixels from the run's left edge, y down from the baseline. Line breaks are not interpreted: CR, LF, VT, FF, NEL, LS
/// and PS are shaped as U+2060 WORD JOINER, which keeps the text whole and leaves every cluster index unchanged.
/// <see cref="ShapeLine"/>, which is kept for tests and diagnostics and is not part of the contract, shapes a whole
/// line with DirectWrite's own bidirectional reordering and the paragraph direction of the first strong character, as
/// on macOS (see <see cref="ParagraphDirection"/>); its <see cref="ShapedLine.Ascent"/> and
/// <see cref="ShapedLine.Descent"/> are the largest of the fonts' ascents and descents on the line (from each face's
/// metrics at its run's em size), and never less than those of the requested font, so an empty line keeps the font's
/// height.
/// </para>
/// <para>
/// <b>Rasterisation and the subpixel convention.</b> For a glyph whose origin falls at the device position
/// <c>(X, Y)</c>, y down, call <see cref="RasterizeGlyph"/> with <c>subpixelX = X - floor(X)</c> and
/// <c>subpixelY = Y - floor(Y)</c>, and place the mask's left edge at <c>floor(X) + Left</c> and its top edge at
/// <c>floor(Y) + Top</c>. Masks are tight: their first and last rows and columns contain ink. Offsets outside [0, 1)
/// are clamped. See <see cref="GlyphRendering"/> for the rendering mode, grid fitting, anti-aliasing, gamma and
/// contrast.
/// </para>
/// <para>
/// <b>Colour glyphs.</b> A glyph of a face with colour glyphs (Segoe UI Emoji) that has a colour representation
/// (COLRv1 paint graph, COLRv0 layers, SVG or bitmaps), as the face's paint reader or <c>TranslateColorGlyphRun</c> reports it,
/// is a colour glyph: <see cref="RasterizeGlyph"/> returns <see cref="GlyphBitmap.ColorGlyph"/> and
/// <see cref="RasterizeColorGlyph"/> draws it with Direct2D's colour-font renderer (see
/// <see cref="ColorGlyphRasterizer"/>). Glyphs of a colour face that are plain outlines (text-presentation symbols)
/// are rasterised as masks. Faces without colour glyphs pay one flag test. Where Direct2D cannot draw COLRv1 paint
/// graphs (Windows 10), only the older colour formats count, and a glyph that has only a paint graph is rasterised as
/// a mask of its outline.
/// </para>
/// <para>
/// <b>Resources.</b> COM references obtained during a call are released before it returns. The factory (shared),
/// the system font collection, faces, text formats, the rendering parameters and the rasteriser's buffer are kept
/// and released by <see cref="Dispose"/>. Apart from the results the contract requires (the
/// <see cref="ShapedLine"/> and its glyph array, the coverage array), calls do not allocate managed memory once warm.
/// </para>
/// <para>Not thread-safe: use one instance from the UI thread only.</para>
/// </remarks>
public sealed unsafe class DirectWriteTextSystem : ITextSystem, IDisposable
{
    private const float LargestBelowOne = 0.99999994f;

    /// <summary>What shaping replaces line-breaking characters with.</summary>
    private const char WordJoiner = '\u2060';

    /// <summary>LEFT-TO-RIGHT OVERRIDE, put in front of a run shaped left to right.</summary>
    private const char LeftToRightOverride = '\u202d';

    /// <summary>RIGHT-TO-LEFT OVERRIDE, put in front of a run shaped right to left.</summary>
    private const char RightToLeftOverride = '\u202e';

    private static readonly SearchValues<char> s_lineBreaks = SearchValues.Create("\r\n\u000B\u000C\u0085\u2028\u2029");

    private DWriteFactory* _factory;
    private readonly bool _factory8;
    private readonly bool _withoutDeviceContext7;
    private IDWriteFontCollection* _collection;
    private IDWriteFactory5* _factory5;                 // Only once an application's font is added.
    private IDWriteInMemoryFontFileLoader* _memoryLoader;
    private nint[]? _appFiles;                          // IDWriteFontFile*, one per added font; made on first use.
    private int _appFileCount;
    private void* _renderer;
    private readonly FontTable _fonts;
    private readonly GlyphRendering _rendering;
    private readonly GlyphRasterizer _rasterizer;
    private GeometrySink? _geometrySink; // Made on the first AppendGlyphOutline.
    private ColorGlyphRasterizer? _colorRasterizer;
    private ColorGlyphQueue? _colorQueue; // Made when a frame has more than one new colour glyph.
    private readonly LineShaper _shaper;
    private GCHandle _shaperHandle;
    private readonly Dictionary<FontFeatures, nint> _typographies = [];  // IDWriteTypography*, one per feature set
    private char[] _textScratch = new char[256];
    private bool _disposed;

    /// <summary>Creates a text system with only the system font registered.</summary>
    /// <exception cref="COMException">DirectWrite could not be initialised.</exception>
    public DirectWriteTextSystem()
        : this(withoutFactory8: false, withoutDeviceContext7: false)
    {
    }

    /// <summary>Creates a text system that takes the routes of a system without some of Windows 11's interfaces, for tests.</summary>
    /// <param name="withoutFactory8">Uses <c>IDWriteFactory4</c> as where the system has no <c>IDWriteFactory8</c>.</param>
    /// <param name="withoutDeviceContext7">Draws colour glyphs as where the system has no <c>ID2D1DeviceContext7</c>.</param>
    internal DirectWriteTextSystem(bool withoutFactory8, bool withoutDeviceContext7)
    {
        _withoutDeviceContext7 = withoutDeviceContext7;
        try
        {
            // IDWriteFactory8 is Windows 11's; its TranslateColorGlyphRun is the one that knows COLRv1 paint graphs.
            // Without it (Windows 10) the factory is asked as IDWriteFactory4, the newest interface whose methods the
            // text system calls otherwise: everything but colour glyph translation is the same call on either.
            DWriteFactory* factory = null;
            Guid iid = Iids.IDWriteFactory8;
            int hr = withoutFactory8 ? DW.E_NOINTERFACE : DWrite.DWriteCreateFactory(DW.DWRITE_FACTORY_TYPE_SHARED, &iid, (void**)&factory);
            _factory8 = hr >= 0;
            if (!_factory8)
            {
                iid = Iids.IDWriteFactory4;
                Com.Check(DWrite.DWriteCreateFactory(DW.DWRITE_FACTORY_TYPE_SHARED, &iid, (void**)&factory), "DWriteCreateFactory(IDWriteFactory4)");
            }

            _factory = factory;

            IDWriteFontCollection* collection;
            Com.Check(factory->GetSystemFontCollection(&collection, 0), "IDWriteFactory::GetSystemFontCollection");
            _collection = collection;

            void* renderingParams;
            Com.Check(factory->CreateRenderingParams(&renderingParams), "IDWriteFactory::CreateRenderingParams");
            var renderingParams1 = (IDWriteRenderingParams1*)Com.Query(renderingParams, Iids.IDWriteRenderingParams1);
            Com.Release(renderingParams);
            if (renderingParams1 == null)
            {
                throw new COMException("The rendering parameters do not implement IDWriteRenderingParams1.", DW.E_NOINTERFACE);
            }

            _rendering = new GlyphRendering(renderingParams1);
            Com.Release(renderingParams1);
            _rasterizer = new GlyphRasterizer(factory);
            _fonts = new FontTable(factory, collection, CreateSystemFamily(factory, collection), UserLocale());
            _shaper = new LineShaper(_fonts);
            _shaperHandle = GCHandle.Alloc(_shaper);
            _renderer = TextRenderer.Create();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>The number of faces registered, including fallback faces found while shaping.</summary>
    internal int FontCount => _fonts.Count;

    /// <summary>The family name of the system interface font, as the system reports it.</summary>
    internal string SystemFamilyName => _fonts.SystemFamilyName;

    /// <summary>The rendering decisions, for tests that draw reference images.</summary>
    internal GlyphRendering Rendering => _rendering;

    /// <summary>The rasteriser, for tests that draw reference images.</summary>
    internal GlyphRasterizer Rasterizer => _rasterizer;

    /// <summary>
    /// Whether <see cref="RasterizeColorGlyphAsync"/> draws glyphs on another thread: for the windows of an application,
    /// whose frames follow one another. Elsewhere (a test comparing pictures) every frame has all its glyphs.
    /// </summary>
    internal bool DrawsColorGlyphsInBackground { get; init; }

    /// <summary>Whether a face has colour glyphs, which <see cref="RasterizeColorGlyph"/> draws.</summary>
    internal bool IsColorFont(FontId font) => _fonts.FaceAt(font).IsColor;

    /// <summary>The face's <c>DWRITE_FONT_SIMULATIONS</c> flags.</summary>
    internal int GetSimulations(FontId font) => _fonts.FaceAt(font).Simulations;

    /// <summary>The face's em scale relative to the shaping size; 1 except for scaled fallback faces.</summary>
    internal float GetEmScale(FontId font) => _fonts.FaceAt(font).Scale;

    /// <summary>The face (borrowed), for tests.</summary>
    internal IDWriteFontFace5* GetFontFace(FontId font) => _fonts.FaceAt(font).FontFace;

    /// <summary>The face's PostScript name, or its full name if it has none. Allocates; for diagnostics and tests.</summary>
    internal string GetPostScriptName(FontId font)
    {
        IDWriteFontFace5* face = _fonts.FaceAt(font).FontFace;
        foreach (int id in (ReadOnlySpan<int>)[DW.DWRITE_INFORMATIONAL_STRING_POSTSCRIPT_NAME, DW.DWRITE_INFORMATIONAL_STRING_FULL_NAME])
        {
            IDWriteLocalizedStrings* strings = null;
            int exists = 0;
            if (face->GetInformationalStrings(id, &strings, &exists) >= 0 && exists != 0 && strings != null)
            {
                string name = strings->GetPreferredString();
                Com.Release(strings);
                return name;
            }

            Com.Release(strings);
        }

        return string.Empty;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The data goes to DirectWrite's in-memory font file loader (<c>IDWriteFactory5::CreateInMemoryFontFileLoader</c>,
    /// which copies it), and the table then matches families in a collection made from a font set of the application's
    /// files followed by the system's (<c>IDWriteFontSetBuilder1</c>, <c>CreateFontCollectionFromFontSet</c>), so an
    /// application's family is found first and fallback is the system's as before. Nothing is installed.
    /// </remarks>
    /// <exception cref="ArgumentException">DirectWrite cannot read the data as a font.</exception>
    public void AddFont(ReadOnlySpan<byte> data)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        FontFaceInfo[] faces = FontFaceInfo.Read(data);
        if (_factory5 == null)
        {
            _factory5 = (IDWriteFactory5*)Com.Query(_factory, Iids.IDWriteFactory5);
            if (_factory5 == null)
            {
                throw new COMException("DirectWrite does not implement IDWriteFactory5.", DW.E_NOINTERFACE);
            }

            IDWriteInMemoryFontFileLoader* loader;
            Com.Check(_factory5->CreateInMemoryFontFileLoader(&loader), "IDWriteFactory5::CreateInMemoryFontFileLoader");
            _memoryLoader = loader;
            Com.Check(_factory5->RegisterFontFileLoader(loader), "IDWriteFactory::RegisterFontFileLoader");
        }

        void* file;
        fixed (byte* p = data)
        {
            Com.Check(_memoryLoader->CreateInMemoryFontFileReference(_factory, p, (uint)data.Length, null, &file),
                "IDWriteInMemoryFontFileLoader::CreateInMemoryFontFileReference");
        }

        _appFiles ??= new nint[2];
        if (_appFileCount == _appFiles.Length)
        {
            Array.Resize(ref _appFiles, _appFileCount * 2);
        }

        _appFiles[_appFileCount++] = (nint)file;
        IDWriteFontCollection* collection;
        try
        {
            collection = CreateCollection();
        }
        catch (COMException e)
        {
            _appFileCount--;
            Com.Release(file);
            throw new ArgumentException("DirectWrite cannot read the font: " + e.Message, nameof(data), e);
        }

        Com.Release(ref _collection);
        _collection = collection;
        _fonts.SetCollection(collection);
        _fonts.AddAppFaces(faces);
    }

    /// <summary>A collection of the application's font files, then the system's fonts (+1).</summary>
    private IDWriteFontCollection* CreateCollection()
    {
        IDWriteFontSetBuilder1* builder;
        Com.Check(_factory5->CreateFontSetBuilder(&builder), "IDWriteFactory5::CreateFontSetBuilder");
        void* system = null;
        void* set = null;
        try
        {
            for (int i = 0; i < _appFileCount; i++)
            {
                Com.Check(builder->AddFontFile((void*)_appFiles![i]), "IDWriteFontSetBuilder1::AddFontFile");
            }

            Com.Check(_factory5->GetSystemFontSet(&system), "IDWriteFactory3::GetSystemFontSet");
            Com.Check(builder->AddFontSet(system), "IDWriteFontSetBuilder::AddFontSet");
            Com.Check(builder->CreateFontSet(&set), "IDWriteFontSetBuilder::CreateFontSet");
            IDWriteFontCollection* collection;
            Com.Check(_factory5->CreateFontCollectionFromFontSet(set, &collection), "IDWriteFactory3::CreateFontCollectionFromFontSet");
            return collection;
        }
        finally
        {
            Com.Release(set);
            Com.Release(system);
            Com.Release(builder);
        }
    }

    /// <inheritdoc/>
    public FontId ResolveFont(in FontDescriptor descriptor)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return _fonts.Resolve(descriptor);
    }

    /// <inheritdoc/>
    public bool HasFamily(string family)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(family);
        return _fonts.HasFamily(family);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// From the face's <c>DWRITE_FONT_METRICS</c> at the run's em size (the size times the face's em scale, which
    /// is not one only for scaled fallback faces).
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The font is not from this text system, or the size is not positive and finite.</exception>
    public FontMetrics GetFontMetrics(FontId font, float size)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ValidatePositive(size, nameof(size));
        ref FontTable.Face face = ref _fonts.FaceAt(font);
        DWRITE_FONT_METRICS metrics;
        face.FontFace->GetMetrics(&metrics);
        float unit = size * face.Scale / metrics.DesignUnitsPerEm;
        float underline = Math.Max(metrics.UnderlineThickness * unit, 0.5f);
        float strike = Math.Max(metrics.StrikethroughThickness * unit, 0.5f);
        return new FontMetrics(
            metrics.Ascent * unit,
            metrics.Descent * unit,
            Math.Max(0, metrics.LineGap * unit),
            -metrics.UnderlinePosition * unit + underline / 2,
            underline,
            metrics.StrikethroughPosition * unit - strike / 2,
            strike)
        {
            CapHeight = metrics.CapHeight * unit,
            XHeight = metrics.XHeight * unit,
        };
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The run is laid out on its own by an <c>IDWriteTextLayout</c> whose reading direction is the run's. A run the
    /// core sends has a single resolved level, so DirectWrite's own bidirectional pass over it with that base
    /// direction gives every character the run's direction. DirectWrite itemises scripts and falls back to other faces
    /// itself (the system fallback, steered by the locale: the run's language when it has one, set with
    /// <c>SetLocaleName</c>, else the user's). Context outside the run is not used.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The run lies outside the text, the font is not from this text system, or the size is not positive and finite.</exception>
    public void ShapeRun(ReadOnlySpan<char> text, in ShapingRun run, GlyphBuffer output)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(output);
        ValidatePositive(run.Size, nameof(run));
        if ((uint)run.Start > (uint)text.Length || (uint)run.Length > (uint)(text.Length - run.Start))
        {
            throw new ArgumentOutOfRangeException(nameof(run), "The run lies outside the text.");
        }

        if (run.Length == 0)
        {
            output.EndRun(0);
            return;
        }

        ref FontTable.Face face = ref _fonts.FaceAt(run.Font);
        float em = run.Size * face.Scale;
        _shaper.Begin(run.Size, face.Ascent * em, face.Descent * em);
        DrawLayout(text.Slice(run.Start, run.Length), run.Font, run.Size, _shaper, GCHandle.ToIntPtr(_shaperHandle), run.IsRightToLeft ? 1 : 0, run.Language, run.Features);
        _shaper.FinishInto(output, run.Start - 1, skipBelow: 1);
    }

    /// <summary>
    /// Shapes a whole line in one <c>IDWriteTextLayout</c>, with DirectWrite's own bidirectional reordering and a
    /// paragraph direction taken from the first strong character. Not part of <see cref="ITextSystem"/>: the core lays
    /// text out with <see cref="ShapeRun"/>; this remains for tests and diagnostics.
    /// </summary>
    /// <param name="text">The text. Line breaks in it are not interpreted.</param>
    /// <param name="font">The requested font.</param>
    /// <param name="size">The font size, in logical pixels.</param>
    /// <exception cref="ArgumentOutOfRangeException">The font is not from this text system, or the size is not positive and finite.</exception>
    public ShapedLine ShapeLine(ReadOnlySpan<char> text, FontId font, float size)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ValidatePositive(size, nameof(size));
        ref FontTable.Face face = ref _fonts.FaceAt(font);
        float em = size * face.Scale;
        float fontAscent = face.Ascent * em;
        float fontDescent = face.Descent * em;
        if (text.IsEmpty)
        {
            return new ShapedLine([], 0, fontAscent, fontDescent);
        }

        _shaper.Begin(size, fontAscent, fontDescent);
        DrawLayout(text, font, size, _shaper, GCHandle.ToIntPtr(_shaperHandle));
        return _shaper.Finish();
    }

    /// <inheritdoc/>
    public GlyphCorrection GlyphCorrection => _rendering.Correction;

    /// <inheritdoc/>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The font is not from this text system, the size or scale is not positive and finite, or the subpixel offset
    /// is not a number.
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

        ref FontTable.Face face = ref _fonts.FaceAt(font);
        float em = size * scale * face.Scale;
        if (!float.IsFinite(em))
        {
            throw new ArgumentOutOfRangeException(nameof(scale), scale, "The device size is not finite.");
        }

        if (face.IsColor && ColorRasterizer.IsColorGlyph(face.FontFace, font.Value, glyph, em))
        {
            return GlyphBitmap.ColorGlyph;
        }

        return _rasterizer.Rasterize(face.FontFace, glyph, em, Math.Clamp(subpixelX, 0f, LargestBelowOne), Math.Clamp(subpixelY, 0f, LargestBelowOne));
    }

    /// <inheritdoc/>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The font is not from this text system, the size or scale is not positive and finite, or the subpixel offset
    /// is not a number.
    /// </exception>
    public ColorGlyphBitmap RasterizeColorGlyph(FontId font, ushort glyph, float size, float scale, float subpixelX, float subpixelY, Color foreground)
    {
        IDWriteFontFace5* face = ColorFace(font, size, scale, subpixelX, subpixelY, out float em);
        return ColorRasterizer.Rasterize(face, font.Value, glyph, em, Math.Clamp(subpixelX, 0f, LargestBelowOne), Math.Clamp(subpixelY, 0f, LargestBelowOne), foreground);
    }

    /// <inheritdoc/>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The font is not from this text system, the size or scale is not positive and finite, or the subpixel offset
    /// is not a number.
    /// </exception>
    public Task<ColorGlyphBitmap>? RasterizeColorGlyphAsync(FontId font, ushort glyph, float size, float scale, float subpixelX, float subpixelY, Color foreground)
    {
        IDWriteFontFace5* face = ColorFace(font, size, scale, subpixelX, subpixelY, out float em);
        if (!DrawsColorGlyphsInBackground)
            return null;
        _colorQueue ??= new ColorGlyphQueue(new ColorGlyphRasterizer(_factory, _factory8, _rendering, _withoutDeviceContext7));
        return _colorQueue.Rasterize(face, font.Value, glyph, em, Math.Clamp(subpixelX, 0f, LargestBelowOne), Math.Clamp(subpixelY, 0f, LargestBelowOne), foreground);
    }

    /// <summary>The face a colour glyph is rasterised from (borrowed, the font table's until it is disposed) and its em size in device pixels.</summary>
    private IDWriteFontFace5* ColorFace(FontId font, float size, float scale, float subpixelX, float subpixelY, out float em)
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

        ref FontTable.Face face = ref _fonts.FaceAt(font);
        em = size * scale * face.Scale;
        if (!float.IsFinite(em))
        {
            throw new ArgumentOutOfRangeException(nameof(scale), scale, "The device size is not finite.");
        }

        return face.FontFace;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The outline is DirectWrite's (<c>IDWriteFontFace::GetGlyphRunOutline</c>) of the face the glyph is drawn from,
    /// with its simulations: a simulated bold is emboldened and a simulated oblique slanted, as Direct2D draws them.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The font is not from this text system, or the size is not positive and finite.</exception>
    public bool AppendGlyphOutline(FontId font, ushort glyph, float size, PathBuilder path, in Matrix3x2 transform)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ValidatePositive(size, nameof(size));
        ArgumentNullException.ThrowIfNull(path);
        ref FontTable.Face face = ref _fonts.FaceAt(font);
        float em = size * face.Scale;
        if (!float.IsFinite(em))
        {
            throw new ArgumentOutOfRangeException(nameof(size), size, "The size is not finite at the face's scale.");
        }

        if (face.IsColor && ColorRasterizer.IsColorGlyph(face.FontFace, font.Value, glyph, em))
        {
            return false;
        }

        GeometrySink sink = _geometrySink ??= new GeometrySink();
        sink.Begin(path, transform);
        int result;
        try
        {
            float advance = 0;
            DWRITE_GLYPH_OFFSET offset = default;
            result = face.FontFace->GetGlyphRunOutline(em, &glyph, &advance, &offset, 1, 0, 0, sink.Native);
        }
        finally
        {
            sink.End();
        }

        Com.Check(result, "IDWriteFontFace::GetGlyphRunOutline");
        return true;
    }

    /// <summary>Releases every DirectWrite object the text system holds.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _colorQueue?.Dispose(); // First: its thread uses the factory and the faces.
        if (_shaperHandle.IsAllocated)
        {
            _shaperHandle.Free();
        }

        if (_renderer != null)
        {
            TextRenderer.Free(_renderer);
            _renderer = null;
        }

        ReleaseTypographies();
        _rasterizer?.Dispose();
        _colorRasterizer?.Dispose();
        _geometrySink?.Dispose();
        _fonts?.Dispose();
        for (int i = 0; i < _appFileCount; i++)
        {
            Com.Release((void*)_appFiles![i]);
        }

        _appFileCount = 0;
        if (_memoryLoader != null)
        {
            _factory5->UnregisterFontFileLoader(_memoryLoader);
            Com.Release(ref _memoryLoader);
        }

        Com.Release(ref _factory5);
        Com.Release(ref _collection);
        Com.Release(ref _factory);
    }

    /// <summary>
    /// Lays out a line and hands its glyph runs to a sink, exactly as shaping does: the face's text format, the size,
    /// the paragraph direction and the line-break substitution.
    /// </summary>
    /// <param name="text">The text; must not be empty.</param>
    /// <param name="font">The font.</param>
    /// <param name="size">The size, in logical pixels.</param>
    /// <param name="sink">Receives the runs.</param>
    /// <param name="handle">A <see cref="GCHandle"/> to <paramref name="sink"/>, as an integer.</param>
    /// <param name="direction">0 for left to right, 1 for right to left, -1 for the first strong character's direction.</param>
    /// <param name="language">The text's language (<see cref="ShapingRun.Language"/>), set as the layout's locale, or null for the user's.</param>
    /// <param name="features">The run's features (<see cref="ShapingRun.Features"/>), set as the layout's typography, which every face takes.</param>
    internal void DrawLayout(ReadOnlySpan<char> text, FontId font, float size, GlyphRunSink sink, nint handle, int direction = -1, string? language = null,
        FontFeatures? features = null)
    {
        ref FontTable.Face face = ref _fonts.FaceAt(font);
        IDWriteTextFormat* format = _fonts.GetFormat(ref face, size * face.Scale);
        // A forced direction is applied with a directional override in front of the text (LRO or RLO), so that
        // DirectWrite gives every character the run's direction instead of resolving it again; shaping drops the
        // override's own cluster.
        int prefix = direction < 0 ? 0 : 1;
        if (_textScratch.Length < text.Length + prefix)
        {
            _textScratch = new char[Math.Max(text.Length + prefix, _textScratch.Length * 2)];
        }

        Span<char> copy = _textScratch.AsSpan(0, text.Length + prefix);
        if (prefix != 0)
        {
            copy[0] = direction == 1 ? RightToLeftOverride : LeftToRightOverride;
        }

        text.CopyTo(copy[prefix..]);
        if (copy.ContainsAny(s_lineBreaks))
        {
            copy.ReplaceAny(s_lineBreaks, WordJoiner);
        }

        IDWriteTextLayout* layout;
        fixed (char* p = copy)
        {
            Com.Check(_factory->CreateTextLayout(p, (uint)copy.Length, format, 0, 0, &layout), "IDWriteFactory::CreateTextLayout");
        }

        try
        {
            Com.Check(layout->SetFontSize(size * face.Scale, new DWRITE_TEXT_RANGE { StartPosition = 0, Length = (uint)copy.Length }), "IDWriteTextLayout::SetFontSize");
            if (language is not null)
            {
                fixed (char* locale = language)
                {
                    Com.Check(layout->SetLocaleName(locale, new DWRITE_TEXT_RANGE { StartPosition = 0, Length = (uint)copy.Length }), "IDWriteTextLayout::SetLocaleName");
                }
            }
            if (features is not null)
            {
                Com.Check(layout->SetTypography(Typography(features), new DWRITE_TEXT_RANGE { StartPosition = 0, Length = (uint)copy.Length }), "IDWriteTextLayout::SetTypography");
            }

            if (direction < 0 ? ParagraphDirection.IsRightToLeft(text) : direction == 1)
            {
                Com.Check(layout->SetReadingDirection(DW.DWRITE_READING_DIRECTION_RIGHT_TO_LEFT), "IDWriteTextLayout::SetReadingDirection");
            }

            if (copy.ContainsAny(s_variationSelectors))
            {
                ApplyPresentation(layout, copy);
            }

            int hr = layout->Draw((void*)handle, _renderer, 0, 0);
            sink.ThrowIfFailed();
            Com.Check(hr, "IDWriteTextLayout::Draw");
        }
        finally
        {
            Com.Release(layout);
        }
    }

    /// <summary>The typography of a feature set (borrowed), made once; the cache is emptied past a bound.</summary>
    private IDWriteTypography* Typography(FontFeatures features)
    {
        if (_typographies.TryGetValue(features, out nint cached))
        {
            return (IDWriteTypography*)cached;
        }

        if (_typographies.Count >= 64)
        {
            ReleaseTypographies();
        }

        IDWriteTypography* typography;
        Com.Check(_factory->CreateTypography(&typography), "IDWriteFactory::CreateTypography");
        foreach (FontFeature setting in features.Settings)
        {
            var feature = new DWRITE_FONT_FEATURE { NameTag = BinaryPrimitives.ReverseEndianness(setting.Tag), Parameter = (uint)setting.Value };
            Com.Check(typography->AddFontFeature(feature), "IDWriteTypography::AddFontFeature");
        }

        _typographies.Add(features, (nint)typography);
        return typography;
    }

    private void ReleaseTypographies()
    {
        foreach (nint typography in _typographies.Values)
        {
            Com.Release((void*)typography);
        }

        _typographies.Clear();
    }

    private const char TextPresentation = '\uFE0E';
    private const char EmojiPresentation = '\uFE0F';
    private static readonly SearchValues<char> s_variationSelectors = SearchValues.Create([TextPresentation, EmojiPresentation]);

    /// <summary>
    /// Makes the variation selectors choose the presentation, which DirectWrite's system fallback does not: a sequence
    /// with U+FE0F (a heart, a keycap) is set in Segoe UI Emoji, whose colour glyph and keycap ligatures it then takes,
    /// and a character with U+FE0E in Segoe UI Symbol, whose outline it takes; without this the interface font's own
    /// outline keycap is used, and every heart is the colour one.
    /// </summary>
    private static void ApplyPresentation(IDWriteTextLayout* layout, ReadOnlySpan<char> text)
    {
        for (int i = 0; i < text.Length; i++)
        {
            char selector = text[i];
            if (selector is not (TextPresentation or EmojiPresentation) || i == 0)
            {
                continue;
            }

            // The base before the selector, and after it whatever the sequence goes on with: a keycap's U+20E3, skin
            // tones, tags, and further pictographs joined with U+200D.
            int start = i - (i >= 2 && char.IsSurrogatePair(text[i - 2], text[i - 1]) ? 2 : 1);
            int end = i + 1;
            while (end < text.Length)
            {
                int length = end + 1 < text.Length && char.IsSurrogatePair(text[end], text[end + 1]) ? 2 : 1;
                int c = length == 2 ? char.ConvertToUtf32(text[end], text[end + 1]) : text[end];
                if (c is 0x20E3 or 0xFE0F or 0xFE0E || c is >= 0x1F3FB and <= 0x1F3FF || c is >= 0xE0020 and <= 0xE007F)
                {
                    end += length;
                }
                else if (c == 0x200D && end + 1 < text.Length)
                {
                    int next = end + 2 < text.Length && char.IsSurrogatePair(text[end + 1], text[end + 2]) ? 2 : 1;
                    end += 1 + next;
                }
                else
                {
                    break;
                }
            }

            ReadOnlySpan<char> family = selector == EmojiPresentation ? "Segoe UI Emoji\0" : "Segoe UI Symbol\0";
            fixed (char* name = family)
            {
                Com.Check(layout->SetFontFamilyName(name, new DWRITE_TEXT_RANGE { StartPosition = (uint)start, Length = (uint)(end - start) }),
                    "IDWriteTextLayout::SetFontFamilyName");
            }

            i = end - 1;
        }
    }

    /// <summary>The colour glyph rasteriser, created with the first colour face's first glyph.</summary>
    private ColorGlyphRasterizer ColorRasterizer => _colorRasterizer ??= new ColorGlyphRasterizer(_factory, _factory8, _rendering, _withoutDeviceContext7);

    /// <summary>For tests: the HRESULT of <c>TranslateColorGlyphRun</c> for one glyph in every colour format (<c>S_OK</c> for a colour glyph, <c>DWRITE_E_NOCOLOR</c> for an outline).</summary>
    internal int TranslateColorGlyph(IDWriteFontFace5* face, ushort glyph, float emSize) =>
        ColorRasterizer.TranslateColorGlyph(face, glyph, emSize, GlyphRendering.ColorGlyphImageFormats | DW.DWRITE_GLYPH_IMAGE_FORMATS_COLR_PAINT_TREE);

    /// <summary>The family of the system's message font (+1). Falls back to Segoe UI if the system reports none.</summary>
    private static IDWriteFontFamily* CreateSystemFamily(DWriteFactory* factory, IDWriteFontCollection* collection)
    {
        NONCLIENTMETRICSW metrics = default;
        metrics.Size = (uint)sizeof(NONCLIENTMETRICSW);
        IDWriteFontFamily* family = null;
        if (User32.SystemParametersInfoW(DW.SPI_GETNONCLIENTMETRICS, metrics.Size, &metrics, 0) != 0)
        {
            IDWriteGdiInterop* interop;
            Com.Check(factory->GetGdiInterop(&interop), "IDWriteFactory::GetGdiInterop");
            IDWriteFont* font = null;
            if (interop->CreateFontFromLOGFONT(&metrics.MessageFont, &font) >= 0 && font != null)
            {
                font->GetFontFamily(&family);
                Com.Release(font);
            }

            Com.Release(interop);
        }

        if (family != null)
        {
            return family;
        }

        // Not expected on a desktop session; the documented interface font of Windows is the last resort.
        uint index;
        int exists;
        fixed (char* name = "Segoe UI")
        {
            Com.Check(collection->FindFamilyName(name, &index, &exists), "IDWriteFontCollection::FindFamilyName");
        }

        Com.Check(collection->GetFontFamily(exists != 0 ? index : 0, &family), "IDWriteFontCollection::GetFontFamily");
        return family;
    }

    /// <summary>The user's default locale name, such as "zh-CN", or "en-US" if there is none.</summary>
    private static string UserLocale()
    {
        char* buffer = stackalloc char[DW.LOCALE_NAME_MAX_LENGTH];
        int length = Kernel32.GetUserDefaultLocaleName(buffer, DW.LOCALE_NAME_MAX_LENGTH);
        return length > 1 ? new string(buffer, 0, length - 1) : "en-US";
    }

    private static void ValidatePositive(float value, string name)
    {
        if (!(value > 0 && float.IsFinite(value)))
        {
            throw new ArgumentOutOfRangeException(name, value, "Must be positive and finite.");
        }
    }
}
