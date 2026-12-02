using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Fuju.Linux.Typography.Interop;
using Fuju.Typography;
using Fuju.Typography.Rasterization;
using Fuju.Typography.Unicode;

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
/// <b>Shaping.</b> <see cref="ShapeRun"/> itemises the run by script (<see cref="ScriptItemizer"/>), cuts each script
/// run into pieces of one face, choosing per cluster the run's font when it has every character and otherwise the first
/// face of fontconfig's fallback list that has them (with the script's language, so that Han text gets a Japanese face
/// in a paragraph with kana, and emoji presentation gets the colour emoji face), and shapes each piece with HarfRust in
/// the run's direction, with the whole paragraph as context, so that Arabic joins across a change of style. Pieces are
/// appended in visual order. Positions are exact in font units and scaled to logical pixels.
/// </para>
/// <para>
/// <b>Rasterisation.</b> <see cref="RasterizeGlyph"/> draws the glyph's outline (glyf, CFF, CFF2; variations applied)
/// through HarfRust's draw callbacks straight into an <see cref="OutlineRasterizer"/>, at the requested subpixel origin,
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
public sealed unsafe class LinuxTextSystem : ITextSystem, IDisposable
{
    private const float LargestBelowOne = 0.99999994f;

    private readonly FontCatalog? _catalog;
    private readonly List<FontEntry> _fonts = [];
    private readonly Dictionary<FontDescriptor, int> _byDescriptor = [];
    private readonly Dictionary<EntryKey, int> _byKey = [];
    private readonly Dictionary<string, FontFace?> _faces = new(StringComparer.Ordinal);
    private readonly Dictionary<ChainKey, FallbackList> _chains = [];
    private readonly Dictionary<long, int> _fallbackByCodePoint = [];
    private readonly OutlineRasterizer _rasterizer = new();
    private readonly OutlineSink _sink;
    private ColorGlyphPainter? _colorPainter;
    private readonly nint _drawFuncs;
    private readonly nint _buffer;
    private Piece[] _pieces = new Piece[16];
    private AppFace[]? _appFaces;   // The application's faces (AddFont); arrays made on first use.
    private int _appFaceCount;
    private nint[]? _appData;       // The copies of the application's font files, freed with the text system.
    private int _appDataCount;
    private Func<string, int, bool, FaceMatch?>? _matchApp; // MatchApp, set by AddFont, so that it is kept only then.
    private byte _runHan;           // The stated language's choice for Han, while a run is shaped.
    private nint _runHarfRustLanguage;
    private string? _interfaceFamily; // The desktop's interface font, when fontconfig has it.
    private bool _disposed;

    /// <summary>Opens fontconfig and resolves the interface font.</summary>
    public LinuxTextSystem()
    {
        _catalog = FontCatalog.Open(out string? error);
        UnavailableReason = error;
        _sink = new OutlineSink(_rasterizer);
        _drawFuncs = OutlineSink.CreateDrawFuncs();
        _buffer = HarfRust.hr_buffer_create();
        Resolve(new FontDescriptor(null, 400, false));
        // SVG text (resvg) would otherwise look for Arial for sans-serif and unnamed text. The interface font is already
        // resolved, so this costs nothing; serif and monospace would cost a fontconfig match each at every start, for
        // applications that may never draw SVG text, and are left to resvg's defaults.
        if (_catalog is not null && _fonts[0].Family.Length > 0)
            Fuju.Imaging.SvgFontFamilies.SansSerif ??= _fonts[0].Family;
    }

    /// <summary>
    /// Makes <paramref name="family"/> the interface font (what a description without a family, or with one fontconfig
    /// does not have, resolves to), or fontconfig's <c>sans-serif</c> again for null or a family fontconfig does not have.
    /// Returns whether that changed what such descriptions resolve to; ids already handed out keep their faces.
    /// </summary>
    internal bool SetInterfaceFamily(string? family)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (string.IsNullOrWhiteSpace(family) || _catalog is null || !_catalog.Match(family, 400, false, out _))
            family = null;
        if (string.Equals(family, _interfaceFamily, StringComparison.Ordinal))
            return false;
        _interfaceFamily = family;
        // Descriptions without a family, and families resolved to the interface font, are resolved again; faces, fonts
        // and fallback lists are kept, so a family resolves to the id it had.
        _byDescriptor.Clear();
        return true;
    }

    /// <summary>Why the system's fonts are not available (no fontconfig), or null when they are.</summary>
    public string? UnavailableReason { get; private set; }

    /// <inheritdoc/>
    /// <remarks>
    /// The file is copied into memory the text system owns until it is disposed, and each face is opened from it with
    /// HarfRust, as fontconfig's files are; fontconfig itself knows nothing of it. A family is matched by its names,
    /// then slant, then weight class, before fontconfig is asked; characters the font lacks fall back through
    /// fontconfig's lists for the family's name.
    /// </remarks>
    /// <exception cref="ArgumentException">The data is not a font HarfRust can open.</exception>
    public void AddFont(ReadOnlySpan<byte> data)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        FontFaceInfo[] infos = FontFaceInfo.Read(data);
        byte* copy = (byte*)NativeMemory.Alloc((nuint)data.Length);
        data.CopyTo(new Span<byte>(copy, data.Length));
        string path = "app-font:" + _appDataCount.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var opened = new FontFace[infos.Length];
        for (int i = 0; i < infos.Length; i++)
        {
            FontFace? face = FontFace.FromMemory(copy, (uint)data.Length, infos[i].Index, path);
            if (face is null)
            {
                for (int j = 0; j < i; j++)
                    opened[j].Dispose();
                NativeMemory.Free(copy);
                throw new ArgumentException("HarfRust cannot open the font.", nameof(data));
            }

            opened[i] = face;
        }

        _appData ??= new nint[2];
        if (_appDataCount == _appData.Length)
            Array.Resize(ref _appData, _appDataCount * 2);
        _appData[_appDataCount++] = (nint)copy;
        _appFaces ??= new AppFace[4];
        if (_appFaces.Length < _appFaceCount + infos.Length)
            Array.Resize(ref _appFaces, Math.Max(_appFaces.Length * 2, _appFaceCount + infos.Length));
        for (int i = 0; i < infos.Length; i++)
        {
            _faces[FaceKey(path, infos[i].Index)] = opened[i];
            _appFaces[_appFaceCount++] = new AppFace(infos[i], path);
        }

        // A family that resolved to the interface font before may be one of these.
        _matchApp ??= MatchApp;
        _byDescriptor.Clear();
    }

    /// <inheritdoc/>
    public FontId ResolveFont(in FontDescriptor descriptor)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return new FontId(Resolve(descriptor));
    }

    /// <inheritdoc/>
    /// <remarks>From the face's tables (see <see cref="FontFace"/>), scaled to the size.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The font is not from this text system, or the size is not positive and finite.</exception>
    public FontMetrics GetFontMetrics(FontId font, float size)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ValidatePositive(size, nameof(size));
        FontEntry entry = Entry(font);
        FontFace? face = entry.Face;
        if (face is null)
            return new FontMetrics(size * 0.8f, size * 0.2f, 0, size / 10, Math.Max(size / 14, 0.5f), size / 4, Math.Max(size / 14, 0.5f));
        float k = size / face.UnitsPerEm;
        MetricDeltas d = entry.Deltas; // The instance's metric variations (MVAR), zero for a static face.
        float underline = face.UnderlineThickness > 0 ? (face.UnderlineThickness + d.UnderlineThickness) * k : Math.Max(size / 14, 0.5f);
        float strike = face.StrikethroughThickness > 0 ? (face.StrikethroughThickness + d.StrikethroughThickness) * k : underline;
        return new FontMetrics(Math.Max(0, face.Ascent + d.Ascent) * k, Math.Max(0, face.Descent + d.Descent) * k, Math.Max(0, face.LineGap + d.LineGap) * k,
            (face.UnderlineOffset + d.UnderlineOffset) * k, underline, (face.StrikethroughOffset + d.StrikethroughOffset) * k, strike);
    }

    /// <inheritdoc/>
    /// <exception cref="ArgumentOutOfRangeException">The run lies outside the text, the font is not from this text system, or the size is not positive and finite.</exception>
    public void ShapeRun(ReadOnlySpan<char> text, in ShapingRun run, GlyphBuffer output)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(output);
        ValidatePositive(run.Size, nameof(run));
        if (run.Start < 0 || run.Length < 0 || run.Start + run.Length > text.Length)
            throw new ArgumentOutOfRangeException(nameof(run), "The run lies outside the text.");
        FontEntry primary = Entry(run.Font);
        _runHan = Languages.HanFor(run.Language);
        _runHarfRustLanguage = run.Language is null ? 0 : Languages.HarfRustLanguage(run.Language);
        if (run.Length == 0)
        {
            output.EndRun(0);
            return;
        }

        int count = Segment(text, run.Start, run.Start + run.Length, primary);
        output.Reserve(run.Length);
        float pen = 0;
        bool rtl = run.IsRightToLeft;
        for (int n = 0; n < count; n++)
        {
            ref Piece piece = ref _pieces[rtl ? count - 1 - n : n];
            pen = ShapePiece(text, piece, rtl, run.Size, pen, output);
        }

        output.EndRun(pen);
    }

    /// <inheritdoc/>
    /// <exception cref="ArgumentOutOfRangeException">The font is not from this text system, or the size or scale is not positive and finite.</exception>
    public GlyphBitmap RasterizeGlyph(FontId font, ushort glyph, float size, float scale, float subpixelX)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ValidatePositive(size, nameof(size));
        ValidatePositive(scale, nameof(scale));
        FontEntry entry = Entry(font);
        FontFace? face = entry.Face;
        if (face is null || glyph >= face.GlyphCount)
            return Empty;
        if (face.HasColourGlyphs && face.IsDrawnInColour(glyph))
            return GlyphBitmap.ColorGlyph;
        subpixelX = float.IsNaN(subpixelX) ? 0 : Math.Clamp(subpixelX, 0, LargestBelowOne);

        OutlineTransform transform = OutlineTransform.ForFontUnits(face.UnitsPerEm, size, scale, subpixelX);
        if (entry.SyntheticItalic)
            transform = transform with { M21 = transform.M11 * GlyphRendering.ObliqueSkew };
        _rasterizer.Begin(transform);
        _sink.OffsetX = 0;
        void* data = (void*)GCHandle.ToIntPtr(_sink.Handle);
        if (HarfRust.hr_font_draw_glyph_or_fail(entry.Font, glyph, _drawFuncs, data) == 0)
            return Empty;
        if (entry.SyntheticBold)
        {
            _sink.OffsetX = face.UnitsPerEm * GlyphRendering.EmboldenFraction;
            HarfRust.hr_font_draw_glyph_or_fail(entry.Font, glyph, _drawFuncs, data);
        }

        GlyphBitmap bitmap = _rasterizer.Finish();
        if (bitmap.Width > 0)
            GlyphRendering.Correct(bitmap.Coverage.AsSpan(0, bitmap.Width * bitmap.Height));
        return bitmap;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Through HarfRust's paint callbacks into <see cref="ColorGlyphPainter"/>: COLR versions 0 and 1 and CBDT and sbix
    /// PNG strikes. Bitmap strikes are chosen for the device size and resampled to it.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The font is not from this text system, or the size or scale is not positive and finite.</exception>
    public ColorGlyphBitmap RasterizeColorGlyph(FontId font, ushort glyph, float size, float scale, float subpixelX, Color foreground)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ValidatePositive(size, nameof(size));
        ValidatePositive(scale, nameof(scale));
        FontEntry entry = Entry(font);
        if (entry.Face is not { } face || glyph >= face.GlyphCount || !face.IsDrawnInColour(glyph))
            return default;
        subpixelX = float.IsNaN(subpixelX) ? 0 : Math.Clamp(subpixelX, 0, LargestBelowOne);
        return (_colorPainter ??= new ColorGlyphPainter()).Paint(entry.Font, face, glyph, size * scale, subpixelX, foreground);
    }

    /// <summary>The face behind a font, for tests: its file, index and the settings the font applies.</summary>
    internal (string? Path, int Index, float Weight, bool SyntheticBold, bool SyntheticItalic, bool ColourFace) Describe(FontId font)
    {
        FontEntry entry = Entry(font);
        return (entry.Face?.Path, entry.Face?.Index ?? 0, entry.Weight, entry.SyntheticBold, entry.SyntheticItalic, entry.Face?.HasColourGlyphs ?? false);
    }

    /// <summary>The family fontconfig gave the face behind a font.</summary>
    internal string FamilyOf(FontId font) => Entry(font).Family;

    /// <summary>Releases every face, font, buffer and fallback list.</summary>
    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        foreach (FontEntry entry in _fonts)
        {
            if (entry.OwnsFont && entry.Font != 0)
                HarfRust.hr_font_destroy(entry.Font);
        }

        foreach (FontFace? face in _faces.Values)
            face?.Dispose();
        for (int i = 0; i < _appDataCount; i++)
            NativeMemory.Free((void*)_appData![i]);
        _appDataCount = 0;
        _fonts.Clear();
        _faces.Clear();
        _chains.Clear();
        _catalog?.Dispose();
        HarfRust.hr_buffer_destroy(_buffer);
        HarfRust.hr_draw_funcs_destroy(_drawFuncs);
        _colorPainter?.Dispose();
        _sink.Handle.Free();
    }

    private static GlyphBitmap Empty => new(0, 0, 0, 0, []);

    private static void ValidatePositive(float value, string name)
    {
        if (!(value > 0) || float.IsInfinity(value))
            throw new ArgumentOutOfRangeException(name, value, "Must be positive and finite.");
    }

    private FontEntry Entry(FontId font)
    {
        if ((uint)font.Value >= (uint)_fonts.Count)
            throw new ArgumentOutOfRangeException(nameof(font), font.Value, "The font is not from this text system.");
        return _fonts[font.Value];
    }

    // ---- Fonts ----

    private int Resolve(in FontDescriptor descriptor)
    {
        int weight = descriptor.Weight <= 0 ? 400 : Math.Clamp(descriptor.Weight, 1, 1000);
        string? family = string.IsNullOrWhiteSpace(descriptor.Family) ? null : descriptor.Family;
        var key = new FontDescriptor(family, weight, descriptor.Italic);
        if (_byDescriptor.TryGetValue(key, out int id))
            return id;

        if (family is not null && _fonts.Count > 0 && _matchApp is { } match && match(family, weight, descriptor.Italic) is { } app)
        {
            id = EntryFor(app, weight, descriptor.Italic);
        }
        else if (family is not null && _fonts.Count > 0)
        {
            // A family fontconfig does not have resolves to the interface font with the same weight and slant.
            if (_catalog is null || !_catalog.Match(family, weight, descriptor.Italic, out FaceMatch named))
                id = Resolve(new FontDescriptor(null, weight, descriptor.Italic));
            else
                id = EntryFor(named, weight, descriptor.Italic);
        }
        else if (_catalog is not null && _interfaceFamily is not null && _catalog.Match(_interfaceFamily, weight, descriptor.Italic, out FaceMatch desktop))
        {
            id = EntryFor(desktop, weight, descriptor.Italic);
        }
        else if (_catalog is not null && _catalog.Match(null, weight, descriptor.Italic, out FaceMatch system))
        {
            id = EntryFor(system, weight, descriptor.Italic);
        }
        else
        {
            id = EmptyEntry(weight, descriptor.Italic);
        }

        _byDescriptor[key] = id;
        return id;
    }

    /// <summary>An application's face of a family nearest a weight and slant: the slant first, then the nearest weight class.</summary>
    private FaceMatch? MatchApp(string family, int weight, bool italic)
    {
        int best = -1, bestScore = int.MaxValue;
        for (int i = 0; i < _appFaceCount; i++)
        {
            FontFaceInfo info = _appFaces![i].Info;
            if (!string.Equals(info.Family, family, StringComparison.OrdinalIgnoreCase) && !string.Equals(info.LegacyFamily, family, StringComparison.OrdinalIgnoreCase))
                continue;
            int score = (info.Italic == italic ? 0 : 10_000) + (info.IsVariable ? 0 : Math.Abs(info.Weight - weight));
            if (score < bestScore)
            {
                bestScore = score;
                best = i;
            }
        }

        if (best < 0)
            return null;
        AppFace face = _appFaces![best];
        return new FaceMatch(face.Path, face.Info.Index, face.Info.Family, face.Info.IsVariable ? 400 : face.Info.Weight, face.Info.Italic);
    }

    // Keyed by the path with the index appended; faces are opened rarely.
    private static string FaceKey(string path, int index) =>
        index == 0 ? path : path + "\0" + index.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private FontFace? Face(string path, int index)
    {
        string key = FaceKey(path, index);
        if (!_faces.TryGetValue(key, out FontFace? face))
        {
            face = FontFace.Open(path, index);
            _faces[key] = face;
        }

        return face;
    }

    /// <summary>The font for a face at a requested weight and slant: its variations and synthetic styles.</summary>
    private int EntryFor(in FaceMatch match, int weight, bool italic)
    {
        FontFace? face = Face(match.Path, match.Index);
        if (face is null)
            return _fonts.Count > 0 ? 0 : EmptyEntry(weight, italic);

        float applied = face.HasWeightAxis ? Math.Clamp(weight, face.MinWeight, face.MaxWeight) : match.Weight;
        bool italicAxis = italic && !match.Italic && face.HasItalicAxis;
        bool slantAxis = italic && !match.Italic && !italicAxis && face.HasSlantAxis;
        bool syntheticBold = weight >= 600 && applied <= 500;
        bool syntheticItalic = italic && !match.Italic && !italicAxis && !slantAxis;
        var key = new EntryKey(face, face.HasWeightAxis ? applied : -1, italicAxis || slantAxis, syntheticBold, syntheticItalic, italic);
        if (_byKey.TryGetValue(key, out int id))
            return id;

        nint font = face.DefaultFont;
        bool owns = false;
        MetricDeltas deltas = default;
        if (face.HasWeightAxis || italicAxis || slantAxis)
        {
            font = HarfRust.hr_font_create(face.Face);
            HarfRust.hr_font_set_scale(font, face.UnitsPerEm, face.UnitsPerEm);
            Span<HrVariation> variations = stackalloc HrVariation[2];
            int count = 0;
            if (face.HasWeightAxis)
                variations[count++] = new HrVariation { Tag = HarfRust.Tag('w', 'g', 'h', 't'), Value = applied };
            if (italicAxis)
                variations[count++] = new HrVariation { Tag = HarfRust.Tag('i', 't', 'a', 'l'), Value = 1 };
            else if (slantAxis)
                variations[count++] = new HrVariation { Tag = HarfRust.Tag('s', 'l', 'n', 't'), Value = Math.Max(face.MinSlant, -12) };
            fixed (HrVariation* v = variations)
                HarfRust.hr_font_set_variations(font, v, (uint)count);
            owns = true;
            if (face.Variations is { } metricVariations)
            {
                Span<(uint, float)> instance = stackalloc (uint, float)[2];
                for (int i = 0; i < count; i++)
                    instance[i] = (variations[i].Tag, variations[i].Value);
                deltas = metricVariations.At(instance[..count], face.UsesWindowsMetrics);
            }
        }

        id = _fonts.Count;
        _fonts.Add(new FontEntry
        {
            Id = id,
            Face = face,
            Font = font,
            OwnsFont = owns,
            Family = match.Family,
            Weight = face.HasWeightAxis ? applied : weight,
            Italic = italic,
            SyntheticBold = syntheticBold,
            SyntheticItalic = syntheticItalic,
            Deltas = deltas,
        });
        _byKey[key] = id;
        return id;
    }

    private int EmptyEntry(int weight, bool italic)
    {
        _fonts.Add(new FontEntry { Id = _fonts.Count, Family = "", Weight = weight, Italic = italic });
        return _fonts.Count - 1;
    }

    // ---- Segmentation and fallback ----

    /// <summary>Cuts <c>[start, end)</c> into pieces of one script and one face, in logical order.</summary>
    private int Segment(ReadOnlySpan<char> text, int start, int end, FontEntry primary)
    {
        int count = 0;
        int primaryId = IdOf(primary);
        foreach (ScriptRun scriptRun in ScriptItemizer.EnumerateRuns(text[start..end]))
        {
            int s = start + scriptRun.Start;
            int e = s + scriptRun.Length;
            byte language = scriptRun.Script == UnicodeScript.Han && _runHan != Languages.None ? _runHan : Languages.For(scriptRun.Script, text);
            uint script = Scripts.ToHarfRust(scriptRun.Script);
            for (int i = s; i < e;)
            {
                int clusterEnd = Clusters.Next(text, i, e);
                int font = primary.Face is null ? primaryId : Pick(text, i, clusterEnd, primary, primaryId, language);
                if (count > 0)
                {
                    ref Piece last = ref _pieces[count - 1];
                    if (last.Font == font && last.Script == script && last.Language == language && last.Start + last.Length == i)
                    {
                        last.Length += clusterEnd - i;
                        i = clusterEnd;
                        continue;
                    }
                }

                if (count == _pieces.Length)
                    Array.Resize(ref _pieces, count * 2);
                _pieces[count++] = new Piece { Start = i, Length = clusterEnd - i, Font = font, Script = script, Language = language };
                i = clusterEnd;
            }
        }

        return count;
    }

    private static int IdOf(FontEntry entry) => entry.Id;

    /// <summary>The face for one cluster: the run's font when it covers the cluster, else the first fallback that does.</summary>
    private int Pick(ReadOnlySpan<char> text, int start, int end, FontEntry primary, int primaryId, byte language)
    {
        int first = CodePointAt(text, start);
        bool emoji = Clusters.IsEmojiPresentation(text, start, end, first);
        if (!emoji && Covers(primary.Face!, text, start, end))
            return primaryId;
        if (emoji)
            language = Languages.Emoji;

        // Keyed by the first code point; a cluster of several (a flag, a skin tone, a keycap, a base with marks) is keyed
        // apart and its cached face is used only if it covers the whole cluster, else looked up again.
        bool single = end - start == (first > 0xFFFF ? 2 : 1);
        long cacheKey = ((long)primaryId << 32) | (single ? 0 : 1L << 28) | ((long)language << 21) | (uint)first;
        if (_fallbackByCodePoint.TryGetValue(cacheKey, out int cached)
            && (single || (_fonts[cached].Face is { } face && Covers(face, text, start, end))))
            return cached;

        int chosen = FindFallback(text, start, end, first, primary, language, emoji);
        if (chosen < 0)
            chosen = primaryId;
        _fallbackByCodePoint[cacheKey] = chosen;
        return chosen;
    }

    private int FindFallback(ReadOnlySpan<char> text, int start, int end, int first, FontEntry primary, byte language, bool emoji)
    {
        if (_catalog is null)
            return -1;
        string family = emoji ? "emoji" : primary.Family.Length > 0 ? primary.Family : "sans-serif";
        int weight = (int)primary.Weight;
        var chainKey = new ChainKey(family, weight, primary.Italic, language);
        if (!_chains.TryGetValue(chainKey, out FallbackList list))
        {
            list = _catalog.Sort(family, weight, primary.Italic, Languages.Tag(language), emoji);
            _chains[chainKey] = list;
        }

        int partial = -1;
        for (int i = 0; i < list.Count; i++)
        {
            if (!list.Covers(i, first) || !list.Read(i, out FaceMatch match))
                continue;
            int id = EntryFor(match, (int)primary.Weight, primary.Italic);
            FontFace? face = _fonts[id].Face;
            if (face is null || !face.Covers(first))
                continue;
            if (Covers(face, text, start, end))
                return id;
            if (partial < 0)
                partial = id;
        }

        // No face has the whole cluster: the first with its base character, else the run's own font for a colour
        // cluster the run's font has after all (a text-default emoji written with VS16).
        if (partial >= 0)
            return partial;
        return emoji && Covers(primary.Face!, text, start, end) ? IdOf(primary) : -1;
    }

    private static bool Covers(FontFace face, ReadOnlySpan<char> text, int start, int end)
    {
        for (int i = start; i < end;)
        {
            int cp = CodePointAt(text, i);
            i += cp > 0xFFFF ? 2 : 1;
            if (Clusters.IsIgnorable(cp))
                continue;
            if (!face.Covers(cp))
                return false;
        }

        return true;
    }

    internal static int CodePointAt(ReadOnlySpan<char> text, int i)
    {
        char c = text[i];
        if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
            return char.ConvertToUtf32(c, text[i + 1]);
        return c;
    }

    // ---- Shaping ----

    private float ShapePiece(ReadOnlySpan<char> text, in Piece piece, bool rtl, float size, float pen, GlyphBuffer output)
    {
        FontEntry entry = _fonts[piece.Font];
        FontFace? face = entry.Face;
        if (face is null)
        {
            // No fonts at all: one blank glyph per character, half an em wide.
            for (int i = piece.Start; i < piece.Start + piece.Length; i++)
            {
                if (char.IsLowSurrogate(text[i]) && i > piece.Start)
                    continue;
                output.Add(new ShapedGlyph { Font = new FontId(piece.Font), Glyph = 0, X = pen, Y = 0, Cluster = i });
                pen += size / 2;
            }

            return pen;
        }

        nint buffer = _buffer;
        HarfRust.hr_buffer_clear_contents(buffer);
        fixed (char* p = text)
            HarfRust.hr_buffer_add_utf16(buffer, p, text.Length, (uint)piece.Start, piece.Length);
        HarfRust.hr_buffer_set_direction(buffer, rtl ? HarfRust.HR_DIRECTION_RTL : HarfRust.HR_DIRECTION_LTR);
        HarfRust.hr_buffer_set_script(buffer, piece.Script);
        HarfRust.hr_buffer_set_language(buffer,
            _runHarfRustLanguage != 0 && piece.Language != Languages.Emoji ? _runHarfRustLanguage : Languages.HarfRustLanguage(piece.Language));
        HarfRust.hr_buffer_set_cluster_level(buffer, HarfRust.HR_BUFFER_CLUSTER_LEVEL_MONOTONE_GRAPHEMES);
        uint flags = 0;
        if (piece.Start == 0)
            flags |= HarfRust.HR_BUFFER_FLAG_BOT;
        if (piece.Start + piece.Length == text.Length)
            flags |= HarfRust.HR_BUFFER_FLAG_EOT;
        HarfRust.hr_buffer_set_flags(buffer, flags);
        HarfRust.hr_shape(entry.Font, buffer, null, 0);

        uint length;
        HrGlyphInfo* infos = HarfRust.hr_buffer_get_glyph_infos(buffer, &length);
        HrGlyphPosition* positions = HarfRust.hr_buffer_get_glyph_positions(buffer, &length);
        float k = size / face.UnitsPerEm;
        float embolden = entry.SyntheticBold ? size * GlyphRendering.EmboldenFraction : 0;
        var font = new FontId(piece.Font);
        for (int i = 0; i < length; i++)
        {
            ref HrGlyphInfo info = ref infos[i];
            ref HrGlyphPosition position = ref positions[i];
            output.Add(new ShapedGlyph
            {
                Font = font,
                Glyph = (ushort)info.Codepoint,
                X = pen + (position.XOffset * k),
                Y = -position.YOffset * k,
                Cluster = (int)info.Cluster,
            });
            pen += position.XAdvance * k;
            if (position.XAdvance != 0)
                pen += embolden;
        }

        return pen;
    }

    private sealed class FontEntry
    {
        public int Id;
        public FontFace? Face;
        public nint Font;
        public bool OwnsFont;
        public string Family = "";
        public float Weight;
        public bool Italic;
        public bool SyntheticBold;
        public bool SyntheticItalic;
        public MetricDeltas Deltas;
    }

    private readonly struct EntryKey(FontFace face, float weight, bool italicAxis, bool syntheticBold, bool syntheticItalic, bool italic)
        : IEquatable<EntryKey>
    {
        private readonly FontFace _face = face;
        private readonly float _weight = weight;
        private readonly int _flags = (italicAxis ? 1 : 0) | (syntheticBold ? 2 : 0) | (syntheticItalic ? 4 : 0) | (italic ? 8 : 0);

        public bool Equals(EntryKey other) => ReferenceEquals(_face, other._face) && _weight.Equals(other._weight) && _flags == other._flags;

        public override bool Equals(object? obj) => obj is EntryKey other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(RuntimeHelpers.GetHashCode(_face), _weight, _flags);
    }

    private readonly struct ChainKey(string family, int weight, bool italic, byte language) : IEquatable<ChainKey>
    {
        private readonly string _family = family;
        private readonly int _weight = weight;
        private readonly int _flags = (italic ? 1 : 0) | (language << 1);

        public bool Equals(ChainKey other) => string.Equals(_family, other._family, StringComparison.Ordinal) && _weight == other._weight && _flags == other._flags;

        public override bool Equals(object? obj) => obj is ChainKey other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(string.GetHashCode(_family, StringComparison.Ordinal), _weight, _flags);
    }

    private readonly struct AppFace(FontFaceInfo info, string path)
    {
        public readonly FontFaceInfo Info = info;
        public readonly string Path = path;
    }

    private struct Piece
    {
        public int Start;
        public int Length;
        public int Font;
        public uint Script;
        public byte Language;
    }

    /// <summary>Receives HarfRust's outline callbacks and feeds them to the rasteriser.</summary>
    private sealed class OutlineSink
    {
        private readonly OutlineRasterizer _rasterizer;

        public OutlineSink(OutlineRasterizer rasterizer)
        {
            _rasterizer = rasterizer;
            Handle = GCHandle.Alloc(this);
        }

        public GCHandle Handle { get; }

        /// <summary>A horizontal offset in font units added to every point (the second outline of a synthetic bold).</summary>
        public float OffsetX;

        public static nint CreateDrawFuncs()
        {
            nint funcs = HarfRust.hr_draw_funcs_create();
            HarfRust.hr_draw_funcs_set_move_to_func(funcs, &MoveTo, null, 0);
            HarfRust.hr_draw_funcs_set_line_to_func(funcs, &LineTo, null, 0);
            HarfRust.hr_draw_funcs_set_quadratic_to_func(funcs, &QuadTo, null, 0);
            HarfRust.hr_draw_funcs_set_cubic_to_func(funcs, &CubicTo, null, 0);
            HarfRust.hr_draw_funcs_set_close_path_func(funcs, &ClosePath, null, 0);
            HarfRust.hr_draw_funcs_make_immutable(funcs);
            return funcs;
        }

        private static OutlineSink From(void* data) => Unsafe.As<OutlineSink>(GCHandle.FromIntPtr((nint)data).Target!);

        [UnmanagedCallersOnly]
        private static void MoveTo(nint funcs, void* data, void* state, float x, float y, void* user)
        {
            OutlineSink sink = From(data);
            sink._rasterizer.MoveTo(x + sink.OffsetX, y);
        }

        [UnmanagedCallersOnly]
        private static void LineTo(nint funcs, void* data, void* state, float x, float y, void* user)
        {
            OutlineSink sink = From(data);
            sink._rasterizer.LineTo(x + sink.OffsetX, y);
        }

        [UnmanagedCallersOnly]
        private static void QuadTo(nint funcs, void* data, void* state, float cx, float cy, float x, float y, void* user)
        {
            OutlineSink sink = From(data);
            float d = sink.OffsetX;
            sink._rasterizer.QuadTo(cx + d, cy, x + d, y);
        }

        [UnmanagedCallersOnly]
        private static void CubicTo(nint funcs, void* data, void* state, float c1x, float c1y, float c2x, float c2y, float x, float y, void* user)
        {
            OutlineSink sink = From(data);
            float d = sink.OffsetX;
            sink._rasterizer.CubicTo(c1x + d, c1y, c2x + d, c2y, x + d, y);
        }

        [UnmanagedCallersOnly]
        private static void ClosePath(nint funcs, void* data, void* state, void* user) => From(data)._rasterizer.Close();
    }
}
