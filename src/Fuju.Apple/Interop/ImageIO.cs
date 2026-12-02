using System.Runtime.InteropServices;

namespace Fuju.Apple.Interop;

/// <summary>
/// The ImageIO, Core Graphics and Core Foundation functions and constants the image decoder needs
/// (<see cref="Imaging.ImageIODecoder"/>).
/// </summary>
/// <remarks>
/// Kept apart from the text system's bindings so that nothing of the decoder is reachable from them. C <c>bool</c>
/// results are declared as <see cref="byte"/> so that no marshalling code is generated. Constants and data symbols
/// are checked against the SDK headers by <c>ImageIOLayoutTests</c>.
/// </remarks>
internal static unsafe partial class ImageIO
{
    /// <summary><c>kCGImageAlphaPremultipliedLast</c>: RGBA with premultiplied alpha last.</summary>
    public const uint kCGImageAlphaPremultipliedLast = 1;

    /// <summary><c>kCGBitmapByteOrder32Big</c>: the components in memory in the order named (R, G, B, A).</summary>
    public const uint kCGBitmapByteOrder32Big = 4 << 12;

    /// <summary><c>kCGBlendModeCopy</c>.</summary>
    public const int kCGBlendModeCopy = 17;

    /// <summary><c>kCGInterpolationHigh</c>.</summary>
    public const int kCGInterpolationHigh = 3;

    /// <summary><c>kCGImageStatusComplete</c>.</summary>
    public const int kCGImageStatusComplete = 0;

    /// <summary><c>kCFNumberSInt32Type</c>.</summary>
    public const nint kCFNumberSInt32Type = 3;

    /// <summary><c>kCFNumberDoubleType</c>.</summary>
    public const nint kCFNumberDoubleType = 13;

    // ---- Core Foundation ----

    [LibraryImport(Libraries.CoreFoundation)]
    public static partial void* CFDataCreateWithBytesNoCopy(void* allocator, byte* bytes, nint length, void* bytesDeallocator);

    [LibraryImport(Libraries.CoreFoundation)]
    public static partial void* CFDictionaryCreate(void* allocator, void** keys, void** values, nint count, void* keyCallBacks, void* valueCallBacks);

    [LibraryImport(Libraries.CoreFoundation)]
    public static partial void* CFDictionaryGetValue(void* dictionary, void* key);

    [LibraryImport(Libraries.CoreFoundation)]
    public static partial void* CFNumberCreate(void* allocator, nint type, void* value);

    [LibraryImport(Libraries.CoreFoundation)]
    public static partial byte CFNumberGetValue(void* number, nint type, void* value);

    [LibraryImport(Libraries.CoreFoundation)]
    public static partial nuint CFGetTypeID(void* cf);

    [LibraryImport(Libraries.CoreFoundation)]
    public static partial nuint CFNumberGetTypeID();

    [LibraryImport(Libraries.CoreFoundation)]
    public static partial nuint CFDictionaryGetTypeID();

    // ---- ImageIO ----

    [LibraryImport(Libraries.ImageIO)]
    public static partial void* CGImageSourceCreateWithData(void* data, void* options);

    [LibraryImport(Libraries.ImageIO)]
    public static partial void* CGImageSourceGetType(void* source);

    [LibraryImport(Libraries.ImageIO)]
    public static partial nint CGImageSourceGetCount(void* source);

    [LibraryImport(Libraries.ImageIO)]
    public static partial int CGImageSourceGetStatus(void* source);

    [LibraryImport(Libraries.ImageIO)]
    public static partial int CGImageSourceGetStatusAtIndex(void* source, nint index);

    [LibraryImport(Libraries.ImageIO)]
    public static partial void* CGImageSourceCopyProperties(void* source, void* options);

    [LibraryImport(Libraries.ImageIO)]
    public static partial void* CGImageSourceCopyPropertiesAtIndex(void* source, nint index, void* options);

    [LibraryImport(Libraries.ImageIO)]
    public static partial void* CGImageSourceCreateThumbnailAtIndex(void* source, nint index, void* options);

    // ---- Core Graphics ----

    [LibraryImport(Libraries.CoreGraphics)]
    public static partial nuint CGImageGetWidth(void* image);

    [LibraryImport(Libraries.CoreGraphics)]
    public static partial nuint CGImageGetHeight(void* image);

    [LibraryImport(Libraries.CoreGraphics)]
    public static partial void CGImageRelease(void* image);

    [LibraryImport(Libraries.CoreGraphics)]
    public static partial void* CGColorSpaceCreateWithName(void* name);

    [LibraryImport(Libraries.CoreGraphics)]
    public static partial void CGColorSpaceRelease(void* space);

    [LibraryImport(Libraries.CoreGraphics)]
    public static partial void* CGBitmapContextCreate(void* data, nuint width, nuint height, nuint bitsPerComponent, nuint bytesPerRow, void* space, uint bitmapInfo);

    [LibraryImport(Libraries.CoreGraphics)]
    public static partial void CGContextRelease(void* context);

    [LibraryImport(Libraries.CoreGraphics)]
    public static partial void CGContextSetBlendMode(void* context, int mode);

    [LibraryImport(Libraries.CoreGraphics)]
    public static partial void CGContextSetInterpolationQuality(void* context, int quality);

    [LibraryImport(Libraries.CoreGraphics)]
    public static partial void CGContextDrawImage(void* context, CGRect rect, void* image);

    /// <summary>Releases a Core Foundation object unless it is null, which <c>CFRelease</c> itself does not allow.</summary>
    public static void Release(void* cf)
    {
        if (cf != null)
            CoreFoundation.CFRelease(cf);
    }

    /// <summary>A dictionary value, or null if the key is missing or the dictionary is null.</summary>
    public static void* Value(void* dictionary, void* key) => dictionary == null ? null : CFDictionaryGetValue(dictionary, key);

    /// <summary>A sub-dictionary, or null if the value is missing or is not a dictionary.</summary>
    public static void* Dictionary(void* dictionary, void* key)
    {
        void* value = Value(dictionary, key);
        return value != null && CFGetTypeID(value) == CFDictionaryGetTypeID() ? value : null;
    }

    /// <summary>A number value as an integer, or <paramref name="fallback"/> if it is missing or not a number.</summary>
    public static int Int(void* dictionary, void* key, int fallback)
    {
        void* value = Value(dictionary, key);
        int result;
        if (value == null || CFGetTypeID(value) != CFNumberGetTypeID() || CFNumberGetValue(value, kCFNumberSInt32Type, &result) == 0)
            return fallback;
        return result;
    }

    /// <summary>A number value as a double, or NaN if it is missing or not a number.</summary>
    public static double Double(void* dictionary, void* key)
    {
        void* value = Value(dictionary, key);
        double result;
        if (value == null || CFGetTypeID(value) != CFNumberGetTypeID() || CFNumberGetValue(value, kCFNumberDoubleType, &result) == 0)
            return double.NaN;
        return result;
    }

    /// <summary>
    /// The exported constants the decoder needs, looked up once with <c>dlsym</c> the first time the decoder runs
    /// (a <c>[LibraryImport]</c> binds only functions). They are immortal constants owned by the frameworks.
    /// </summary>
    internal static class Keys
    {
        // First in textual order, so that it runs before the lookups: on the JIT runtime nothing has loaded
        // ImageIO yet when this class initialises (dlsym with RTLD_DEFAULT only searches loaded images).
        private static readonly bool s_loaded = Load();

        public static readonly void* kCFAllocatorNull = Pointer("kCFAllocatorNull\0"u8);
        public static readonly void* kCFBooleanTrue = Pointer("kCFBooleanTrue\0"u8);
        public static readonly void* kCFBooleanFalse = Pointer("kCFBooleanFalse\0"u8);
        public static readonly void* kCFTypeDictionaryKeyCallBacks = LibSystem.Symbol("kCFTypeDictionaryKeyCallBacks\0"u8);
        public static readonly void* kCFTypeDictionaryValueCallBacks = LibSystem.Symbol("kCFTypeDictionaryValueCallBacks\0"u8);
        public static readonly void* kCGColorSpaceSRGB = Pointer("kCGColorSpaceSRGB\0"u8);

        public static readonly void* kCGImageSourceShouldCache = Pointer("kCGImageSourceShouldCache\0"u8);
        public static readonly void* kCGImageSourceShouldCacheImmediately = Pointer("kCGImageSourceShouldCacheImmediately\0"u8);
        public static readonly void* kCGImageSourceCreateThumbnailFromImageAlways = Pointer("kCGImageSourceCreateThumbnailFromImageAlways\0"u8);
        public static readonly void* kCGImageSourceCreateThumbnailWithTransform = Pointer("kCGImageSourceCreateThumbnailWithTransform\0"u8);
        public static readonly void* kCGImageSourceThumbnailMaxPixelSize = Pointer("kCGImageSourceThumbnailMaxPixelSize\0"u8);
        public static readonly void* kCGImageSourceDecodeRequest = Pointer("kCGImageSourceDecodeRequest\0"u8);
        public static readonly void* kCGImageSourceDecodeToSDR = Pointer("kCGImageSourceDecodeToSDR\0"u8);

        public static readonly void* kCGImagePropertyPixelWidth = Pointer("kCGImagePropertyPixelWidth\0"u8);
        public static readonly void* kCGImagePropertyPixelHeight = Pointer("kCGImagePropertyPixelHeight\0"u8);
        public static readonly void* kCGImagePropertyOrientation = Pointer("kCGImagePropertyOrientation\0"u8);

        public static readonly void* kCGImagePropertyGIFDictionary = Pointer("kCGImagePropertyGIFDictionary\0"u8);
        public static readonly void* kCGImagePropertyGIFLoopCount = Pointer("kCGImagePropertyGIFLoopCount\0"u8);
        public static readonly void* kCGImagePropertyGIFDelayTime = Pointer("kCGImagePropertyGIFDelayTime\0"u8);
        public static readonly void* kCGImagePropertyGIFUnclampedDelayTime = Pointer("kCGImagePropertyGIFUnclampedDelayTime\0"u8);

        public static readonly void* kCGImagePropertyPNGDictionary = Pointer("kCGImagePropertyPNGDictionary\0"u8);
        public static readonly void* kCGImagePropertyAPNGLoopCount = Pointer("kCGImagePropertyAPNGLoopCount\0"u8);
        public static readonly void* kCGImagePropertyAPNGDelayTime = Pointer("kCGImagePropertyAPNGDelayTime\0"u8);
        public static readonly void* kCGImagePropertyAPNGUnclampedDelayTime = Pointer("kCGImagePropertyAPNGUnclampedDelayTime\0"u8);

        public static readonly void* kCGImagePropertyWebPDictionary = Pointer("kCGImagePropertyWebPDictionary\0"u8);
        public static readonly void* kCGImagePropertyWebPLoopCount = Pointer("kCGImagePropertyWebPLoopCount\0"u8);
        public static readonly void* kCGImagePropertyWebPDelayTime = Pointer("kCGImagePropertyWebPDelayTime\0"u8);
        public static readonly void* kCGImagePropertyWebPUnclampedDelayTime = Pointer("kCGImagePropertyWebPUnclampedDelayTime\0"u8);

        public static readonly void* kCGImagePropertyHEICSDictionary = Pointer("kCGImagePropertyHEICSDictionary\0"u8);
        public static readonly void* kCGImagePropertyHEICSLoopCount = Pointer("kCGImagePropertyHEICSLoopCount\0"u8);
        public static readonly void* kCGImagePropertyHEICSDelayTime = Pointer("kCGImagePropertyHEICSDelayTime\0"u8);
        public static readonly void* kCGImagePropertyHEICSUnclampedDelayTime = Pointer("kCGImagePropertyHEICSUnclampedDelayTime\0"u8);

        private static bool Load()
        {
            LibSystem.LoadFramework(Libraries.ImageIO);
            LibSystem.LoadFramework(Libraries.CoreGraphics);
            return true;
        }

        private static void* Pointer(ReadOnlySpan<byte> name)
        {
            _ = s_loaded;
            void* value = (void*)LibSystem.PointerSymbol(name);
            if (value == null)
                throw new EntryPointNotFoundException("Null data symbol: " + Utf8.ToString(name));
            return value;
        }
    }
}
