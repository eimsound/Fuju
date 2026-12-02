using Fuju.Apple.Interop;
using AutoreleasePool = Fuju.Apple.Typography.Interop.AutoreleasePool;
using Fuju.Imaging;
using static Fuju.Apple.Interop.ImageIO;

namespace Fuju.Apple.Imaging;

/// <summary>
/// The image decoder of Apple's systems, on ImageIO: every format the system reads (PNG, APNG, JPEG, GIF, HEIF and
/// HEICS, WebP, TIFF, BMP, AVIF, ...). The image decoder of the macOS and iOS platforms is one.
/// </summary>
/// <remarks>
/// <para>
/// Images are decoded through <c>CGImageSourceCreateThumbnailAtIndex</c> with a maximum pixel size, which
/// decodes JPEG at a reduced DCT scale and HEIF from a smaller tile where it can, so a photograph shown small is
/// never decoded at full size first. Orientation is applied by ImageIO (the thumbnail's transform).
/// </para>
/// <para>
/// Colour: each frame is drawn into an 8-bit premultiplied RGBA bitmap in the sRGB colour space, so Core Graphics
/// (ColorSync) converts it from its embedded profile, its colour model (grey, CMYK, indexed) or the sRGB that an
/// untagged image is assumed to be. Wide-gamut images (Display P3, Adobe RGB, Rec. 2020) are converted with the
/// default rendering intent, which clips colours outside sRGB. HDR images (gain-map HEIF and JPEG, PQ or HLG
/// HEIF and AVIF) are decoded with <c>kCGImageSourceDecodeToSDR</c>, so ImageIO tone-maps them to standard range
/// rather than clipping their highlights.
/// </para>
/// <para>
/// Animated GIF, APNG, WebP and HEICS: ImageIO returns every frame composited onto the canvas; delays are read from
/// the format's dictionary (the unclamped delay where there is one), and the loop count from the container's.
/// </para>
/// <para>Thread-safe: it holds no state, and every call drains its own autorelease pool.</para>
/// </remarks>
public sealed unsafe class ImageIODecoder : IImageDecoder
{
    /// <summary>The largest image decoded, in pixels: 2^28 (16384 x 16384), 1 GiB of RGBA.</summary>
    public const long MaxPixels = 1L << 28;

    /// <inheritdoc/>
    public ImageInfo ReadInfo(ReadOnlySpan<byte> data)
    {
        using AutoreleasePool pool = AutoreleasePool.Push();
        fixed (byte* bytes = data)
        {
            void* source = Open(bytes, data.Length);
            try
            {
                nint count = CGImageSourceGetCount(source);
                RequireComplete(source, 0);
                ReadSize(source, out int width, out int height);
                return new ImageInfo(width, height, count > 1);
            }
            finally
            {
                Release(source);
            }
        }
    }

    /// <inheritdoc/>
    public DecodedImage Decode(ReadOnlySpan<byte> data, PixelSize desiredSize, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using AutoreleasePool pool = AutoreleasePool.Push();
        fixed (byte* bytes = data)
        {
            void* source = Open(bytes, data.Length);
            void* space = null;
            try
            {
                nint count = CGImageSourceGetCount(source);
                ReadSize(source, out int width, out int height);
                PixelSize cover = ImagePixels.CoverSize(new PixelSize(width, height), desiredSize);
                space = CGColorSpaceCreateWithName(Keys.kCGColorSpaceSRGB);
                if (space == null)
                    throw new ImageDecodeException("The sRGB colour space is not available.");

                var frames = new ImageFrame[count];
                int frameWidth = 0, frameHeight = 0;
                for (nint i = 0; i < count; i++)
                {
                    if (i > 0)
                        cancellationToken.ThrowIfCancellationRequested();
                    RequireComplete(source, i);
                    void* image = Thumbnail(source, i, cover);
                    try
                    {
                        if (i == 0)
                        {
                            frameWidth = (int)CGImageGetWidth(image);
                            frameHeight = (int)CGImageGetHeight(image);
                        }

                        byte[] pixels = Draw(image, space, frameWidth, frameHeight);
                        int duration = count > 1 ? FrameDelay(source, i) : 0;
                        frames[i] = new ImageFrame(pixels, duration);
                    }
                    finally
                    {
                        CGImageRelease(image);
                    }
                }

                int loops = count > 1 ? LoopCount(source) : 1;
                return new DecodedImage(frameWidth, frameHeight, width, height, frames, loops);
            }
            finally
            {
                if (space != null)
                    CGColorSpaceRelease(space);
                Release(source);
            }
        }
    }

    /// <summary>Creates an image source over the caller's pinned bytes, without copying them.</summary>
    private static void* Open(byte* bytes, int length)
    {
        if (length == 0)
            throw new ImageDecodeException("The data is empty.");
        if (IsTruncated(new ReadOnlySpan<byte>(bytes, length)))
            throw new ImageDecodeException("The image data is incomplete.");
        void* data = CFDataCreateWithBytesNoCopy(null, bytes, length, Keys.kCFAllocatorNull);
        if (data == null)
            throw new ImageDecodeException("The data could not be wrapped.");

        // No caching in the source: every decode is a thumbnail decoded once into our own buffer.
        void* key = Keys.kCGImageSourceShouldCache;
        void* value = Keys.kCFBooleanFalse;
        void* options = CFDictionaryCreate(null, &key, &value, 1, Keys.kCFTypeDictionaryKeyCallBacks, Keys.kCFTypeDictionaryValueCallBacks);
        void* source = CGImageSourceCreateWithData(data, options);
        Release(options);
        Release(data); // The source retains it.
        if (source == null)
            throw new ImageDecodeException("The data is not an image.");
        if (CGImageSourceGetType(source) == null || CGImageSourceGetCount(source) < 1)
        {
            Release(source);
            throw new ImageDecodeException("The data is not an image this system reads.");
        }

        return source;
    }

    /// <summary>
    /// Whether a PNG, JPEG or GIF file lacks its end marker. ImageIO decodes what it can of a truncated file, reports
    /// it complete and fills the rest (grey for JPEG, transparent for PNG), which the contract counts as damaged.
    /// The check is structural only: a PNG must end with its IEND chunk, a JPEG must contain an EOI marker (data
    /// after it, as some cameras append, is allowed), a GIF must end with its trailer (padding zeros allowed).
    /// Other formats are left to ImageIO's status.
    /// </summary>
    internal static bool IsTruncated(ReadOnlySpan<byte> data)
    {
        if (PngDecoder.IsPng(data))
            return data.Length < 12 || !data.Slice(data.Length - 12, 8).SequenceEqual((ReadOnlySpan<byte>)[0, 0, 0, 0, (byte)'I', (byte)'E', (byte)'N', (byte)'D']);
        if (data.Length >= 3 && data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF)
        {
            for (int i = data.Length - 2; i >= 2; i--)
            {
                if (data[i] == 0xFF && data[i + 1] == 0xD9)
                    return false;
            }

            return true;
        }

        if (data.StartsWith("GIF8"u8))
        {
            ReadOnlySpan<byte> trimmed = data.TrimEnd((byte)0);
            return trimmed.Length == 0 || trimmed[^1] != 0x3B;
        }

        return false;
    }

    /// <summary>
    /// Fails for a frame whose data is incomplete or damaged: ImageIO would otherwise decode what it could of a
    /// truncated file and leave the rest transparent or grey.
    /// </summary>
    private static void RequireComplete(void* source, nint index)
    {
        int status = CGImageSourceGetStatusAtIndex(source, index);
        if (status != kCGImageStatusComplete)
            throw new ImageDecodeException(status == -1 ? "The image data is incomplete." : "The image is damaged.");
    }

    /// <summary>The upright size of the first frame.</summary>
    private static void ReadSize(void* source, out int width, out int height)
    {
        void* properties = CGImageSourceCopyPropertiesAtIndex(source, 0, null);
        try
        {
            width = Int(properties, Keys.kCGImagePropertyPixelWidth, 0);
            height = Int(properties, Keys.kCGImagePropertyPixelHeight, 0);
            int orientation = Int(properties, Keys.kCGImagePropertyOrientation, 1);
            if (width <= 0 || height <= 0)
                throw new ImageDecodeException("The image has no size; it is damaged or not an image.");
            if ((long)width * height > MaxPixels)
                throw new ImageDecodeException("The image is larger than " + MaxPixels + " pixels.");
            if (ImagePixels.SwapsAxes(orientation))
                (width, height) = (height, width);
        }
        finally
        {
            Release(properties);
        }
    }

    /// <summary>
    /// Decodes one frame, upright, at a size whose longest side covers that of <paramref name="cover"/>. ImageIO
    /// rounds the other side, so the result can be a pixel short of the covering size; then the next larger
    /// maximum is asked for (the frame is never smaller than the cover unless the image is).
    /// </summary>
    private static void* Thumbnail(void* source, nint index, PixelSize cover)
    {
        int max = Math.Max(cover.Width, cover.Height);
        for (int attempt = 0; ; attempt++)
        {
            void* image = CreateThumbnail(source, index, max);
            if (image == null)
                throw new ImageDecodeException("The image is damaged.");
            if (index > 0 || attempt >= 2 ||
                ((int)CGImageGetWidth(image) >= cover.Width && (int)CGImageGetHeight(image) >= cover.Height))
                return image;
            CGImageRelease(image);
            max++;
        }
    }

    private static void* CreateThumbnail(void* source, nint index, int maxPixelSize)
    {
        void* size = CFNumberCreate(null, kCFNumberSInt32Type, &maxPixelSize);
        void** keys = stackalloc void*[5];
        void** values = stackalloc void*[5];
        keys[0] = Keys.kCGImageSourceCreateThumbnailFromImageAlways;
        values[0] = Keys.kCFBooleanTrue;
        keys[1] = Keys.kCGImageSourceCreateThumbnailWithTransform;
        values[1] = Keys.kCFBooleanTrue;
        keys[2] = Keys.kCGImageSourceShouldCacheImmediately;
        values[2] = Keys.kCFBooleanTrue;
        keys[3] = Keys.kCGImageSourceThumbnailMaxPixelSize;
        values[3] = size;
        keys[4] = Keys.kCGImageSourceDecodeRequest;
        values[4] = Keys.kCGImageSourceDecodeToSDR;
        void* options = CFDictionaryCreate(null, keys, values, 5, Keys.kCFTypeDictionaryKeyCallBacks, Keys.kCFTypeDictionaryValueCallBacks);
        Release(size);
        void* image = CGImageSourceCreateThumbnailAtIndex(source, index, options);
        Release(options);
        return image;
    }

    /// <summary>Draws a frame into a new premultiplied RGBA sRGB buffer of the given size.</summary>
    private static byte[] Draw(void* image, void* space, int width, int height)
    {
        var pixels = new byte[checked(width * height * 4)];
        fixed (byte* p = pixels)
        {
            void* context = CGBitmapContextCreate(p, (nuint)width, (nuint)height, 8, (nuint)(width * 4), space,
                kCGImageAlphaPremultipliedLast | kCGBitmapByteOrder32Big);
            if (context == null)
                throw new ImageDecodeException("The image could not be drawn.");
            CGContextSetBlendMode(context, kCGBlendModeCopy);
            CGContextSetInterpolationQuality(context, kCGInterpolationHigh);
            CGContextDrawImage(context, new CGRect(0, 0, width, height), image);
            CGContextRelease(context);
        }

        return pixels;
    }

    /// <summary>How long frame <paramref name="index"/> of an animation shows, in milliseconds.</summary>
    private static int FrameDelay(void* source, nint index)
    {
        void* properties = CGImageSourceCopyPropertiesAtIndex(source, index, null);
        try
        {
            double seconds = Delay(properties, Keys.kCGImagePropertyGIFDictionary, Keys.kCGImagePropertyGIFUnclampedDelayTime, Keys.kCGImagePropertyGIFDelayTime);
            if (double.IsNaN(seconds))
                seconds = Delay(properties, Keys.kCGImagePropertyPNGDictionary, Keys.kCGImagePropertyAPNGUnclampedDelayTime, Keys.kCGImagePropertyAPNGDelayTime);
            if (double.IsNaN(seconds))
                seconds = Delay(properties, Keys.kCGImagePropertyWebPDictionary, Keys.kCGImagePropertyWebPUnclampedDelayTime, Keys.kCGImagePropertyWebPDelayTime);
            if (double.IsNaN(seconds))
                seconds = Delay(properties, Keys.kCGImagePropertyHEICSDictionary, Keys.kCGImagePropertyHEICSUnclampedDelayTime, Keys.kCGImagePropertyHEICSDelayTime);
            int milliseconds = double.IsNaN(seconds) || seconds < 0 ? 0 : (int)Math.Min(int.MaxValue, Math.Round(seconds * 1000));
            return ImagePixels.FrameDuration(milliseconds);
        }
        finally
        {
            Release(properties);
        }
    }

    private static double Delay(void* properties, void* dictionaryKey, void* unclamped, void* clamped)
    {
        void* dictionary = Dictionary(properties, dictionaryKey);
        if (dictionary == null)
            return double.NaN;
        double seconds = Double(dictionary, unclamped);
        return double.IsNaN(seconds) ? Double(dictionary, clamped) : seconds;
    }

    /// <summary>How many times an animation plays (zero: forever), from the container's properties; one if unsaid.</summary>
    private static int LoopCount(void* source)
    {
        void* properties = CGImageSourceCopyProperties(source, null);
        try
        {
            int count = Loop(properties, Keys.kCGImagePropertyGIFDictionary, Keys.kCGImagePropertyGIFLoopCount);
            if (count < 0)
                count = Loop(properties, Keys.kCGImagePropertyPNGDictionary, Keys.kCGImagePropertyAPNGLoopCount);
            if (count < 0)
                count = Loop(properties, Keys.kCGImagePropertyWebPDictionary, Keys.kCGImagePropertyWebPLoopCount);
            if (count < 0)
                count = Loop(properties, Keys.kCGImagePropertyHEICSDictionary, Keys.kCGImagePropertyHEICSLoopCount);
            return count < 0 ? 1 : count;
        }
        finally
        {
            Release(properties);
        }
    }

    private static int Loop(void* properties, void* dictionaryKey, void* key)
    {
        void* dictionary = Dictionary(properties, dictionaryKey);
        return dictionary == null ? -1 : Int(dictionary, key, -1);
    }
}
