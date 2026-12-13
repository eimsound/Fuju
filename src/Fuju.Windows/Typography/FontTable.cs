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

    private readonly DWriteFactory* _factory;
    private IDWriteFontCollection* _collection;
    private readonly IDWriteFontFamily* _systemFamily;
    private readonly string _systemFamilyName;
    private readonly string _locale;

    private Face[] _faces = new Face[8];
    private int _faceCount;
    private readonly Dictionary<FontDescriptor, FontId> _resolved = [];
    private readonly Dictionary<RunFaceKey, FontId> _runFaces = [];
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
    /// regular, and weights are clamped to DirectWrite's 1 to 999.
    /// </summary>
    internal static FontDescriptor Normalize(in FontDescriptor descriptor) => new(
        string.IsNullOrEmpty(descriptor.Family) ? null : descriptor.Family,
        descriptor.Weight <= 0 ? 400 : Math.Min(descriptor.Weight, 999),
        descriptor.Italic);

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

    /// <summary>The text format that selects a face, created on first use (borrowed).</summary>
    public IDWriteTextFormat* GetFormat(ref Face face)
    {
        if (face.Format != null)
        {
            return face.Format;
        }

        IDWriteTextFormat* format;
        fixed (char* family = face.FamilyName)
        fixed (char* locale = _locale)
        {
            Com.Check(
                _factory->CreateTextFormat(family, _collection, face.Weight, face.Style, face.Stretch, ReferenceSize, locale, &format),
                "IDWriteFactory::CreateTextFormat");
        }

        Com.Check(format->SetWordWrapping(DW.DWRITE_WORD_WRAPPING_NO_WRAP), "IDWriteTextFormat::SetWordWrapping");
        face.Format = format;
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

        int style = descriptor.Italic ? DW.DWRITE_FONT_STYLE_ITALIC : DW.DWRITE_FONT_STYLE_NORMAL;
        IDWriteFont* font = null;
        IDWriteFontFace* face = null;
        IDWriteFontFace5* face5 = null;
        try
        {
            Com.Check(family->GetFirstMatchingFont(descriptor.Weight, DW.DWRITE_FONT_STRETCH_NORMAL, style, &font), "IDWriteFontFamily::GetFirstMatchingFont");
            Com.Check(font->CreateFontFace(&face), "IDWriteFont::CreateFontFace");
            face5 = (IDWriteFontFace5*)Com.Query(face, Iids.IDWriteFontFace5);
            if (face5 == null)
            {
                throw new InvalidOperationException("The font face does not implement IDWriteFontFace5.");
            }

            // The same family, weight, style and stretch select the same font when a text layout matches them.
            return Register(face5, 1f, familyName, descriptor.Weight, style, DW.DWRITE_FONT_STRETCH_NORMAL);
        }
        finally
        {
            Com.Release(face5);
            Com.Release(face);
            Com.Release(font);
            if (!borrowedSystem)
            {
                Com.Release(family);
            }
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
    /// name means the format parameters are read from the face itself.
    /// </summary>
    private FontId Register(IDWriteFontFace5* face, float scale, string? familyName, int weight, int style, int stretch)
    {
        for (int i = 0; i < _faceCount; i++)
        {
            ref Face existing = ref _faces[i];
            if (existing.Scale == scale && (existing.FontFace == face || existing.FontFace->FaceEquals(face->AsFontFace) != 0))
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
