using System.Runtime.InteropServices;

namespace Fuju.Imaging;

/// <summary>
/// The image decoder of platforms without a system decoder (Linux): PNG through <see cref="PngDecoder"/>; JPEG,
/// WebP and GIF through the Rust decoders in Fuju's native library (zune-jpeg, image-webp, gif; header
/// <c>native/include/image/fuju_image.h</c>), which must have been built with the <c>image-jpeg</c>,
/// <c>image-webp</c> and <c>image-gif</c> features (the Linux set has them).
/// </summary>
/// <remarks>
/// <para>
/// The Rust decoders decode at full size with straight alpha; this class premultiplies, applies a JPEG's EXIF
/// orientation, composites GIF frames (WebP's decoder composites its own) and downsamples to the covering size
/// with <see cref="ImagePixels"/>.
/// </para>
/// <para>
/// Colour: the Rust decoders do no colour management. A JPEG or WebP with an embedded ICC profile is taken as sRGB,
/// so a wide-gamut photograph shows less saturated than it should; GIF is sRGB by definition. CMYK and YCCK JPEGs are
/// converted to RGB by zune-jpeg without a profile. PNG gets <see cref="PngDecoder"/>'s colour handling.
/// </para>
/// </remarks>
public sealed class NativeImageDecoder : IImageDecoder
{
    private readonly PngDecoder _png = new();

    /// <inheritdoc/>
    public ImageInfo ReadInfo(ReadOnlySpan<byte> data)
    {
        switch (FormatOf(data))
        {
            case Format.Png:
                return _png.ReadInfo(data);
            case Format.Jpeg:
            {
                NativeDecoders.Info info = NativeDecoders.JpegInfo(data);
                bool swap = ImagePixels.SwapsAxes(Exif.JpegOrientation(data));
                return new ImageInfo(swap ? (int)info.Height : (int)info.Width, swap ? (int)info.Width : (int)info.Height, false);
            }
            case Format.WebP:
            {
                NativeDecoders.Info info = NativeDecoders.WebPInfo(data);
                return new ImageInfo((int)info.Width, (int)info.Height, info.FrameCount > 1);
            }
            case Format.Gif:
            {
                PixelSize size = NativeDecoders.GifInfo(data, out bool animated);
                return new ImageInfo(size.Width, size.Height, animated);
            }
            default:
                throw new ImageDecodeException("The data is not a PNG, JPEG, WebP or GIF image.");
        }
    }

    /// <inheritdoc/>
    public DecodedImage Decode(ReadOnlySpan<byte> data, PixelSize desiredSize, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return FormatOf(data) switch
        {
            Format.Png => _png.Decode(data, desiredSize, cancellationToken),
            Format.Jpeg => DecodeJpeg(data, desiredSize),
            Format.WebP => DecodeWebP(data, desiredSize, cancellationToken),
            Format.Gif => DecodeGif(data, desiredSize, cancellationToken),
            _ => throw new ImageDecodeException("The data is not a PNG, JPEG, WebP or GIF image."),
        };
    }

    private static DecodedImage DecodeJpeg(ReadOnlySpan<byte> data, PixelSize desired)
    {
        NativeDecoders.Info info = NativeDecoders.JpegInfo(data);
        int width = (int)info.Width, height = (int)info.Height;
        byte[] pixels = NativeDecoders.JpegPixels(data, width, height);
        int orientation = Exif.JpegOrientation(data);
        return Finish([pixels], [0], width, height, orientation, desired, 1, premultiplied: true);
    }

    private static DecodedImage DecodeWebP(ReadOnlySpan<byte> data, PixelSize desired, CancellationToken token)
    {
        NativeDecoders.Info info = NativeDecoders.WebPInfo(data);
        int width = (int)info.Width, height = (int)info.Height;
        if (info.FrameCount <= 1)
        {
            byte[] still = NativeDecoders.WebPPixels(data, width, height, (int)info.Channels);
            return Finish([still], [0], width, height, 1, desired, 1, premultiplied: false);
        }

        var frames = new List<byte[]>();
        var durations = new List<int>();
        NativeDecoders.WebPFrames(data, width, height, (int)info.Channels, frames, durations, token);
        return Finish(frames.ToArray(), durations.ToArray(), width, height, 1, desired, (int)info.LoopCount, premultiplied: false);
    }

    private static DecodedImage DecodeGif(ReadOnlySpan<byte> data, PixelSize desired, CancellationToken token)
    {
        var frames = new List<byte[]>();
        var durations = new List<int>();
        PixelSize canvas = NativeDecoders.GifFrames(data, frames, durations, out int loops, token);
        return Finish(frames.ToArray(), durations.ToArray(), canvas.Width, canvas.Height, 1, desired, loops, premultiplied: true);
    }

    /// <summary>Premultiplies (unless done), downsamples to the cover size and orients every frame.</summary>
    private static DecodedImage Finish(byte[][] frames, int[] durations, int width, int height, int orientation, PixelSize desired, int loops, bool premultiplied)
    {
        bool swap = ImagePixels.SwapsAxes(orientation);
        var upright = new PixelSize(swap ? height : width, swap ? width : height);
        PixelSize cover = ImagePixels.CoverSize(upright, desired);
        int targetWidth = swap ? cover.Height : cover.Width;
        int targetHeight = swap ? cover.Width : cover.Height;
        var result = new ImageFrame[frames.Length];
        for (int i = 0; i < frames.Length; i++)
        {
            byte[] pixels = frames[i];
            if (!premultiplied)
                ImagePixels.Premultiply(pixels);
            if (targetWidth != width || targetHeight != height)
                pixels = ImagePixels.Downsample(pixels, width, height, targetWidth, targetHeight);
            pixels = ImagePixels.Orient(pixels, targetWidth, targetHeight, orientation);
            result[i] = new ImageFrame(pixels, frames.Length > 1 ? ImagePixels.FrameDuration(durations[i]) : 0);
        }

        return new DecodedImage(cover.Width, cover.Height, upright.Width, upright.Height, result, frames.Length > 1 ? loops : 1);
    }

    private enum Format : byte
    {
        Unknown,
        Png,
        Jpeg,
        WebP,
        Gif,
    }

    private static Format FormatOf(ReadOnlySpan<byte> data)
    {
        if (PngDecoder.IsPng(data))
            return Format.Png;
        if (data.Length >= 3 && data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF)
            return Format.Jpeg;
        if (data.Length >= 12 && data.StartsWith("RIFF"u8) && data.Slice(8, 4).SequenceEqual("WEBP"u8))
            return Format.WebP;
        if (data.Length >= 6 && (data.StartsWith("GIF87a"u8) || data.StartsWith("GIF89a"u8)))
            return Format.Gif;
        return Format.Unknown;
    }
}

/// <summary>The image decoders' C API in Fuju's native library (<c>native/include/image/fuju_image.h</c>).</summary>
internal static unsafe partial class NativeDecoders
{
    private const string Library = "fuju_native";
    private const int Ok = 0;
    private const int NoMoreFrames = -4;

    /// <summary>Image sizes above this many pixels are refused before anything is allocated.</summary>
    private const long MaxPixels = 1L << 28;

    [StructLayout(LayoutKind.Sequential)]
    internal struct Info
    {
        public uint Width, Height, Channels, FrameCount, LoopCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct GifFrame
    {
        public uint Left, Top, Width, Height, DelayCentiseconds, Dispose;
    }

    public static Info JpegInfo(ReadOnlySpan<byte> data)
    {
        Info info;
        fixed (byte* p = data)
            Check(fuju_jpeg_read_info(p, (nuint)data.Length, &info), "JPEG");
        CheckSize(info.Width, info.Height);
        return info;
    }

    public static byte[] JpegPixels(ReadOnlySpan<byte> data, int width, int height)
    {
        var pixels = new byte[width * height * 4];
        fixed (byte* p = data)
        fixed (byte* o = pixels)
            Check(fuju_jpeg_decode_rgba(p, (nuint)data.Length, o, (nuint)pixels.Length), "JPEG");
        return pixels;
    }

    public static Info WebPInfo(ReadOnlySpan<byte> data)
    {
        Info info;
        fixed (byte* p = data)
            Check(fuju_webp_read_info(p, (nuint)data.Length, &info), "WebP");
        CheckSize(info.Width, info.Height);
        return info;
    }

    /// <summary>A still WebP (or the first frame of an animation), as straight RGBA.</summary>
    public static byte[] WebPPixels(ReadOnlySpan<byte> data, int width, int height, int channels)
    {
        var raw = new byte[width * height * channels];
        fixed (byte* p = data)
        fixed (byte* o = raw)
            Check(fuju_webp_decode(p, (nuint)data.Length, o, (nuint)raw.Length), "WebP");
        return ToRgba(raw, width, height, channels);
    }

    /// <summary>Every frame of an animated WebP, composited by the decoder, as straight RGBA.</summary>
    public static void WebPFrames(ReadOnlySpan<byte> data, int width, int height, int channels, List<byte[]> frames, List<int> durations, CancellationToken token)
    {
        fixed (byte* p = data)
        {
            int status;
            nint animation = fuju_webp_animation_new(p, (nuint)data.Length, &status);
            if (animation == 0)
                throw new ImageDecodeException("The WebP animation is damaged.");
            try
            {
                var raw = new byte[width * height * channels];
                while (true)
                {
                    token.ThrowIfCancellationRequested();
                    uint ms;
                    fixed (byte* o = raw)
                        status = fuju_webp_animation_next_frame(animation, o, (nuint)raw.Length, &ms);
                    if (status == NoMoreFrames)
                        break;
                    Check(status, "WebP");
                    frames.Add(ToRgba(raw, width, height, channels));
                    durations.Add((int)Math.Min(ms, int.MaxValue));
                }
            }
            finally
            {
                fuju_webp_animation_free(animation);
            }
        }

        if (frames.Count == 0)
            throw new ImageDecodeException("The WebP animation has no frames.");
    }

    public static PixelSize GifInfo(ReadOnlySpan<byte> data, out bool animated)
    {
        fixed (byte* p = data)
        {
            int status;
            nint decoder = fuju_gif_decoder_new(p, (nuint)data.Length, &status);
            if (decoder == 0)
                throw new ImageDecodeException("The data is not a GIF image that can be read.");
            try
            {
                Info info;
                Check(fuju_gif_decoder_info(decoder, &info), "GIF");
                CheckSize(info.Width, info.Height);
                GifFrame frame;
                int count = 0;
                while (count < 2 && fuju_gif_decoder_next_frame(decoder, &frame) == Ok)
                    count++;
                animated = count > 1;
                return new PixelSize((int)info.Width, (int)info.Height);
            }
            finally
            {
                fuju_gif_decoder_free(decoder);
            }
        }
    }

    /// <summary>Every frame of a GIF, composited onto its logical screen, premultiplied.</summary>
    public static PixelSize GifFrames(ReadOnlySpan<byte> data, List<byte[]> frames, List<int> durations, out int loops, CancellationToken token)
    {
        fixed (byte* p = data)
        {
            int status;
            nint decoder = fuju_gif_decoder_new(p, (nuint)data.Length, &status);
            if (decoder == 0)
                throw new ImageDecodeException("The data is not a GIF image that can be read.");
            try
            {
                Info info;
                Check(fuju_gif_decoder_info(decoder, &info), "GIF");
                CheckSize(info.Width, info.Height);
                loops = (int)Math.Min(info.LoopCount, int.MaxValue);
                var canvas = new FrameCompositor((int)info.Width, (int)info.Height);
                byte[] rect = [];
                while (true)
                {
                    token.ThrowIfCancellationRequested();
                    GifFrame frame;
                    status = fuju_gif_decoder_next_frame(decoder, &frame);
                    if (status == NoMoreFrames)
                        break;
                    Check(status, "GIF");
                    CheckSize(frame.Width, frame.Height);
                    int bytes = (int)(frame.Width * frame.Height * 4);
                    if (rect.Length != bytes)
                        rect = new byte[bytes];
                    fixed (byte* o = rect)
                        Check(fuju_gif_decoder_read_frame(decoder, o, (nuint)rect.Length), "GIF");
                    FrameDisposal disposal = frame.Dispose switch
                    {
                        2 => FrameDisposal.Background,
                        3 => FrameDisposal.Previous,
                        _ => FrameDisposal.Keep,
                    };
                    frames.Add(canvas.Compose(rect, false, (int)frame.Left, (int)frame.Top, (int)frame.Width, (int)frame.Height, FrameBlend.Over, disposal));
                    durations.Add((int)Math.Min(frame.DelayCentiseconds * 10L, int.MaxValue));
                }

                if (frames.Count == 0)
                    throw new ImageDecodeException("The GIF image has no frames.");
                return new PixelSize(canvas.Width, canvas.Height);
            }
            finally
            {
                fuju_gif_decoder_free(decoder);
            }
        }
    }

    private static byte[] ToRgba(byte[] raw, int width, int height, int channels)
    {
        if (channels == 4)
            return (byte[])raw.Clone();
        var rgba = new byte[width * height * 4];
        ImagePixels.ExpandRgb(raw, rgba);
        return rgba;
    }

    private static void Check(int status, string format)
    {
        if (status != Ok)
            throw new ImageDecodeException($"The {format} image is damaged or not supported (status {status}).");
    }

    private static void CheckSize(uint width, uint height)
    {
        if (width == 0 || height == 0 || (long)width * height > MaxPixels)
            throw new ImageDecodeException("The image's size is zero or too large.");
    }

    [LibraryImport(Library)] private static partial int fuju_jpeg_read_info(byte* data, nuint length, Info* info);
    [LibraryImport(Library)] private static partial int fuju_jpeg_decode_rgba(byte* data, nuint length, byte* output, nuint outputLength);
    [LibraryImport(Library)] private static partial int fuju_webp_read_info(byte* data, nuint length, Info* info);
    [LibraryImport(Library)] private static partial int fuju_webp_decode(byte* data, nuint length, byte* output, nuint outputLength);
    [LibraryImport(Library)] private static partial nint fuju_webp_animation_new(byte* data, nuint length, int* status);
    [LibraryImport(Library)] private static partial int fuju_webp_animation_next_frame(nint animation, byte* output, nuint outputLength, uint* durationMilliseconds);
    [LibraryImport(Library)] private static partial void fuju_webp_animation_free(nint animation);
    [LibraryImport(Library)] private static partial nint fuju_gif_decoder_new(byte* data, nuint length, int* status);
    [LibraryImport(Library)] private static partial int fuju_gif_decoder_info(nint decoder, Info* info);
    [LibraryImport(Library)] private static partial int fuju_gif_decoder_next_frame(nint decoder, GifFrame* frame);
    [LibraryImport(Library)] private static partial int fuju_gif_decoder_read_frame(nint decoder, byte* output, nuint outputLength);
    [LibraryImport(Library)] private static partial void fuju_gif_decoder_free(nint decoder);
}
