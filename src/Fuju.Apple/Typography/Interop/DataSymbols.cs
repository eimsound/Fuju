using System.Runtime.InteropServices;
using Fuju.Apple.Interop;

namespace Fuju.Apple.Typography.Interop;

/// <summary>
/// The exported data symbols (constant <c>CFString</c> keys and callback tables) the text system needs.
/// </summary>
/// <remarks>
/// <para>
/// A <c>[LibraryImport]</c> can only bind functions, so data symbols are looked up once with
/// <c>dlsym</c>. <c>dlopen</c> and <c>dlsym</c> are themselves directly bound functions of libSystem,
/// and the libraries are named through <see cref="Libraries"/> as everywhere else. The frameworks are
/// already loaded at this point (directly linked under Native AOT, loaded by the first import on the
/// JIT runtime, and in any case <c>dlopen</c> loads them), so the lookups cannot fail on a supported
/// system; if one does, the type initialiser throws rather than letting a null key reach Core Text.
/// </para>
/// <para>The values are immortal constants owned by the frameworks; they are never retained or released.</para>
/// </remarks>
internal static unsafe partial class DataSymbols
{
    /// <summary><c>RTLD_LAZY</c> from <c>dlfcn.h</c>.</summary>
    internal const int RTLD_LAZY = 0x1;

    /// <summary><c>RTLD_DEFAULT</c>: every image loaded, for a symbol of a framework that is loaded by name.</summary>
    private static readonly void* RTLD_DEFAULT = (void*)-2;

    /// <summary><c>kCTFontAttributeName</c>: the attributed-string key for a <c>CTFont</c>.</summary>
    public static readonly void* kCTFontAttributeName;

    /// <summary><c>kCTFontFamilyNameAttribute</c>.</summary>
    public static readonly void* kCTFontFamilyNameAttribute;

    /// <summary><c>kCTFontTraitsAttribute</c>.</summary>
    public static readonly void* kCTFontTraitsAttribute;

    /// <summary><c>kCTLanguageAttributeName</c>: the attributed-string key for the text's language, a locale identifier.</summary>
    public static readonly void* kCTLanguageAttributeName;

    /// <summary><c>kCTKernAttributeName</c>: the attributed-string key for kerning; 0 turns the font's kerning off.</summary>
    public static readonly void* kCTKernAttributeName;

    /// <summary><c>kCTFontFeatureSettingsAttribute</c>: an array of feature settings, each a dictionary.</summary>
    public static readonly void* kCTFontFeatureSettingsAttribute;

    /// <summary><c>kCTFontOpenTypeFeatureTag</c>: a feature setting's OpenType tag, a <c>CFString</c>.</summary>
    public static readonly void* kCTFontOpenTypeFeatureTag;

    /// <summary><c>kCTFontOpenTypeFeatureValue</c>: a feature setting's value, a <c>CFNumber</c>.</summary>
    public static readonly void* kCTFontOpenTypeFeatureValue;

    /// <summary><c>kCTFontCascadeListAttribute</c>: the descriptors of the faces a font falls back to, in order.</summary>
    public static readonly void* kCTFontCascadeListAttribute;

    /// <summary>
    /// <c>kCTFontOpticalSizeAttribute</c>: how a font's optical size follows its size; the string <c>none</c> leaves it at
    /// the axis's default. Null where the system lacks it.
    /// </summary>
    public static readonly void* kCTFontOpticalSizeAttribute;

    /// <summary>
    /// The system designs of the interface font, serif (New York) and monospaced (SF Mono):
    /// <c>NSFontDescriptorSystemDesignSerif</c> and <c>NSFontDescriptorSystemDesignMonospaced</c>, or UIKit's. Null where
    /// the system lacks them.
    /// </summary>
    public static readonly void* SystemDesignSerif;

    /// <inheritdoc cref="SystemDesignSerif"/>
    public static readonly void* SystemDesignMonospaced;

    /// <summary><c>kCTFontWeightTrait</c>: a <c>CFNumber</c> from -1 to 1, 0 being regular.</summary>
    public static readonly void* kCTFontWeightTrait;

    /// <summary><c>kCTFontSymbolicTrait</c>: a <c>CFNumber</c> holding <c>CTFontSymbolicTraits</c>.</summary>
    public static readonly void* kCTFontSymbolicTrait;

    /// <summary>
    /// <c>kCTTypesetterOptionForcedEmbeddingLevel</c>: a <c>CFNumber</c> that gives every character this embedding
    /// level, bypassing the bidirectional algorithm.
    /// </summary>
    public static readonly void* kCTTypesetterOptionForcedEmbeddingLevel;

    /// <summary>The address of <c>kCFTypeDictionaryKeyCallBacks</c>.</summary>
    public static readonly void* kCFTypeDictionaryKeyCallBacks;

    /// <summary>The address of <c>kCFTypeDictionaryValueCallBacks</c>.</summary>
    public static readonly void* kCFTypeDictionaryValueCallBacks;

    /// <summary>The address of <c>kCFTypeSetCallBacks</c>.</summary>
    public static readonly void* kCFTypeSetCallBacks;

    /// <summary>The address of <c>kCFTypeArrayCallBacks</c>.</summary>
    public static readonly void* kCFTypeArrayCallBacks;

    /// <summary><c>kCFPreferencesAnyApplication</c>: the global preferences domain.</summary>
    public static readonly void* kCFPreferencesAnyApplication;

#pragma warning disable CA1810 // The lookups depend on each other's handles; a static constructor is clearer.
    static DataSymbols()
#pragma warning restore CA1810
    {
        void* coreText = Open(Libraries.CoreText);
        void* coreFoundation = Open(Libraries.CoreFoundation);

        kCTFontAttributeName = Value(coreText, "kCTFontAttributeName\0"u8);
        kCTFontFamilyNameAttribute = Value(coreText, "kCTFontFamilyNameAttribute\0"u8);
        kCTFontTraitsAttribute = Value(coreText, "kCTFontTraitsAttribute\0"u8);
        kCTFontWeightTrait = Value(coreText, "kCTFontWeightTrait\0"u8);
        kCTLanguageAttributeName = Value(coreText, "kCTLanguageAttributeName\0"u8);
        kCTKernAttributeName = Value(coreText, "kCTKernAttributeName\0"u8);
        kCTFontFeatureSettingsAttribute = Value(coreText, "kCTFontFeatureSettingsAttribute\0"u8);
        kCTFontOpenTypeFeatureTag = Value(coreText, "kCTFontOpenTypeFeatureTag\0"u8);
        kCTFontOpenTypeFeatureValue = Value(coreText, "kCTFontOpenTypeFeatureValue\0"u8);
        kCTFontCascadeListAttribute = Value(coreText, "kCTFontCascadeListAttribute\0"u8);
        kCTFontOpticalSizeAttribute = OptionalValue(coreText, "kCTFontOpticalSizeAttribute\0"u8);
        bool appKit = OperatingSystem.IsMacOS();
        SystemDesignSerif = OptionalValue(RTLD_DEFAULT, appKit ? "NSFontDescriptorSystemDesignSerif\0"u8 : "UIFontDescriptorSystemDesignSerif\0"u8);
        SystemDesignMonospaced = OptionalValue(RTLD_DEFAULT, appKit ? "NSFontDescriptorSystemDesignMonospaced\0"u8 : "UIFontDescriptorSystemDesignMonospaced\0"u8);
        kCTFontSymbolicTrait = Value(coreText, "kCTFontSymbolicTrait\0"u8);
        kCTTypesetterOptionForcedEmbeddingLevel = Value(coreText, "kCTTypesetterOptionForcedEmbeddingLevel\0"u8);
        kCFPreferencesAnyApplication = Value(coreFoundation, "kCFPreferencesAnyApplication\0"u8);

        kCFTypeDictionaryKeyCallBacks = Address(coreFoundation, "kCFTypeDictionaryKeyCallBacks\0"u8);
        kCFTypeDictionaryValueCallBacks = Address(coreFoundation, "kCFTypeDictionaryValueCallBacks\0"u8);
        kCFTypeSetCallBacks = Address(coreFoundation, "kCFTypeSetCallBacks\0"u8);
        kCFTypeArrayCallBacks = Address(coreFoundation, "kCFTypeArrayCallBacks\0"u8);
    }

    private static void* Open(string path)
    {
        void* handle = dlopen(path, RTLD_LAZY);
        if (handle == null)
        {
            throw new DllNotFoundException(path);
        }

        return handle;
    }

    /// <summary>The address of a data symbol.</summary>
    private static void* Address(void* library, ReadOnlySpan<byte> nullTerminatedName)
    {
        fixed (byte* name = nullTerminatedName)
        {
            void* address = dlsym(library, name);
            if (address == null)
            {
                throw new EntryPointNotFoundException(System.Text.Encoding.UTF8.GetString(nullTerminatedName[..^1]));
            }

            return address;
        }
    }

    /// <summary>The pointer stored in a data symbol, or null when no loaded image has the symbol.</summary>
    private static void* OptionalValue(void* library, ReadOnlySpan<byte> nullTerminatedName)
    {
        fixed (byte* name = nullTerminatedName)
        {
            void* address = dlsym(library, name);
            return address == null ? null : *(void**)address;
        }
    }

    /// <summary>The pointer stored in a data symbol, such as the <c>CFStringRef</c> of a constant key.</summary>
    private static void* Value(void* library, ReadOnlySpan<byte> nullTerminatedName)
    {
        void* value = *(void**)Address(library, nullTerminatedName);
        if (value == null)
        {
            throw new EntryPointNotFoundException(System.Text.Encoding.UTF8.GetString(nullTerminatedName[..^1]));
        }

        return value;
    }

    [LibraryImport(Libraries.System, StringMarshalling = StringMarshalling.Utf8)]
    private static partial void* dlopen(string path, int mode);

    [LibraryImport(Libraries.System)]
    private static partial void* dlsym(void* handle, byte* symbol);
}
