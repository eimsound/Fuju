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

    /// <summary><c>kCTFontAttributeName</c>: the attributed-string key for a <c>CTFont</c>.</summary>
    public static readonly void* kCTFontAttributeName;

    /// <summary><c>kCTFontFamilyNameAttribute</c>.</summary>
    public static readonly void* kCTFontFamilyNameAttribute;

    /// <summary><c>kCTFontTraitsAttribute</c>.</summary>
    public static readonly void* kCTFontTraitsAttribute;

    /// <summary><c>kCTLanguageAttributeName</c>: the attributed-string key for the text's language, a locale identifier.</summary>
    public static readonly void* kCTLanguageAttributeName;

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
        kCTFontSymbolicTrait = Value(coreText, "kCTFontSymbolicTrait\0"u8);
        kCTTypesetterOptionForcedEmbeddingLevel = Value(coreText, "kCTTypesetterOptionForcedEmbeddingLevel\0"u8);
        kCFPreferencesAnyApplication = Value(coreFoundation, "kCFPreferencesAnyApplication\0"u8);

        kCFTypeDictionaryKeyCallBacks = Address(coreFoundation, "kCFTypeDictionaryKeyCallBacks\0"u8);
        kCFTypeDictionaryValueCallBacks = Address(coreFoundation, "kCFTypeDictionaryValueCallBacks\0"u8);
        kCFTypeSetCallBacks = Address(coreFoundation, "kCFTypeSetCallBacks\0"u8);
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
