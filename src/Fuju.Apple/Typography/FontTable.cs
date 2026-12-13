using Fuju.Apple.Interop;
using Fuju.Apple.Typography.Interop;
using Fuju.Typography;

namespace Fuju.Apple.Typography;

/// <summary>
/// The faces a <see cref="CoreTextSystem"/> knows, indexed by <see cref="FontId"/>, and the caches of
/// Core Text objects derived from them.
/// </summary>
/// <remarks>
/// <para>
/// A face is identified by its PostScript name together with its variation-axis values, excluding the
/// optical-size axis (<c>opsz</c>), and by how its optical size is set. Core Text sets <c>opsz</c> from the point
/// size automatically, so two sizes of the system font are the same face while its weights (<c>wght</c>) are not;
/// a face whose description turns optical sizing off, or sets <c>opsz</c> itself, is a face of its own. Whenever a
/// face is needed at a size it is recreated from the stored font with <c>CTFontCreateCopyWithAttributes</c>, which
/// derives size-dependent properties (optical size, tracking) exactly as Core Text does for the font it shaped with;
/// optical sizing off is <c>kCTFontOpticalSizeAttribute</c> <c>none</c> there.
/// </para>
/// <para>
/// A run's features go on the sized font (<c>kCTFontFeatureSettingsAttribute</c>) and, since Core Text does not pass a
/// font's settings to the faces it falls back to, on each face of an explicit cascade list made from the default one
/// for the run's language. <c>kern</c> off is <c>kCTKernAttributeName</c> 0 on the text as well: Core Text keeps
/// kerning whatever the setting.
/// </para>
/// <para>
/// Ownership: every stored pointer is a +1 reference owned by this table and released in
/// <see cref="Dispose"/> or when a bounded cache is flushed. Not thread-safe; UI thread only.
/// </para>
/// </remarks>
internal sealed unsafe class FontTable : IDisposable
{
    /// <summary>The size at which resolved faces are first created. Arbitrary: faces are always re-sized before use.</summary>
    private const double ReferenceSize = 16;

    /// <summary>The variation-axis tag <c>'opsz'</c>.</summary>
    private const int OpticalSizeAxisTag = ('o' << 24) | ('p' << 16) | ('s' << 8) | 'z';

    /// <summary>The variation-axis tag <c>'wght'</c>.</summary>
    private const int WeightAxisTag = ('w' << 24) | ('g' << 16) | ('h' << 8) | 't';

    /// <summary>The feature tag <c>'kern'</c>.</summary>
    private const uint KernFeatureTag = ('k' << 24) | ('e' << 16) | ('r' << 8) | 'n';

    /// <summary>A face's optical size when it follows the size, as Core Text sets it by default.</summary>
    private const float FollowsSize = float.NaN;

    /// <summary>A face's optical size when optical sizing is off: the axis's default.</summary>
    private const float OpticalSizingOff = 0;

    /// <summary>Upper bound on cached sized fonts and on remembered run fonts before a flush.</summary>
    private const int CacheLimit = 256;

    private Face[] _faces = new Face[8];
    private int _faceCount;

    private readonly Dictionary<FontDescriptor, FontId> _resolved = [];
    private readonly Dictionary<SizedKey, SizedFont> _sized = [];

    /// <summary>
    /// Run fonts seen during shaping, keyed by <c>CFHash</c>, each with a retained representative and its face.
    /// Core Text hands out a new <c>CTFont</c> object for a fallback font on every line, equal to the previous
    /// one by <c>CFEqual</c> but not by address, so the cache compares by value.
    /// </summary>
    private readonly Dictionary<nuint, RunFont> _runFonts = [];

    /// <summary>
    /// The faces of the application's own fonts (<see cref="AddFont"/>), each a +1 descriptor; an array made on first use,
    /// so that an application without fonts of its own carries no list of them.
    /// </summary>
    private AppFace[]? _appFaces;
    private int _appFaceCount;

    /// <summary>
    /// <see cref="CreateAppFont"/>, set by <see cref="AddFont"/>: through a delegate, so that the matching is in an
    /// application only if it loads a font.
    /// </summary>
    private AppFontMatch? _matchApp;

    private delegate nint AppFontMatch(string family, int weight, bool italic);

    private readonly void* _opticalSizeKey;
    private readonly void* _familyMandatorySet;
    private bool _disposed;

    public FontTable()
    {
        int tag = OpticalSizeAxisTag;
        _opticalSizeKey = CF.CFNumberCreate(null, CF.kCFNumberSInt32Type, &tag);

        void* familyKey = DataSymbols.kCTFontFamilyNameAttribute;
        _familyMandatorySet = CF.CFSetCreate(null, &familyKey, 1, DataSymbols.kCFTypeSetCallBacks);

        // Face 0 is always the regular system interface font, so default(FontId) is meaningful.
        Resolve(new FontDescriptor(null, 400, false));
    }

    /// <summary>The number of faces registered so far.</summary>
    public int Count => _faceCount;

    /// <summary>
    /// Adds the faces of a font file. Core Text makes descriptors from the data that take part in no matching
    /// (<c>CTFontManagerCreateFontDescriptorsFromData</c>), so the table matches their families itself, before the
    /// installed ones; nothing is registered with the system.
    /// </summary>
    /// <exception cref="ArgumentException">Core Text cannot read the data.</exception>
    public void AddFont(ReadOnlySpan<byte> data)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        FontFaceInfo[] faces = FontFaceInfo.Read(data);
        void* cfData;
        fixed (byte* p = data)
        {
            cfData = CF.CFDataCreate(null, p, data.Length);
        }

        void* descriptors = CoreText.CTFontManagerCreateFontDescriptorsFromData(cfData);
        CF.Release(cfData);
        nint count = descriptors == null ? 0 : CF.CFArrayGetCount(descriptors);
        try
        {
            if (count == 0)
            {
                throw new ArgumentException("Core Text cannot read the font.", nameof(data));
            }

            for (nint i = 0; i < count; i++)
            {
                void* descriptor = CF.CFArrayGetValueAtIndex(descriptors, i);
                FontFaceInfo info = faces[Math.Min((int)i, faces.Length - 1)];
                _appFaces ??= new AppFace[4];
                if (_appFaceCount == _appFaces.Length)
                {
                    Array.Resize(ref _appFaces, _appFaceCount * 2);
                }

                _appFaces[_appFaceCount++] = new AppFace(CoreFoundation.CFRetain(descriptor), info);
            }
        }
        finally
        {
            CF.Release(descriptors);
        }

        // A family that resolved to the interface font before may be one of these.
        _matchApp ??= (family, weight, italic) => (nint)CreateAppFont(family, weight, italic);
        _resolved.Clear();
    }

    /// <summary>Maps a descriptor to a face, creating it on first use. Never fails.</summary>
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
            void* font = CreateFont(normalized);
            try
            {
                id = Register(font, OpticalSizeOf(normalized));
            }
            finally
            {
                CF.Release(font);
            }

            _resolved.Add(normalized, id);
        }

        _resolved.TryAdd(descriptor, id);
        return id;
    }

    /// <summary>
    /// Gives equivalent descriptors one form: an empty family is the system font, and a weight of zero or less
    /// is regular. The latter matters because <c>new FontDescriptor()</c> on a struct is
    /// <c>default</c>, whose weight is 0 rather than the constructor's default of 400.
    /// </summary>
    internal static FontDescriptor Normalize(in FontDescriptor descriptor) => new(
        string.IsNullOrEmpty(descriptor.Family) ? null : descriptor.Family,
        descriptor.Weight <= 0 ? 400 : Math.Min(descriptor.Weight, 1000),
        descriptor.Italic,
        descriptor.Variations,
        descriptor.OpticalSizing);

    /// <summary>How a description sets its face's optical size: its own <c>opsz</c>, off, or following the size.</summary>
    private static float OpticalSizeOf(in FontDescriptor descriptor) =>
        descriptor.Variations?.ValueOf(OpticalSizeAxisTag) is float set ? set
        : descriptor.OpticalSizing == OpticalSizing.None ? OpticalSizingOff : FollowsSize;

    /// <summary>Whether a face draws colour glyphs (for example Apple Color Emoji).</summary>
    public bool IsColor(FontId id) => FaceAt(id).IsColor;

    /// <summary>The face's PostScript name. Allocates; for diagnostics and tests.</summary>
    public string PostScriptName(FontId id) => CF.ToManagedString(FaceAt(id).PostScriptName);

    /// <summary>
    /// Returns the face at a given size, with a cached attribute dictionary for attributed strings that also carries a
    /// language (<c>kCTLanguageAttributeName</c>, which decides the fallback cascade for Han ideographs among other
    /// things) when one is given, and with a run's features (see the remarks on the class). The references are borrowed:
    /// they stay valid until the next call that may flush the cache.
    /// </summary>
    public SizedFont GetSized(FontId id, float size, string? language = null, FontFeatures? features = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var key = new SizedKey(id.Value, size, language, features);
        if (_sized.TryGetValue(key, out SizedFont sized))
        {
            return sized;
        }

        ref Face face = ref FaceAt(id);
        if (_sized.Count >= CacheLimit)
        {
            FlushSized();
        }

        void* descriptor = CreateSizedDescriptor(face, language, features);
        void* font = CoreText.CTFontCreateCopyWithAttributes(face.Font, size, null, descriptor);
        CF.Release(descriptor);

        void* tag = language is null ? null : CF.CreateString(language);
        float zero = 0;
        void* noKerning = features?.ValueOf(KernFeatureTag) == 0 ? CF.CFNumberCreate(null, CF.kCFNumberFloat32Type, &zero) : null;
        void** keys = stackalloc void*[3];
        void** values = stackalloc void*[3];
        int count = 0;
        keys[count] = DataSymbols.kCTFontAttributeName;
        values[count++] = font;
        if (tag != null)
        {
            keys[count] = DataSymbols.kCTLanguageAttributeName;
            values[count++] = tag;
        }

        if (noKerning != null)
        {
            keys[count] = DataSymbols.kCTKernAttributeName;
            values[count++] = noKerning;
        }

        void* attributes = CF.CFDictionaryCreate(
            null, keys, values, count, DataSymbols.kCFTypeDictionaryKeyCallBacks, DataSymbols.kCFTypeDictionaryValueCallBacks);
        CF.Release(tag);
        CF.Release(noKerning);
        sized = new SizedFont(font, attributes);
        _sized.Add(key, sized);
        return sized;
    }

    /// <summary>
    /// The attributes a face takes at a size beyond the size (+1), or null when it takes none: optical sizing off, and a
    /// run's features on it and on the faces of its cascade.
    /// </summary>
    private static void* CreateSizedDescriptor(in Face face, string? language, FontFeatures? features)
    {
        bool off = face.OpticalSize == OpticalSizingOff && DataSymbols.kCTFontOpticalSizeAttribute != null;
        if (!off && features is null)
        {
            return null;
        }

        void* none = off ? CF.CreateString("none") : null;
        void* settings = features is null ? null : CreateFeatureSettings(features);
        void* cascade = settings is null ? null : CreateFeatureCascade(face.Font, language, settings);
        void** keys = stackalloc void*[3];
        void** values = stackalloc void*[3];
        int count = 0;
        if (none != null)
        {
            keys[count] = DataSymbols.kCTFontOpticalSizeAttribute;
            values[count++] = none;
        }

        if (settings != null)
        {
            keys[count] = DataSymbols.kCTFontFeatureSettingsAttribute;
            values[count++] = settings;
        }

        if (cascade != null)
        {
            keys[count] = DataSymbols.kCTFontCascadeListAttribute;
            values[count++] = cascade;
        }

        void* attributes = CF.CFDictionaryCreate(
            null, keys, values, count, DataSymbols.kCFTypeDictionaryKeyCallBacks, DataSymbols.kCFTypeDictionaryValueCallBacks);
        void* descriptor = CoreText.CTFontDescriptorCreateWithAttributes(attributes);
        CF.Release(attributes);
        CF.Release(none);
        CF.Release(settings);
        CF.Release(cascade);
        return descriptor;
    }

    /// <summary>A <c>kCTFontFeatureSettingsAttribute</c> array of OpenType settings (+1).</summary>
    private static void* CreateFeatureSettings(FontFeatures features)
    {
        ReadOnlySpan<FontFeature> list = features.Settings;
        void** settings = stackalloc void*[Math.Min(list.Length, 64)];
        int count = 0;
        void** keys = stackalloc void*[2] { DataSymbols.kCTFontOpenTypeFeatureTag, DataSymbols.kCTFontOpenTypeFeatureValue };
        void** values = stackalloc void*[2];
        for (int i = 0; i < list.Length && count < 64; i++)
        {
            int value = list[i].Value;
            values[0] = CF.CreateString(list[i].TagName);
            values[1] = CF.CFNumberCreate(null, CF.kCFNumberSInt32Type, &value);
            settings[count++] = CF.CFDictionaryCreate(
                null, keys, values, 2, DataSymbols.kCFTypeDictionaryKeyCallBacks, DataSymbols.kCFTypeDictionaryValueCallBacks);
            CF.Release(values[0]);
            CF.Release(values[1]);
        }

        void* array = CF.CFArrayCreate(null, settings, count, DataSymbols.kCFTypeArrayCallBacks);
        for (int i = 0; i < count; i++)
        {
            CF.Release(settings[i]);
        }

        return array;
    }

    /// <summary>
    /// The default cascade of a font for a language, each face with the feature settings (+1); null when there is none.
    /// </summary>
    private static void* CreateFeatureCascade(void* font, string? language, void* settings)
    {
        void* tag = language is null ? null : CF.CreateString(language);
        void* languages = tag is null ? null : CF.CFArrayCreate(null, &tag, 1, DataSymbols.kCFTypeArrayCallBacks);
        void* defaults = CoreText.CTFontCopyDefaultCascadeListForLanguages(font, languages);
        CF.Release(languages);
        CF.Release(tag);
        nint count = defaults == null ? 0 : CF.CFArrayGetCount(defaults);
        if (count == 0)
        {
            CF.Release(defaults);
            return null;
        }

        void* key = DataSymbols.kCTFontFeatureSettingsAttribute;
        void* attributes = CF.CFDictionaryCreate(
            null, &key, &settings, 1, DataSymbols.kCFTypeDictionaryKeyCallBacks, DataSymbols.kCFTypeDictionaryValueCallBacks);
        void*[] featured = new void*[count];
        for (nint i = 0; i < count; i++)
        {
            featured[i] = CoreText.CTFontDescriptorCreateCopyWithAttributes(CF.CFArrayGetValueAtIndex(defaults, i), attributes);
        }

        void* cascade;
        fixed (void** p = featured)
        {
            cascade = CF.CFArrayCreate(null, p, count, DataSymbols.kCFTypeArrayCallBacks);
        }

        foreach (void* d in featured)
        {
            CF.Release(d);
        }

        CF.Release(attributes);
        CF.Release(defaults);
        return cascade;
    }

    /// <summary>
    /// Maps the font Core Text chose for a run to a face, registering fallback faces on first sight.
    /// </summary>
    /// <param name="runFont">The run's <c>kCTFontAttributeName</c> value (borrowed).</param>
    /// <param name="requested">The face the line was shaped with.</param>
    /// <param name="requestedSized">That face at the shaping size.</param>
    public FontId MapRunFont(void* runFont, FontId requested, void* requestedSized)
    {
        if (runFont == null || runFont == requestedSized)
        {
            return requested;
        }

        nuint hash = CF.CFHash(runFont);
        if (_runFonts.TryGetValue(hash, out RunFont seen))
        {
            if (seen.Font == runFont || CF.CFEqual(seen.Font, runFont) != 0)
            {
                return seen.Face;
            }

            // A hash collision between different fonts: correct but uncached.
            return CF.CFEqual(runFont, requestedSized) != 0 ? requested : Register(runFont, FollowsSize);
        }

        FontId id = CF.CFEqual(runFont, requestedSized) != 0 ? requested : Register(runFont, FollowsSize);
        if (_runFonts.Count >= CacheLimit)
        {
            FlushRunFonts();
        }

        _runFonts.Add(hash, new RunFont(CoreFoundation.CFRetain(runFont), id));
        return id;
    }

    /// <summary>Releases every Core Text object the table owns.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        FlushSized();
        FlushRunFonts();
        for (int i = 0; i < _faceCount; i++)
        {
            ref Face face = ref _faces[i];
            CF.Release(face.Font);
            CF.Release(face.PostScriptName);
            CF.Release(face.VariationKey);
            face = default;
        }

        _faceCount = 0;
        for (int i = 0; i < _appFaceCount; i++)
        {
            CF.Release(_appFaces![i].Descriptor);
        }

        _appFaceCount = 0;
        CF.Release(_opticalSizeKey);
        CF.Release(_familyMandatorySet);
    }

    private ref Face FaceAt(FontId id)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if ((uint)id.Value >= (uint)_faceCount)
        {
            throw new ArgumentOutOfRangeException(nameof(id), id.Value, "The font was not produced by this text system.");
        }

        return ref _faces[id.Value];
    }

    /// <summary>
    /// Finds or adds the face of a font whose optical size is set as given (see <see cref="OpticalSizeOf"/>). The font is
    /// borrowed; the table retains it if added.
    /// </summary>
    private FontId Register(void* font, float opticalSize)
    {
        void* postScriptName = CoreText.CTFontCopyPostScriptName(font);
        void* variationKey = CreateVariationKey(font);
        for (int i = 0; i < _faceCount; i++)
        {
            ref Face face = ref _faces[i];
            if (CF.CFEqual(face.PostScriptName, postScriptName) != 0 && SameVariations(face.VariationKey, variationKey)
                && face.OpticalSize.Equals(opticalSize))
            {
                CF.Release(postScriptName);
                CF.Release(variationKey);
                return new FontId(i);
            }
        }

        if (_faceCount == _faces.Length)
        {
            Array.Resize(ref _faces, _faces.Length * 2);
        }

        bool isColor = (CoreText.CTFontGetSymbolicTraits(font) & CoreText.kCTFontTraitColorGlyphs) != 0;
        _faces[_faceCount] = new Face(CoreFoundation.CFRetain(font), postScriptName, variationKey, isColor, opticalSize);
        return new FontId(_faceCount++);
    }

    private static bool SameVariations(void* a, void* b) =>
        a == b || (a != null && b != null && CF.CFEqual(a, b) != 0);

    /// <summary>The font's variation-axis values without the optical-size axis, or null if none remain.</summary>
    private void* CreateVariationKey(void* font)
    {
        void* variation = CoreText.CTFontCopyVariation(font);
        if (variation == null)
        {
            return null;
        }

        void* key = CF.CFDictionaryCreateMutableCopy(null, 0, variation);
        CF.Release(variation);
        CF.CFDictionaryRemoveValue(key, _opticalSizeKey);
        if (CF.CFDictionaryGetCount(key) == 0)
        {
            CF.Release(key);
            return null;
        }

        return key;
    }

    /// <summary>Creates the font for a descriptor (+1), at its variation axes. Never returns null.</summary>
    private void* CreateFont(in FontDescriptor descriptor)
    {
        void* font = CreateFaceFont(descriptor);
        return descriptor.Variations is { } variations ? ApplyVariations(font, variations) : font;
    }

    /// <summary>The font (+1) at the axis values given, over those it has; the font itself when Core Text declines them.</summary>
    private static void* ApplyVariations(void* font, FontVariations variations)
    {
        void* descriptor = CoreText.CTFontCopyFontDescriptor(font);
        foreach (FontVariation setting in variations.Settings)
        {
            uint tag = setting.Tag;
            void* axis = CF.CFNumberCreate(null, CF.kCFNumberSInt32Type, &tag);
            void* varied = CoreText.CTFontDescriptorCreateCopyWithVariation(descriptor, axis, setting.Value);
            CF.Release(axis);
            if (varied != null)
            {
                CF.Release(descriptor);
                descriptor = varied;
            }
        }

        void* result = CoreText.CTFontCreateWithFontDescriptor(descriptor, ReferenceSize, null);
        CF.Release(descriptor);
        if (result == null)
        {
            return font;
        }

        CF.Release(font);
        return result;
    }

    /// <summary>
    /// The face for a descriptor's family, weight and slant (+1): an application's family first, then an installed one;
    /// the generic families are the interface font's designs (<c>sans-serif</c> and <c>system-ui</c> the interface font,
    /// <c>serif</c> New York, <c>monospace</c> SF Mono). Never returns null.
    /// </summary>
    private void* CreateFaceFont(in FontDescriptor descriptor)
    {
        void* traits = CreateTraits(WeightTrait(descriptor.Weight), descriptor.Italic);
        bool regular = descriptor.Weight == 400 && !descriptor.Italic;
        try
        {
            if (!string.IsNullOrEmpty(descriptor.Family))
            {
                if (GenericDesign(descriptor.Family, out void* design))
                {
                    void* system = CreateSystemFont(traits, regular);
                    return design == null ? system : CreateDesignFont(system, design);
                }

                void* font = _matchApp is { } match ? (void*)match(descriptor.Family, descriptor.Weight, descriptor.Italic) : null;
                if (font != null)
                {
                    return font;
                }

                font = CreateFamilyFont(descriptor.Family, traits);
                if (font != null)
                {
                    return font;
                }
            }

            return CreateSystemFont(traits, regular);
        }
        finally
        {
            CF.Release(traits);
        }
    }

    /// <summary>
    /// Whether a family is a generic one the interface font stands for, and the system design it takes (null: the
    /// interface font as it is, or a design the system lacks).
    /// </summary>
    private static bool GenericDesign(string family, out void* design)
    {
        design = null;
        if (family.Equals("sans-serif", StringComparison.OrdinalIgnoreCase) || family.Equals("system-ui", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (family.Equals("serif", StringComparison.OrdinalIgnoreCase))
        {
            design = DataSymbols.SystemDesignSerif;
            return true;
        }

        if (family.Equals("monospace", StringComparison.OrdinalIgnoreCase))
        {
            design = DataSymbols.SystemDesignMonospaced;
            return true;
        }

        return false;
    }

    /// <summary>
    /// The interface font at a weight and slant in a system design (+1), through the font descriptor's
    /// <c>fontDescriptorWithDesign:</c>, which keeps the weight and slant; the font itself where the system has no such
    /// design. Consumes <paramref name="system"/>.
    /// </summary>
    private static void* CreateDesignFont(void* system, void* design)
    {
        void* descriptor = CoreText.CTFontCopyFontDescriptor(system);
        nint selector = ObjC.Sel("fontDescriptorWithDesign:"u8);
        nint designed = ObjC.class_getInstanceMethod(ObjC.object_getClass((nint)descriptor), selector) == 0
            ? 0
            : Msg.Id((nint)descriptor, selector, (nint)design);
        void* font = designed == 0 ? null : CoreText.CTFontCreateWithFontDescriptor((void*)designed, ReferenceSize, null);
        CF.Release(descriptor);
        if (font == null)
        {
            return system;
        }

        CF.Release(system);
        return font;
    }

    /// <summary>
    /// The face of an application's family nearest a weight and slant (+1), or null if no such family was added: the
    /// slant first, then the nearest weight class; a variable face is set to the weight on its <c>wght</c> axis.
    /// </summary>
    private void* CreateAppFont(string family, int weight, bool italic)
    {
        int best = -1;
        int bestScore = int.MaxValue;
        for (int i = 0; i < _appFaceCount; i++)
        {
            FontFaceInfo info = _appFaces![i].Info;
            if (!string.Equals(info.Family, family, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(info.LegacyFamily, family, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            int score = (info.Italic == italic ? 0 : 10_000) + (info.IsVariable ? 0 : Math.Abs(info.Weight - weight));
            if (score < bestScore)
            {
                bestScore = score;
                best = i;
            }
        }

        if (best < 0)
        {
            return null;
        }

        AppFace face = _appFaces![best];
        void* descriptor = face.Descriptor;
        void* varied = null;
        if (face.Info.IsVariable)
        {
            int tag = WeightAxisTag;
            void* axis = CF.CFNumberCreate(null, CF.kCFNumberSInt32Type, &tag);
            varied = CoreText.CTFontDescriptorCreateCopyWithVariation(descriptor, axis, weight);
            CF.Release(axis);
            if (varied != null)
            {
                descriptor = varied;
            }
        }

        void* font = CoreText.CTFontCreateWithFontDescriptor(descriptor, ReferenceSize, null);
        CF.Release(varied);
        return font;
    }

    /// <summary>The best face of an installed family for the given traits, or null if the family is unknown.</summary>
    private void* CreateFamilyFont(string family, void* traits)
    {
        void* name = CF.CreateString(family);
        void** keys = stackalloc void*[2] { DataSymbols.kCTFontFamilyNameAttribute, DataSymbols.kCTFontTraitsAttribute };
        void** values = stackalloc void*[2] { name, traits };
        void* attributes = CF.CFDictionaryCreate(
            null, keys, values, 2, DataSymbols.kCFTypeDictionaryKeyCallBacks, DataSymbols.kCFTypeDictionaryValueCallBacks);
        void* descriptor = CoreText.CTFontDescriptorCreateWithAttributes(attributes);

        // Without a mandatory family, matching never fails: an unknown family silently becomes Helvetica.
        void* match = CoreText.CTFontDescriptorCreateMatchingFontDescriptor(descriptor, _familyMandatorySet);
        void* font = match == null ? null : CoreText.CTFontCreateWithFontDescriptor(match, ReferenceSize, null);

        CF.Release(match);
        CF.Release(descriptor);
        CF.Release(attributes);
        CF.Release(name);
        return font;
    }

    /// <summary>The system interface font with the given traits.</summary>
    private static void* CreateSystemFont(void* traits, bool regular)
    {
        void* system = CoreText.CTFontCreateUIFontForLanguage(CoreText.kCTFontUIFontSystem, ReferenceSize, null);
        if (regular)
        {
            return system;
        }

        void* key = DataSymbols.kCTFontTraitsAttribute;
        void* attributes = CF.CFDictionaryCreate(
            null, &key, &traits, 1, DataSymbols.kCFTypeDictionaryKeyCallBacks, DataSymbols.kCFTypeDictionaryValueCallBacks);
        void* systemDescriptor = CoreText.CTFontCopyFontDescriptor(system);
        void* descriptor = CoreText.CTFontDescriptorCreateCopyWithAttributes(systemDescriptor, attributes);
        void* font = descriptor == null ? null : CoreText.CTFontCreateWithFontDescriptor(descriptor, ReferenceSize, null);

        CF.Release(descriptor);
        CF.Release(systemDescriptor);
        CF.Release(attributes);
        if (font == null)
        {
            return system;
        }

        CF.Release(system);
        return font;
    }

    /// <summary>A <c>kCTFontTraitsAttribute</c> dictionary (+1).</summary>
    private static void* CreateTraits(double weight, bool italic)
    {
        uint symbolic = italic ? CoreText.kCTFontTraitItalic : 0;
        void* weightNumber = CF.CFNumberCreate(null, CF.kCFNumberDoubleType, &weight);
        void* symbolicNumber = CF.CFNumberCreate(null, CF.kCFNumberSInt32Type, &symbolic);
        void** keys = stackalloc void*[2] { DataSymbols.kCTFontWeightTrait, DataSymbols.kCTFontSymbolicTrait };
        void** values = stackalloc void*[2] { weightNumber, symbolicNumber };
        void* traits = CF.CFDictionaryCreate(
            null, keys, values, 2, DataSymbols.kCFTypeDictionaryKeyCallBacks, DataSymbols.kCFTypeDictionaryValueCallBacks);
        CF.Release(weightNumber);
        CF.Release(symbolicNumber);
        return traits;
    }

    /// <summary>
    /// Maps a 100 to 900 weight to Core Text's normalised weight trait, interpolating between the
    /// values AppKit uses for its named weights (<c>NSFontWeightUltraLight</c> to <c>NSFontWeightBlack</c>).
    /// </summary>
    private static double WeightTrait(int weight)
    {
        ReadOnlySpan<double> named = [-0.8, -0.6, -0.4, 0.0, 0.23, 0.3, 0.4, 0.56, 0.62];
        int w = Math.Clamp(weight, 100, 900);
        int index = (w - 100) / 100;
        if (index == named.Length - 1)
        {
            return named[index];
        }

        double t = (w - 100 - (index * 100)) / 100.0;
        return named[index] + ((named[index + 1] - named[index]) * t);
    }

    private void FlushSized()
    {

        foreach (SizedFont sized in _sized.Values)
        {
            CF.Release(sized.Attributes);
            CF.Release(sized.Font);
        }

        _sized.Clear();
    }

    private void FlushRunFonts()
    {
        foreach (RunFont seen in _runFonts.Values)
        {
            CF.Release(seen.Font);
        }

        _runFonts.Clear();
    }

    private readonly struct AppFace(void* descriptor, FontFaceInfo info)
    {
        public readonly void* Descriptor = descriptor;
        public readonly FontFaceInfo Info = info;
    }

    private readonly struct RunFont(void* font, FontId face)
    {
        public readonly void* Font = font;
        public readonly FontId Face = face;
    }

    private readonly struct Face(void* font, void* postScriptName, void* variationKey, bool isColor, float opticalSize)
    {
        public readonly void* Font = font;
        public readonly void* PostScriptName = postScriptName;
        public readonly void* VariationKey = variationKey;
        public readonly bool IsColor = isColor;

        /// <summary>How the face's optical size is set: <see cref="FollowsSize"/>, <see cref="OpticalSizingOff"/> or its own <c>opsz</c>.</summary>
        public readonly float OpticalSize = opticalSize;
    }

    private readonly struct SizedKey(int face, float size, string? language, FontFeatures? features) : IEquatable<SizedKey>
    {
        private readonly int _face = face;
        private readonly float _size = size;
        private readonly string? _language = language;
        private readonly FontFeatures? _features = features;

        public bool Equals(SizedKey other) =>
            _face == other._face && _size.Equals(other._size) && string.Equals(_language, other._language, StringComparison.Ordinal)
            && Equals(_features, other._features);

        public override bool Equals(object? obj) => obj is SizedKey other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(_face, _size, _language?.Length ?? 0, _features?.GetHashCode() ?? 0);
    }
}

/// <summary>A face at one size: the <c>CTFont</c> and a <c>{ kCTFontAttributeName: font }</c> dictionary. Borrowed.</summary>
internal readonly unsafe struct SizedFont(void* font, void* attributes)
{
    public readonly void* Font = font;
    public readonly void* Attributes = attributes;
}
