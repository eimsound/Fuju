using System.Buffers.Binary;
using Fuju.Typography;
using Fuju.Windows.Interop;
using Fuju.Windows.Typography.Interop;

namespace Fuju.Windows.Typography;

/// <summary>
/// The faces a <see cref="DirectWriteTextSystem"/> knows, indexed by <see cref="FontId"/>, and the DirectWrite
/// objects derived from them.
/// </summary>
/// <remarks>
/// <para>
/// <b>Identity.</b> A face is an <c>IDWriteFontFace5</c> together with an em scale. Two faces are the same when
/// <c>IDWriteFontFace5::Equals</c> says so, which compares the font file, the face index within it, the
/// simulations (synthesised bold or oblique) and the variation-axis values; faces are size-independent in
/// DirectWrite, so every size of a face shares one id. The em scale is 1 for every face resolved from a descriptor.
/// It differs from 1 only for a fallback face that DirectWrite's font fallback applies a size scale to: the
/// contract rasterises at the shaping size, so that scale must travel with the id.
/// </para>
/// <para>
/// <b>Variation axes.</b> A description's axes make a face of their own, created from the font's resource at the
/// matched face's values with the description's over them; its text format sets them too
/// (<c>IDWriteTextFormat3::SetFontAxisValues</c>), so that layouts select the same face. When the description's optical
/// sizing is automatic and the face has an <c>opsz</c> axis it leaves, the face's formats set <c>opsz</c> to the size in
/// logical pixels, rounded to a half and kept within the axis, one format per value; the faces of those sizes come back
/// as run faces, each an id of its own. A face whose optical size follows the size is not the face of the same font
/// whose optical size does not.
/// </para>
/// <para>
/// <b>Fallback faces</b> arrive as the font face of a glyph run. DirectWrite's factory caches faces, so the same
/// fallback face usually comes back as the same pointer; runs are mapped through a bounded cache keyed by that
/// pointer (held with a reference so it cannot be reused) before the slower comparison with every face.
/// </para>
/// <para>
/// Ownership: every stored pointer is a reference owned by this table and released in <see cref="Dispose"/> or
/// when the bounded run-face cache is flushed. Not thread-safe; UI thread only.
/// </para>
/// </remarks>
internal sealed unsafe class FontTable : IDisposable
{
    /// <summary>The size text formats are created at; every layout sets its own size.</summary>
    private const float ReferenceSize = 16;

    /// <summary>Upper bound on remembered run faces before a flush.</summary>
    private const int RunFaceCacheLimit = 256;

    /// <summary>The optical sizes a face keeps a text format at, the oldest replaced past them.</summary>
    private const int OpticalFormatLimit = 8;

    /// <summary>The axis tag <c>opsz</c> as Fuju writes it, its first character in the highest byte.</summary>
    private const uint OpticalSizeTag = ('o' << 24) | ('p' << 16) | ('s' << 8) | 'z';

    /// <summary>The axis tag <c>opsz</c> as DirectWrite writes it, its first character in the lowest byte.</summary>
    private const uint DWriteOpticalSizeTag = ('z' << 24) | ('s' << 16) | ('p' << 8) | 'o';

    private readonly DWriteFactory* _factory;
    private IDWriteFontCollection* _collection;
    private readonly IDWriteFontFamily* _systemFamily;
    private readonly string _systemFamilyName;
    private readonly string _locale;

    private Face[] _faces = new Face[8];
    private int _faceCount;
    private readonly Dictionary<FontDescriptor, FontId> _resolved = [];
    private readonly Dictionary<RunFaceKey, FontId> _runFaces = [];

    /// <summary>The application's faces, read when they were added, whose named instances a style name can choose.</summary>
    private FontFaceInfo[] _appFaces = [];
    private bool _disposed;

    /// <param name="factory">The factory (borrowed; must outlive the table).</param>
    /// <param name="collection">The system font collection (borrowed).</param>
    /// <param name="systemFamily">The system interface font's family (the table takes this reference).</param>
    /// <param name="locale">The locale for text formats, which steers font fallback.</param>
    public FontTable(DWriteFactory* factory, IDWriteFontCollection* collection, IDWriteFontFamily* systemFamily, string locale)
    {
        _factory = factory;
        _collection = collection;
        _systemFamily = systemFamily;
        _locale = locale;

        IDWriteLocalizedStrings* names;
        Com.Check(systemFamily->GetFamilyNames(&names), "IDWriteFontFamily::GetFamilyNames");
        _systemFamilyName = names->GetPreferredString();
        Com.Release(names);

        // Face 0 is always the regular system interface font, so default(FontId) is meaningful.
        Resolve(new FontDescriptor(null, 400, false));
    }

    /// <summary>
    /// Makes the table match families in another collection (borrowed): the system's with an application's fonts added.
    /// Faces resolved so far keep their formats, which hold the collection they were made with; misses are forgotten.
    /// </summary>
    public void SetCollection(IDWriteFontCollection* collection)
    {
        _collection = collection;
        _resolved.Clear();
    }

    /// <summary>The number of faces registered so far.</summary>
    public int Count => _faceCount;

    /// <summary>The family name of the system interface font.</summary>
    public string SystemFamilyName => _systemFamilyName;

    /// <summary>Maps a descriptor to a face, creating it on first use. Never fails for a valid system.</summary>
    public FontId Resolve(in FontDescriptor descriptor)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_resolved.TryGetValue(descriptor, out FontId id))
        {
            return id;
        }

        FontDescriptor normalized = Normalize(descriptor);
        if (!_resolved.TryGetValue(normalized, out id))
        {
            id = CreateFace(normalized);
            _resolved.Add(normalized, id);
        }

        _resolved.TryAdd(descriptor, id);
        return id;
    }

    /// <summary>
    /// Gives equivalent descriptors one form: an empty family is the system font, a weight of zero or less is
    /// regular, weights are clamped to DirectWrite's 1 to 999, and a style name is kept only with a family.
    /// </summary>
    internal static FontDescriptor Normalize(in FontDescriptor descriptor)
    {
        string? family = string.IsNullOrEmpty(descriptor.Family) ? null : descriptor.Family;
        return new FontDescriptor(
            family,
            descriptor.Weight <= 0 ? 400 : Math.Min(descriptor.Weight, 999),
            descriptor.Italic,
            descriptor.Variations,
            descriptor.OpticalSizing)
        {
            StyleName = family == null || string.IsNullOrWhiteSpace(descriptor.StyleName) ? null : descriptor.StyleName,
        };
    }

    /// <summary>Records the faces of a font file the application added.</summary>
    public void AddAppFaces(FontFaceInfo[] faces) => _appFaces = [.. _appFaces, .. faces];

    /// <summary>The face behind an id. Throws for ids this table did not produce.</summary>
    public ref Face FaceAt(FontId id)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if ((uint)id.Value >= (uint)_faceCount)
        {
            throw new ArgumentOutOfRangeException(nameof(id), id.Value, "The font was not produced by this text system.");
        }

        return ref _faces[id.Value];
    }

    /// <summary>
    /// The text format that selects a face at an em size, created on first use (borrowed): one for the face, or, when
    /// its optical size follows the size, one per optical size.
    /// </summary>
    public IDWriteTextFormat* GetFormat(ref Face face, float emSize)
    {
        if (!face.FollowsSize)
        {
            if (face.Format == null)
            {
                face.Format = CreateFormat(face, float.NaN);
            }

            return face.Format;
        }

        float opticalSize = MathF.Round(Math.Clamp(emSize, face.MinOpticalSize, face.MaxOpticalSize) * 2) / 2;
        OpticalFormat[] formats = face.OpticalFormats ??= new OpticalFormat[OpticalFormatLimit];
        for (int i = 0; i < face.OpticalFormatCount; i++)
        {
            if (formats[i].OpticalSize == opticalSize)
            {
                return formats[i].Format;
            }
        }

        IDWriteTextFormat* format = CreateFormat(face, opticalSize);
        int slot;
        if (face.OpticalFormatCount < formats.Length)
        {
            slot = face.OpticalFormatCount++;
        }
        else
        {
            slot = face.NextOpticalFormat;
            face.NextOpticalFormat = (slot + 1) % formats.Length;
            Com.Release(formats[slot].Format);
        }

        formats[slot] = new OpticalFormat { OpticalSize = opticalSize, Format = format };
        return format;
    }

    /// <summary>
    /// A text format (+1) for a face's family, weight, style and stretch, with its axis values and, unless NaN, an
    /// optical size. Where DirectWrite has no <c>IDWriteTextFormat3</c> the format sets no axes.
    /// </summary>
    private IDWriteTextFormat* CreateFormat(in Face face, float opticalSize)
    {
        IDWriteTextFormat* format;
        fixed (char* family = face.FamilyName)
        fixed (char* locale = _locale)
        {
            Com.Check(
                _factory->CreateTextFormat(family, _collection, face.Weight, face.Style, face.Stretch, ReferenceSize, locale, &format),
                "IDWriteFactory::CreateTextFormat");
        }

        Com.Check(format->SetWordWrapping(DW.DWRITE_WORD_WRAPPING_NO_WRAP), "IDWriteTextFormat::SetWordWrapping");
        int axes = face.Axes?.Length ?? 0;
        int count = axes + (float.IsNaN(opticalSize) ? 0 : 1);
        if (count > 0)
        {
            var format3 = (IDWriteTextFormat3*)Com.Query(format, Iids.IDWriteTextFormat3);
            if (format3 != null)
            {
                Span<DWRITE_FONT_AXIS_VALUE> values = count <= 32 ? stackalloc DWRITE_FONT_AXIS_VALUE[count] : new DWRITE_FONT_AXIS_VALUE[count];
                face.Axes?.CopyTo(values);
                if (!float.IsNaN(opticalSize))
                {
                    values[axes] = new DWRITE_FONT_AXIS_VALUE { AxisTag = DWriteOpticalSizeTag, Value = opticalSize };
                }

                fixed (DWRITE_FONT_AXIS_VALUE* p = values)
                {
                    format3->SetFontAxisValues(p, (uint)count);
                }

                Com.Release(format3);
            }
        }

        return format;
    }

    /// <summary>
    /// Maps the face of a glyph run to an id, registering fallback faces on first sight.
    /// </summary>
    /// <param name="runFace">The run's face (borrowed).</param>
    /// <param name="emScale">The run's em size divided by the size the line was shaped at.</param>
    public FontId MapRunFace(IDWriteFontFace* runFace, float emScale)
    {
        var key = new RunFaceKey((nint)runFace, QuantizeScale(emScale));
        if (_runFaces.TryGetValue(key, out FontId id))
        {
            return id;
        }

        var face5 = (IDWriteFontFace5*)Com.Query(runFace, Iids.IDWriteFontFace5);
        if (face5 == null)
        {
            throw new InvalidOperationException("A glyph run's font face does not implement IDWriteFontFace5.");
        }

        try
        {
            id = Register(face5, key.Scale / (float)ScaleUnits, null, 0, 0, 0);
        }
        finally
        {
            Com.Release(face5);
        }

        if (_runFaces.Count >= RunFaceCacheLimit)
        {
            FlushRunFaces();
        }

        Com.AddRef(runFace);
        _runFaces.Add(key, id);
        return id;
    }

    /// <summary>Releases every DirectWrite object the table owns.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        FlushRunFaces();
        for (int i = 0; i < _faceCount; i++)
        {
            ref Face face = ref _faces[i];
            Com.Release(face.Format);
            for (int j = 0; j < face.OpticalFormatCount; j++)
            {
                Com.Release(face.OpticalFormats![j].Format);
            }

            Com.Release(face.FontFace);
            face = default;
        }

        _faceCount = 0;
        Com.Release(_systemFamily);
    }

    private const int ScaleUnits = 10000;

    /// <summary>Scales are compared at four decimals, so float noise in em sizes does not split a face.</summary>
    private static int QuantizeScale(float scale) => (int)MathF.Round(scale * ScaleUnits);

    /// <summary>The installed families <c>monospace</c> stands for, in order.</summary>
    private static readonly string[] s_monospace = ["Cascadia Mono", "Consolas", "Courier New"];

    /// <summary>The installed families <c>serif</c> stands for, in order.</summary>
    private static readonly string[] s_serif = ["Times New Roman", "Georgia"];

    /// <summary>
    /// Whether a family is in the collection (the application's and the system's), or a generic one: <c>sans-serif</c>
    /// and <c>system-ui</c> always, <c>serif</c> and <c>monospace</c> when one of their families is installed.
    /// </summary>
    public bool HasFamily(string family)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (string.IsNullOrWhiteSpace(family))
        {
            return false;
        }

        if (family.Equals("sans-serif", StringComparison.OrdinalIgnoreCase) || family.Equals("system-ui", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        string[]? generic = family.Equals("monospace", StringComparison.OrdinalIgnoreCase) ? s_monospace
            : family.Equals("serif", StringComparison.OrdinalIgnoreCase) ? s_serif
            : null;
        foreach (string name in generic ?? [family])
        {
            IDWriteFontFamily* found = FindFamily(name);
            if (found != null)
            {
                Com.Release(found);
                return true;
            }
        }

        return false;
    }

    private FontId CreateFace(in FontDescriptor descriptor)
    {
        IDWriteFontFamily* family = null;
        string familyName = _systemFamilyName;
        string? name = descriptor.Family;
        if (name != null)
        {
            // The generic families: sans-serif and system-ui are the interface font; serif and monospace the first of
            // their installed families.
            string[]? generic = name.Equals("monospace", StringComparison.OrdinalIgnoreCase) ? s_monospace
                : name.Equals("serif", StringComparison.OrdinalIgnoreCase) ? s_serif
                : null;
            if (generic != null)
            {
                for (int i = 0; i < generic.Length && family == null; i++)
                {
                    family = FindFamily(generic[i]);
                    name = generic[i];
                }
            }
            else if (!name.Equals("sans-serif", StringComparison.OrdinalIgnoreCase) && !name.Equals("system-ui", StringComparison.OrdinalIgnoreCase))
            {
                family = FindFamily(name);
            }

            if (family != null)
            {
                familyName = name;
            }
        }

        bool borrowedSystem = family == null;
        if (borrowedSystem)
        {
            family = _systemFamily;
        }

        int weight = descriptor.Weight;
        int style = descriptor.Italic ? DW.DWRITE_FONT_STYLE_ITALIC : DW.DWRITE_FONT_STYLE_NORMAL;
        int stretch = DW.DWRITE_FONT_STRETCH_NORMAL;
        FontVariations? variations = descriptor.Variations;
        bool named = false;
        IDWriteFont* font = null;
        IDWriteFontFace* face = null;
        IDWriteFontFace5* face5 = null;
        IDWriteFontFace5* varied = null;
        IDWriteFontResource* resource = null;
        try
        {
            // A style name chooses the family's face of that name, or the face of that name in a family named after
            // the family and the style's other words, and the text formats name that family and match its own weight,
            // style and stretch; else an application's variable face's named instance of that name sets its axes, under
            // those the description sets; else the weight and slant its words name, already in the description, do.
            if (descriptor.StyleName is { } styleName && !borrowedSystem)
            {
                font = FontNamed(family, styleName);
                if (font == null)
                {
                    font = FontNamedInStyledFamily(familyName, styleName, ref familyName);
                }

                named = font != null;
                if (named)
                {
                    weight = font->GetWeight();
                    style = font->GetStyle();
                    stretch = font->GetStretch();
                }
                else if (NamedInstance(familyName, styleName) is { } instance)
                {
                    variations = instance.With(variations);
                }
            }

            if (font == null)
            {
                Com.Check(family->GetFirstMatchingFont(weight, stretch, style, &font), "IDWriteFontFamily::GetFirstMatchingFont");
            }

            Com.Check(font->CreateFontFace(&face), "IDWriteFont::CreateFontFace");
            face5 = (IDWriteFontFace5*)Com.Query(face, Iids.IDWriteFontFace5);
            if (face5 == null)
            {
                throw new InvalidOperationException("The font face does not implement IDWriteFontFace5.");
            }

            // The description's axes, and whether its optical size follows the size.
            DWRITE_FONT_AXIS_VALUE[]? axes = null;
            bool followsSize = false;
            float minOpticalSize = 0, maxOpticalSize = 0;
            if (face5->HasVariations() != 0 && face5->GetFontResource(&resource) >= 0 && resource != null)
            {
                if (descriptor.OpticalSizing == OpticalSizing.Auto && variations?.ValueOf(OpticalSizeTag) is null)
                {
                    followsSize = OpticalSizeRange(resource, out minOpticalSize, out maxOpticalSize);
                }

                if (variations is { } set)
                {
                    axes = new DWRITE_FONT_AXIS_VALUE[set.Count];
                    for (int i = 0; i < axes.Length; i++)
                    {
                        FontVariation setting = set.Settings[i];
                        axes[i] = new DWRITE_FONT_AXIS_VALUE { AxisTag = BinaryPrimitives.ReverseEndianness(setting.Tag), Value = setting.Value };
                    }

                    varied = Vary(face5, resource, axes);
                }

                // A face chosen by its name may be a named instance that the text formats' matching would not choose,
                // so they get every one of its axis values.
                if (named)
                {
                    axes = AxisValues(varied != null ? varied : face5);
                }
            }

            // The same family, weight, style and stretch select the same font when a text layout matches them.
            return Register(varied != null ? varied : face5, 1f, familyName, weight, style, stretch,
                axes, followsSize, minOpticalSize, maxOpticalSize);
        }
        finally
        {
            Com.Release(resource);
            Com.Release(varied);
            Com.Release(face5);
            Com.Release(face);
            Com.Release(font);
            if (!borrowedSystem)
            {
                Com.Release(family);
            }
        }
    }

    /// <summary>
    /// The family's font (+1) whose face name, or its own subfamily name (Win32 or typographic, which DirectWrite's
    /// face names, derived from its weight, stretch and style, may not be), in any of its languages, is the style name;
    /// null when none is.
    /// </summary>
    private static IDWriteFont* FontNamed(IDWriteFontFamily* family, string styleName)
    {
        uint count = family->GetFontCount();
        for (uint i = 0; i < count; i++)
        {
            IDWriteFont* font = null;
            try
            {
                if (family->GetFont(i, &font) < 0 || font == null)
                {
                    continue;
                }

                if (IsNamed(font, styleName))
                {
                    IDWriteFont* found = font;
                    font = null;
                    return found;
                }
            }
            finally
            {
                Com.Release(font);
            }
        }

        return null;
    }

    /// <summary>
    /// The font (+1) named the style name in a family of the collection whose name is the family's followed by more
    /// words; null when none is. DirectWrite's weight, stretch and style family model keeps a style name's other words
    /// in the family's name, so that a face styled "W300" or "Condensed Display" is in a family of its own ("Family
    /// W300"), not in the family it names. Only a style name the family does not have looks here.
    /// </summary>
    /// <param name="familyName">The family's name.</param>
    /// <param name="styleName">The style name.</param>
    /// <param name="styledFamilyName">Set to the name of the family the font is in, which the text formats then name.</param>
    private IDWriteFont* FontNamedInStyledFamily(string familyName, string styleName, ref string styledFamilyName)
    {
        uint count = _collection->GetFontFamilyCount();
        Span<char> buffer = stackalloc char[128];
        for (uint i = 0; i < count; i++)
        {
            IDWriteFontFamily* candidate = null;
            IDWriteLocalizedStrings* names = null;
            try
            {
                if (_collection->GetFontFamily(i, &candidate) < 0 || candidate == null
                    || candidate->GetFamilyNames(&names) < 0 || names == null)
                {
                    continue;
                }

                uint nameCount = names->GetCount();
                for (uint n = 0; n < nameCount; n++)
                {
                    uint length;
                    if (names->GetStringLength(n, &length) < 0 || length <= (uint)familyName.Length || length >= (uint)buffer.Length)
                    {
                        continue;
                    }

                    fixed (char* p = buffer)
                    {
                        if (names->GetString(n, p, length + 1) < 0)
                        {
                            continue;
                        }
                    }

                    ReadOnlySpan<char> name = buffer[..(int)length];
                    if (name[familyName.Length] != ' ' || !name.StartsWith(familyName, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    IDWriteFont* font = FontNamed(candidate, styleName);
                    if (font != null)
                    {
                        styledFamilyName = name.ToString();
                        return font;
                    }

                    break;
                }
            }
            finally
            {
                Com.Release(names);
                Com.Release(candidate);
            }
        }

        return null;
    }

    /// <summary>Whether the font's face name or one of its subfamily names is the style name.</summary>
    private static bool IsNamed(IDWriteFont* font, string styleName)
    {
        IDWriteLocalizedStrings* names = null;
        try
        {
            if (font->GetFaceNames(&names) >= 0 && names != null && HasString(names, styleName))
            {
                return true;
            }

            ReadOnlySpan<int> ids = [DW.DWRITE_INFORMATIONAL_STRING_WIN32_SUBFAMILY_NAMES, DW.DWRITE_INFORMATIONAL_STRING_TYPOGRAPHIC_SUBFAMILY_NAMES];
            foreach (int id in ids)
            {
                Com.Release(names);
                names = null;
                int exists = 0;
                if (font->GetInformationalStrings(id, &names, &exists) >= 0 && exists != 0 && names != null && HasString(names, styleName))
                {
                    return true;
                }
            }

            return false;
        }
        finally
        {
            Com.Release(names);
        }
    }

    /// <summary>Whether any of the strings is the text, ignoring case.</summary>
    private static bool HasString(IDWriteLocalizedStrings* strings, string text)
    {
        uint count = strings->GetCount();
        Span<char> buffer = stackalloc char[64];
        for (uint i = 0; i < count; i++)
        {
            uint length;
            if (strings->GetStringLength(i, &length) < 0 || length != (uint)text.Length || length >= (uint)buffer.Length)
            {
                continue;
            }

            fixed (char* p = buffer)
            {
                if (strings->GetString(i, p, length + 1) >= 0
                    && buffer[..(int)length].Equals(text, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>The axes of the named instance of an application's variable face in the family; null when none has it.</summary>
    private FontVariations? NamedInstance(string familyName, string styleName)
    {
        foreach (FontFaceInfo info in _appFaces)
        {
            if (info.IsVariable && info.Family.Equals(familyName, StringComparison.OrdinalIgnoreCase)
                && info.NamedInstance(styleName) is { } instance)
            {
                return instance;
            }
        }

        return null;
    }

    /// <summary>The range of a font's <c>opsz</c> axis; false when it has none.</summary>
    private static bool OpticalSizeRange(IDWriteFontResource* resource, out float min, out float max)
    {
        min = max = 0;
        uint count = Math.Min(resource->GetFontAxisCount(), 64u);
        DWRITE_FONT_AXIS_RANGE* ranges = stackalloc DWRITE_FONT_AXIS_RANGE[(int)count];
        if (count == 0 || resource->GetFontAxisRanges(ranges, count) < 0)
        {
            return false;
        }

        for (int i = 0; i < count; i++)
        {
            if (ranges[i].AxisTag == DWriteOpticalSizeTag && ranges[i].MaxValue > ranges[i].MinValue)
            {
                min = ranges[i].MinValue;
                max = ranges[i].MaxValue;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The face of a font at a face's own axis values with some set over them (+1), or null when DirectWrite declines.
    /// </summary>
    private static IDWriteFontFace5* Vary(IDWriteFontFace5* face, IDWriteFontResource* resource, DWRITE_FONT_AXIS_VALUE[] axes)
    {
        uint own = Math.Min(face->GetFontAxisValueCount(), 64u);
        int capacity = (int)own + axes.Length;
        Span<DWRITE_FONT_AXIS_VALUE> values = capacity <= 64 ? stackalloc DWRITE_FONT_AXIS_VALUE[capacity] : new DWRITE_FONT_AXIS_VALUE[capacity];
        int count = 0;
        fixed (DWRITE_FONT_AXIS_VALUE* p = values)
        {
            if (own > 0 && face->GetFontAxisValues(p, own) >= 0)
            {
                count = (int)own;
            }
        }

        foreach (DWRITE_FONT_AXIS_VALUE axis in axes)
        {
            int at = 0;
            while (at < count && values[at].AxisTag != axis.AxisTag)
            {
                at++;
            }

            values[at] = axis;
            if (at == count)
            {
                count++;
            }
        }

        IDWriteFontFace5* varied;
        fixed (DWRITE_FONT_AXIS_VALUE* p = values)
        {
            if (resource->CreateFontFace(face->GetSimulations(), p, (uint)count, &varied) < 0)
            {
                return null;
            }
        }

        return varied;
    }

    /// <summary>A face's axis values.</summary>
    private static DWRITE_FONT_AXIS_VALUE[] AxisValues(IDWriteFontFace5* face)
    {
        var values = new DWRITE_FONT_AXIS_VALUE[Math.Min(face->GetFontAxisValueCount(), 64u)];
        fixed (DWRITE_FONT_AXIS_VALUE* p = values)
        {
            return values.Length > 0 && face->GetFontAxisValues(p, (uint)values.Length) >= 0 ? values : [];
        }
    }

    /// <summary>An installed family by name (+1), or null if there is none.</summary>
    private IDWriteFontFamily* FindFamily(string name)
    {
        uint index;
        int exists;
        fixed (char* p = name)
        {
            Com.Check(_collection->FindFamilyName(p, &index, &exists), "IDWriteFontCollection::FindFamilyName");
        }

        if (exists == 0)
        {
            return null;
        }

        IDWriteFontFamily* family;
        Com.Check(_collection->GetFontFamily(index, &family), "IDWriteFontCollection::GetFontFamily");
        return family;
    }

    /// <summary>
    /// Finds or adds a face. The face is borrowed; the table takes its own reference if it adds it. A null family
    /// name means the format parameters are read from the face itself. The axes and the optical size range are the
    /// description's (see the remarks on the class).
    /// </summary>
    private FontId Register(IDWriteFontFace5* face, float scale, string? familyName, int weight, int style, int stretch,
        DWRITE_FONT_AXIS_VALUE[]? axes = null, bool followsSize = false, float minOpticalSize = 0, float maxOpticalSize = 0)
    {
        for (int i = 0; i < _faceCount; i++)
        {
            ref Face existing = ref _faces[i];
            if (existing.Scale == scale && existing.FollowsSize == followsSize
                && (existing.FontFace == face || existing.FontFace->FaceEquals(face->AsFontFace) != 0))
            {
                return new FontId(i);
            }
        }

        int simulations = face->GetSimulations();
        if (familyName == null)
        {
            IDWriteLocalizedStrings* names;
            Com.Check(face->GetFamilyNames(&names), "IDWriteFontFace3::GetFamilyNames");
            familyName = names->GetPreferredString();
            Com.Release(names);
            weight = face->GetWeight();
            style = face->GetStyle();
            stretch = face->GetStretch();

            // Ask for what the simulation produces, so that matching selects the simulated face again.
            if ((simulations & DW.DWRITE_FONT_SIMULATIONS_BOLD) != 0)
            {
                weight = Math.Max(weight, 700);
            }

            if ((simulations & DW.DWRITE_FONT_SIMULATIONS_OBLIQUE) != 0)
            {
                style = DW.DWRITE_FONT_STYLE_ITALIC;
            }
        }

        DWRITE_FONT_METRICS metrics;
        face->GetMetrics(&metrics);
        float unitsPerEm = metrics.DesignUnitsPerEm;

        if (_faceCount == _faces.Length)
        {
            Array.Resize(ref _faces, _faces.Length * 2);
        }

        Com.AddRef(face);
        _faces[_faceCount] = new Face
        {
            FontFace = face,
            Scale = scale,
            Ascent = metrics.Ascent / unitsPerEm,
            Descent = metrics.Descent / unitsPerEm,
            IsColor = face->IsColorFont() != 0,
            Simulations = simulations,
            FamilyName = familyName,
            Weight = weight,
            Style = style,
            Stretch = stretch,
            Axes = axes,
            FollowsSize = followsSize,
            MinOpticalSize = minOpticalSize,
            MaxOpticalSize = maxOpticalSize,
        };
        return new FontId(_faceCount++);
    }

    private void FlushRunFaces()
    {
        foreach (RunFaceKey key in _runFaces.Keys)
        {
            Com.Release((void*)key.Face);
        }

        _runFaces.Clear();
    }

    /// <summary>A registered face.</summary>
    internal struct Face
    {
        /// <summary>The face (owned).</summary>
        public IDWriteFontFace5* FontFace;

        /// <summary>The text format that selects it, or null until first needed (owned).</summary>
        public IDWriteTextFormat* Format;

        /// <summary>The em scale relative to the requested size; 1 except for scaled fallback faces.</summary>
        public float Scale;

        /// <summary>Ascent and descent per em (positive), from the font's metrics.</summary>
        public float Ascent;

        /// <inheritdoc cref="Ascent"/>
        public float Descent;

        /// <summary>Whether the face has colour glyphs (<c>IDWriteFontFace2::IsColorFont</c>).</summary>
        public bool IsColor;

        /// <summary>The <c>DWRITE_FONT_SIMULATIONS</c> flags.</summary>
        public int Simulations;

        /// <summary>The text format parameters that select the face.</summary>
        public string FamilyName;

        /// <inheritdoc cref="FamilyName"/>
        public int Weight;

        /// <inheritdoc cref="FamilyName"/>
        public int Style;

        /// <inheritdoc cref="FamilyName"/>
        public int Stretch;

        /// <summary>The axis values the description sets, in DirectWrite's tags; null for none.</summary>
        public DWRITE_FONT_AXIS_VALUE[]? Axes;

        /// <summary>Whether the optical size follows the size, within the axis's range.</summary>
        public bool FollowsSize;

        /// <summary>The <c>opsz</c> axis's range, when the optical size follows the size.</summary>
        public float MinOpticalSize;

        /// <inheritdoc cref="MinOpticalSize"/>
        public float MaxOpticalSize;

        /// <summary>The formats at the optical sizes used so far (owned), when it follows the size.</summary>
        public OpticalFormat[]? OpticalFormats;

        /// <summary>How many of <see cref="OpticalFormats"/> are made, and which goes next once all are.</summary>
        public int OpticalFormatCount;

        /// <inheritdoc cref="OpticalFormatCount"/>
        public int NextOpticalFormat;
    }

    /// <summary>A text format at one optical size.</summary>
    internal struct OpticalFormat
    {
        public float OpticalSize;
        public IDWriteTextFormat* Format;
    }

    private readonly struct RunFaceKey(nint face, int scale) : IEquatable<RunFaceKey>
    {
        public readonly nint Face = face;
        public readonly int Scale = scale;

        public bool Equals(RunFaceKey other) => Face == other.Face && Scale == other.Scale;

        public override bool Equals(object? obj) => obj is RunFaceKey other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(Face, Scale);
    }
}
