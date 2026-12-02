using System.Runtime.InteropServices;
using Fuju.Imaging;
using Java.Nio;
using AndroidBitmap = Android.Graphics.Bitmap;
using AndroidColorSpace = Android.Graphics.ColorSpace;
using SystemImageDecoder = Android.Graphics.ImageDecoder;

namespace Fuju.Android.Imaging;

/// <summary>
/// The image decoder on Android: still images (PNG, JPEG, WebP, HEIF, AVIF, BMP, ICO, WBMP) through
/// <see cref="SystemImageDecoder"/> with subsampling and sRGB colour management, and PNG / APNG animations through
/// <see cref="PngDecoder"/>.
/// </summary>
/// <remarks>
/// <para>
/// Images are decoded into premultiplied 8-bit sRGB RGBA (<see cref="AndroidBitmap.Config.Argb8888"/>) with EXIF
/// orientation applied by <see cref="SystemImageDecoder"/>. Wide-gamut profiles (Display P3, Adobe RGB, Rec. 2020) are
/// converted to sRGB with out-of-gamut colours clipped.
/// </para>
/// <para>Thread-safe: holds no per-call state.</para>
/// </remarks>
public sealed class AndroidImageDecoder : IImageDecoder
{
    /// <summary>The largest image decoded, in pixels: 2^28 (16384 x 16384), 1 GiB of RGBA.</summary>
    public const long MaxPixels = 1L << 28;

    private readonly PngDecoder _png = new();

    /// <inheritdoc/>
    public ImageInfo ReadInfo(ReadOnlySpan<byte> data)
    {
        if (PngDecoder.IsPng(data))
            return _png.ReadInfo(data);

        if (data.IsEmpty)
            throw new ImageDecodeException("The image data is empty.");

        byte[] copy = data.ToArray();
        using ByteBuffer buffer = ByteBuffer.Wrap(copy)!;
        using SystemImageDecoder.Source source = SystemImageDecoder.CreateSource(buffer);
        using var listener = new HeaderListener(new PixelSize(1, 1), decodePixels: false);
        try
        {
            using AndroidBitmap bitmap = SystemImageDecoder.DecodeBitmap(source, listener);
        }
        catch (SystemImageDecoder.DecodeException e)
        {
            throw new ImageDecodeException(e.Message ?? "The data is not an image that can be decoded.", e);
        }
        catch (Java.IO.IOException e)
        {
            throw new ImageDecodeException(e.Message ?? "The data is not an image that can be decoded.", e);
        }
        catch (Java.Lang.IllegalArgumentException e)
        {
            throw new ImageDecodeException(e.Message ?? "The data is not an image that can be decoded.", e);
        }

        if (listener.IntrinsicWidth <= 0 || listener.IntrinsicHeight <= 0)
            throw new ImageDecodeException("The image reported an empty size.");

        return new ImageInfo(listener.IntrinsicWidth, listener.IntrinsicHeight, listener.IsAnimated);
    }

    /// <inheritdoc/>
    public DecodedImage Decode(ReadOnlySpan<byte> data, PixelSize desiredSize, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (PngDecoder.IsPng(data))
            return _png.Decode(data, desiredSize, cancellationToken);

        if (data.IsEmpty)
            throw new ImageDecodeException("The image data is empty.");

        byte[] copy = data.ToArray();
        using ByteBuffer buffer = ByteBuffer.Wrap(copy)!;
        using SystemImageDecoder.Source source = SystemImageDecoder.CreateSource(buffer);
        using var listener = new HeaderListener(desiredSize, decodePixels: true);
        AndroidBitmap bitmap;
        try
        {
            bitmap = SystemImageDecoder.DecodeBitmap(source, listener);
        }
        catch (SystemImageDecoder.DecodeException e)
        {
            throw new ImageDecodeException(e.Message ?? "The data is not an image that can be decoded.", e);
        }
        catch (Java.IO.IOException e)
        {
            throw new ImageDecodeException(e.Message ?? "The data is not an image that can be decoded.", e);
        }
        catch (Java.Lang.IllegalArgumentException e)
        {
            throw new ImageDecodeException(e.Message ?? "The data is not an image that can be decoded.", e);
        }

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (listener.TooLarge)
                throw new ImageDecodeException($"The image exceeds the maximum supported size of {MaxPixels} pixels.");
            if (listener.IntrinsicWidth <= 0 || listener.IntrinsicHeight <= 0)
                throw new ImageDecodeException("The image reported an empty size.");

            return ExtractDecodedImage(bitmap, listener.IntrinsicWidth, listener.IntrinsicHeight);
        }
        finally
        {
            bitmap.Recycle();
            bitmap.Dispose();
        }
    }

    private static DecodedImage ExtractDecodedImage(AndroidBitmap bitmap, int intrinsicWidth, int intrinsicHeight)
    {
        AndroidBitmap? converted = null;
        AndroidBitmap sourceBitmap = bitmap;
        if (bitmap.GetConfig() != AndroidBitmap.Config.Argb8888)
        {
            converted = bitmap.Copy(AndroidBitmap.Config.Argb8888!, isMutable: false)
                ?? throw new ImageDecodeException("Could not convert the decoded bitmap to RGBA8888.");
            sourceBitmap = converted;
        }

        try
        {
            int width = sourceBitmap.Width;
            int height = sourceBitmap.Height;
            if (width <= 0 || height <= 0)
                throw new ImageDecodeException("The decoded bitmap is empty.");

            int stride = checked(width * 4);
            int rowBytes = sourceBitmap.RowBytes;
            byte[] pixels = new byte[checked(height * stride)];
            int total = rowBytes == stride ? pixels.Length : sourceBitmap.ByteCount;
            using ByteBuffer pixelBuffer = ByteBuffer.AllocateDirect(total)!;
            sourceBitmap.CopyPixelsToBuffer(pixelBuffer);
            nint addr = global::Android.Runtime.JNIEnv.GetDirectBufferAddress(pixelBuffer.Handle);
            if (addr != 0)
            {
                if (rowBytes == stride)
                {
                    Marshal.Copy(addr, pixels, 0, pixels.Length);
                }
                else
                {
                    for (int y = 0; y < height; y++)
                        Marshal.Copy(addr + y * rowBytes, pixels, y * stride, stride);
                }
            }
            else
            {
                pixelBuffer.Rewind();
                if (rowBytes == stride)
                {
                    pixelBuffer.Get(pixels);
                }
                else
                {
                    byte[] padded = new byte[total];
                    pixelBuffer.Get(padded);
                    for (int y = 0; y < height; y++)
                        System.Buffer.BlockCopy(padded, y * rowBytes, pixels, y * stride, stride);
                }
            }

            if (sourceBitmap.HasAlpha && !sourceBitmap.IsPremultiplied)
                ImagePixels.Premultiply(pixels);

            return new DecodedImage(width, height, intrinsicWidth, intrinsicHeight, [new ImageFrame(pixels, 0)], loopCount: 1);
        }
        finally
        {
            if (converted is not null)
            {
                converted.Recycle();
                converted.Dispose();
            }
        }
    }

    private sealed class HeaderListener : Java.Lang.Object, SystemImageDecoder.IOnHeaderDecodedListener
    {
        private readonly PixelSize _desiredSize;
        private readonly bool _decodePixels;

        public HeaderListener(PixelSize desiredSize, bool decodePixels)
        {
            _desiredSize = desiredSize;
            _decodePixels = decodePixels;
        }

        public int IntrinsicWidth { get; private set; }
        public int IntrinsicHeight { get; private set; }
        public bool IsAnimated { get; private set; }
        public bool TooLarge { get; private set; }

        public void OnHeaderDecoded(SystemImageDecoder decoder, SystemImageDecoder.ImageInfo info, SystemImageDecoder.Source source)
        {
            global::Android.Util.Size size = info.Size;
            IntrinsicWidth = size.Width;
            IntrinsicHeight = size.Height;
            IsAnimated = info.IsAnimated;

            decoder.Allocator = global::Android.Graphics.ImageDecoderAllocator.Software;
            if (IntrinsicWidth <= 0 || IntrinsicHeight <= 0)
            {
                decoder.SetTargetSize(1, 1);
                return;
            }

            if ((long)IntrinsicWidth * IntrinsicHeight > MaxPixels)
            {
                TooLarge = true;
                decoder.SetTargetSize(1, 1);
                return;
            }

            if (!_decodePixels)
            {
                decoder.SetTargetSize(1, 1);
                return;
            }

            if (AndroidColorSpace.Get(AndroidColorSpace.Named.Srgb!) is { } srgb)
                decoder.SetTargetColorSpace(srgb);

            PixelSize cover = ImagePixels.CoverSize(new PixelSize(IntrinsicWidth, IntrinsicHeight), _desiredSize);
            if (cover.Width < IntrinsicWidth || cover.Height < IntrinsicHeight)
                decoder.SetTargetSize(cover.Width, cover.Height);
        }
    }
}
