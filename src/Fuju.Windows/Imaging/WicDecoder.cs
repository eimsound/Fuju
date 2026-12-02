using Fuju.Imaging;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Imaging;

/// <summary>
/// Decodes raster images with the Windows Imaging Component: every format WIC has a codec for, which on
/// Windows 11 includes PNG, JPEG, GIF, BMP, TIFF, ICO and JPEG XR, and WebP, HEIF and AVIF where the system's
/// codec extensions are installed. The platform's <see cref="Platform.IPlatform.ImageDecoder"/>.
/// </summary>
/// <remarks>
/// <para>
/// <b>Threads.</b> One WIC imaging factory is created on first use and shared: WIC's factory and the objects it
/// creates are free-threaded. The first use also calls <c>CoIncrementMTAUsage</c>, which keeps the process's
/// multithreaded apartment alive for as long as the process lives, so every thread-pool thread (which has no
/// apartment of its own) is implicitly in it and may call WIC without initialising COM itself. The objects of
/// one call are used on that thread only and released before it returns.
/// </para>
/// <para>
/// <b>Size.</b> An opaque image (JPEG) is scaled from the decoder's frame directly with WIC's Fant scaler, which
/// asks the JPEG decoder for a DCT-scaled decode (1/2, 1/4, 1/8) when that is enough, so a small decode of a large
/// JPEG never decodes its full size. An image that may have alpha is premultiplied first and then scaled, so that
/// transparent pixels do not bleed colour into their neighbours. Fant is an area-averaging filter, the same as the
/// core's <see cref="ImagePixels.Downsample"/>, so every platform reduces images the same way.
/// </para>
/// <para>
/// <b>Orientation.</b> The EXIF orientation (<c>System.Photo.Orientation</c>, else the JPEG's
/// <c>/app1/ifd/{ushort=274}</c>) is applied with <see cref="ImagePixels.Orient"/> after scaling; WIC does not
/// apply it itself.
/// </para>
/// <para>
/// <b>Colour.</b> WIC does not colour-manage on its own. A frame with an embedded profile (or an EXIF colour space
/// other than sRGB) is converted to sRGB with WIC's colour transform: wide-gamut images (Display P3, Adobe RGB) come
/// out as sRGB with out-of-gamut colours clipped, and CMYK images through their profile. A frame without a profile
/// is taken as sRGB, except CMYK, which WIC's format converter turns into RGB through its own default CMYK
/// (print) profile, so that full magenta and yellow are a printed red, (228, 50, 43), not (255, 0, 0). GIF colour tables are taken as sRGB. HDR sources (JPEG XR in a floating-point format, HDR
/// HEIF/AVIF) are converted to 8-bit by WIC's format converter, which clips values above 1.0; there is no
/// tone-mapping.
/// </para>
/// <para>
/// <b>Animation.</b> A GIF with more than one frame is decoded frame by frame: WIC gives each frame as the
/// rectangle the file stores, which <see cref="FrameCompositor"/> combines into whole frames following the
/// frames' disposal, with the delays and the loop count of the NETSCAPE2.0 extension. Other multi-frame
/// containers (TIFF pages, ICO sizes, APNG and animated WebP, whose WIC codecs expose one frame) decode their
/// first frame.
/// </para>
/// </remarks>
public sealed unsafe class WicDecoder : IImageDecoder
{
    private const int RPC_E_CHANGED_MODE = unchecked((int)0x80010106);
    private static readonly object s_lock = new();
    private static void* s_factory;

    /// <inheritdoc/>
    public ImageInfo ReadInfo(ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty)
            throw new ImageDecodeException("The data is empty.");
        CheckComplete(data);
        fixed (byte* bytes = data)
        {
            var call = new Call(Factory());
            try
            {
                call.Open(bytes, data.Length);
                if (call.IsAnimatedGif)
                {
                    (int w, int h) = call.GifCanvas();
                    return new ImageInfo(w, h, true);
                }

                call.GetSize(call.Frame0, out int width, out int height);
                int orientation = call.Orientation();
                return ImagePixels.SwapsAxes(orientation) ? new ImageInfo(height, width, false) : new ImageInfo(width, height, false);
            }
            finally
            {
                call.Dispose();
            }
        }
    }

    /// <inheritdoc/>
    public DecodedImage Decode(ReadOnlySpan<byte> data, PixelSize desiredSize, CancellationToken cancellationToken)
    {
        if (data.IsEmpty)
            throw new ImageDecodeException("The data is empty.");
        cancellationToken.ThrowIfCancellationRequested();
        CheckComplete(data);
        fixed (byte* bytes = data)
        {
            var call = new Call(Factory());
            try
            {
                call.Open(bytes, data.Length);
                return call.IsAnimatedGif ? call.DecodeGif(desiredSize, cancellationToken) : call.DecodeStill(desiredSize);
            }
            finally
            {
                call.Dispose();
            }
        }
    }

    /// <summary>
    /// Refuses a PNG file whose chunks end before its <c>IEND</c> chunk: WIC's PNG decoder decodes such a file without
    /// an error, leaving the missing rows transparent, where the contract asks for <see cref="ImageDecodeException"/>.
    /// Only the chunk lengths are walked; WIC checks the rest.
    /// </summary>
    private static void CheckComplete(ReadOnlySpan<byte> data)
    {
        if (!PngDecoder.IsPng(data))
            return;
        int at = 8;
        while (at + 12 <= data.Length)
        {
            uint length = System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(data.Slice(at));
            if (length > (uint)(data.Length - at - 12))
                break;
            if (data.Slice(at + 4, 4).SequenceEqual("IEND"u8))
                return;
            at += 12 + (int)length;
        }

        throw new ImageDecodeException("The PNG file is truncated.");
    }

    /// <summary>The process's WIC imaging factory, created on first use in the multithreaded apartment; not AddRef'd.</summary>
    internal static void* Factory()
    {
        void* factory = s_factory;
        if (factory != null)
            return factory;
        lock (s_lock)
        {
            if (s_factory != null)
                return s_factory;
            nint cookie;
            int hr = Ole32.CoIncrementMTAUsage(&cookie);
            if (hr < 0 && hr != RPC_E_CHANGED_MODE)
                Com.Fail(hr, "CoIncrementMTAUsage");
            Guid clsid = WicGuids.CLSID_WICImagingFactory2;
            Guid iid = WicIids.IWICImagingFactory;
            void* created = null;
            Com.Check(Ole32.CoCreateInstance(&clsid, null, WicConstants.CLSCTX_INPROC_SERVER, &iid, &created), "CoCreateInstance(WICImagingFactory2)");
            s_factory = created;
            return created;
        }
    }

    /// <summary>The COM objects of one call, released together.</summary>
    private struct Call(void* factory)
    {
        private void* _stream;
        private void* _decoder;
        private Guid _container;
        private uint _frameCount;
        public void* Frame0;

        public readonly bool IsAnimatedGif => _container == WicGuids.GUID_ContainerFormatGif && _frameCount > 1;

        public void Open(byte* bytes, int length)
        {
            void* stream = null, decoder = null, frame = null;
            Check(Wic.CreateStream(factory, &stream));
            _stream = stream;
            Check(Wic.StreamInitializeFromMemory(stream, bytes, (uint)length));
            Check(Wic.CreateDecoderFromStream(factory, stream, &decoder));
            _decoder = decoder;
            Guid container;
            Check(Wic.GetContainerFormat(decoder, &container));
            _container = container;
            uint count;
            Check(Wic.GetFrameCount(decoder, &count));
            if (count == 0)
                throw new ImageDecodeException("The image has no frames.");
            _frameCount = count;
            Check(Wic.GetFrame(decoder, 0, &frame));
            Frame0 = frame;
        }

        public readonly void GetSize(void* source, out int width, out int height)
        {
            uint w, h;
            Check(Wic.GetSize(source, &w, &h));
            if (w == 0 || h == 0 || w > int.MaxValue / 8 || h > int.MaxValue / 8 || (long)w * h > (1L << 28))
                throw new ImageDecodeException("The image's size is not supported.");
            width = (int)w;
            height = (int)h;
        }

        /// <summary>The EXIF orientation of frame 0, or 1.</summary>
        public readonly int Orientation()
        {
            void* reader = null;
            if (Wic.FrameGetMetadataQueryReader(Frame0, &reader) < 0 || reader == null)
                return 1;
            try
            {
                int value = ReadNumber(reader, "System.Photo.Orientation");
                if (value is < 1 or > 8 && _container == WicGuids.GUID_ContainerFormatJpeg)
                    value = ReadNumber(reader, "/app1/ifd/{ushort=274}");
                return value is >= 1 and <= 8 ? value : 1;
            }
            finally
            {
                Com.Release(reader);
            }
        }

        public readonly DecodedImage DecodeStill(PixelSize desiredSize)
        {
            GetSize(Frame0, out int width, out int height);
            int orientation = Orientation();
            bool swap = ImagePixels.SwapsAxes(orientation);
            PixelSize upright = swap ? new PixelSize(height, width) : new PixelSize(width, height);
            PixelSize cover = ImagePixels.CoverSize(upright, desiredSize);
            int targetWidth = swap ? cover.Height : cover.Width;
            int targetHeight = swap ? cover.Width : cover.Height;

            void* colorTransform = null, converter = null, scaler = null, lateScaler = null, last = null;
            try
            {
                Guid prgba = WicGuids.GUID_WICPixelFormat32bppPRGBA;
                void* source = Frame0;
                bool opaque = _container == WicGuids.GUID_ContainerFormatJpeg;
                bool scaled = targetWidth != width || targetHeight != height;

                // Opaque: scale first, straight from the frame, which lets the JPEG decoder scale in the DCT.
                if (opaque && scaled)
                {
                    Check(Wic.CreateBitmapScaler(factory, &scaler));
                    Check(Wic.ScalerInitialize(scaler, source, (uint)targetWidth, (uint)targetHeight, WicConstants.WICBitmapInterpolationModeFant));
                    source = scaler;
                }

                colorTransform = ColorTransform(source);
                if (colorTransform != null)
                    source = colorTransform;

                // May have alpha: premultiplied first, then scaled, so that transparent pixels lend no colour. The
                // scaler gives its result in a format of its own (straight BGRA from premultiplied RGBA input), so it
                // is given premultiplied BGRA, which it keeps, and converted to premultiplied RGBA afterwards.
                bool lateScale = !opaque && scaled;
                Guid first = lateScale ? WicGuids.GUID_WICPixelFormat32bppPBGRA : prgba;
                Check(Wic.CreateFormatConverter(factory, &converter));
                Check(Wic.FormatConverterInitialize(converter, source, &first));
                source = converter;
                if (lateScale)
                {
                    void* late = null;
                    Check(Wic.CreateBitmapScaler(factory, &late));
                    lateScaler = late;
                    Check(Wic.ScalerInitialize(late, source, (uint)targetWidth, (uint)targetHeight, WicConstants.WICBitmapInterpolationModeFant));
                    source = late;
                }

                // Whatever the steps above produced, the result is premultiplied RGBA.
                Guid format;
                Check(Wic.GetPixelFormat(source, &format));
                if (format != prgba)
                {
                    void* final = null;
                    Check(Wic.CreateFormatConverter(factory, &final));
                    last = final;
                    Check(Wic.FormatConverterInitialize(final, source, &prgba));
                    source = final;
                }

                byte[] pixels = new byte[targetWidth * targetHeight * 4];
                fixed (byte* p = pixels)
                    Check(Wic.CopyPixels(source, null, (uint)targetWidth * 4, (uint)pixels.Length, p));
                pixels = ImagePixels.Orient(pixels, targetWidth, targetHeight, orientation);
                return new DecodedImage(cover.Width, cover.Height, upright.Width, upright.Height, [new ImageFrame(pixels, 0)]);
            }
            finally
            {
                Com.Release(last);
                Com.Release(lateScaler);
                Com.Release(converter);
                Com.Release(colorTransform);
                Com.Release(scaler);
            }
        }

        /// <summary>
        /// A colour transform from the frame's colour context to sRGB, over <paramref name="source"/>, or null when the
        /// frame has no context or it is sRGB already.
        /// </summary>
        private readonly void* ColorTransform(void* source)
        {
            uint count = 0;
            if (Wic.GetColorContexts(Frame0, 0, null, &count) < 0 || count == 0)
                return null;
            void** contexts = stackalloc void*[(int)Math.Min(count, 8u)];
            uint wanted = Math.Min(count, 8u);
            for (int i = 0; i < wanted; i++)
                Check(Wic.CreateColorContext(factory, &contexts[i]));
            void* srgb = null, transform = null;
            try
            {
                uint actual;
                Check(Wic.GetColorContexts(Frame0, wanted, contexts, &actual));
                if (actual == 0)
                    return null;
                void* context = contexts[0];
                int type;
                Check(Wic.ColorContextGetType(context, &type));
                if (type == WicConstants.WICColorContextExifColorSpace)
                {
                    uint space;
                    Check(Wic.ColorContextGetExifColorSpace(context, &space));
                    if (space == 1)
                        return null; // sRGB already.
                }

                Check(Wic.CreateColorContext(factory, &srgb));
                Check(Wic.ColorContextInitializeFromExifColorSpace(srgb, 1));
                Check(Wic.CreateColorTransformer(factory, &transform));
                Guid bgra = WicGuids.GUID_WICPixelFormat32bppBGRA;
                if (Wic.ColorTransformInitialize(transform, source, context, srgb, &bgra) < 0)
                {
                    // A profile WIC cannot use: the pixels are taken as sRGB.
                    Com.Release(ref transform);
                    return null;
                }

                void* result = transform;
                transform = null;
                return result;
            }
            finally
            {
                Com.Release(transform);
                Com.Release(srgb);
                for (int i = 0; i < wanted; i++)
                    Com.Release(contexts[i]);
            }
        }

        public readonly (int Width, int Height) GifCanvas()
        {
            void* reader = null;
            Check(Wic.DecoderGetMetadataQueryReader(_decoder, &reader));
            try
            {
                int w = ReadNumber(reader, "/logscrdesc/Width");
                int h = ReadNumber(reader, "/logscrdesc/Height");
                if (w <= 0 || h <= 0)
                    GetSize(Frame0, out w, out h);
                if ((long)w * h > (1L << 28))
                    throw new ImageDecodeException("The image's size is not supported.");
                return (w, h);
            }
            finally
            {
                Com.Release(reader);
            }
        }

        public readonly DecodedImage DecodeGif(PixelSize desiredSize, CancellationToken cancellationToken)
        {
            (int canvasWidth, int canvasHeight) = GifCanvas();
            PixelSize cover = ImagePixels.CoverSize(new PixelSize(canvasWidth, canvasHeight), desiredSize);
            int loops = LoopCount();
            var compositor = new FrameCompositor(canvasWidth, canvasHeight);
            var frames = new ImageFrame[_frameCount];
            Guid rgba = WicGuids.GUID_WICPixelFormat32bppRGBA;
            byte[] rect = [];
            for (uint i = 0; i < _frameCount; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                void* frame = null, converter = null, reader = null;
                try
                {
                    if (i == 0)
                    {
                        frame = Frame0;
                        Com.AddRef(frame);
                    }
                    else
                    {
                        Check(Wic.GetFrame(_decoder, i, &frame));
                    }

                    GetSize(frame, out int w, out int h);
                    int left = 0, top = 0, delay = 0, disposal = 0;
                    if (Wic.FrameGetMetadataQueryReader(frame, &reader) >= 0 && reader != null)
                    {
                        left = Math.Max(0, ReadNumber(reader, "/imgdesc/Left"));
                        top = Math.Max(0, ReadNumber(reader, "/imgdesc/Top"));
                        delay = Math.Max(0, ReadNumber(reader, "/grctlext/Delay"));
                        disposal = Math.Max(0, ReadNumber(reader, "/grctlext/Disposal"));
                    }

                    Check(Wic.CreateFormatConverter(factory, &converter));
                    Check(Wic.FormatConverterInitialize(converter, frame, &rgba));
                    int bytes = w * h * 4;
                    if (rect.Length < bytes)
                        rect = new byte[bytes];
                    fixed (byte* p = rect)
                        Check(Wic.CopyPixels(converter, null, (uint)w * 4, (uint)bytes, p));
                    FrameDisposal dispose = disposal switch
                    {
                        2 => FrameDisposal.Background,
                        3 => FrameDisposal.Previous,
                        _ => FrameDisposal.Keep,
                    };
                    byte[] shown = compositor.Compose(rect.AsSpan(0, bytes), false, left, top, w, h, FrameBlend.Over, dispose);
                    if (cover.Width != canvasWidth || cover.Height != canvasHeight)
                        shown = ImagePixels.Downsample(shown, canvasWidth, canvasHeight, cover.Width, cover.Height);
                    frames[i] = new ImageFrame(shown, ImagePixels.FrameDuration(delay * 10));
                }
                finally
                {
                    Com.Release(reader);
                    Com.Release(converter);
                    Com.Release(frame);
                }
            }

            return new DecodedImage(cover.Width, cover.Height, canvasWidth, canvasHeight, frames, loops);
        }

        /// <summary>The loop count of the NETSCAPE2.0 extension (0 = forever), or 1 when there is none.</summary>
        private readonly int LoopCount()
        {
            void* reader = null;
            if (Wic.DecoderGetMetadataQueryReader(_decoder, &reader) < 0 || reader == null)
                return 1;
            PROPVARIANT application = default, data = default;
            try
            {
                fixed (char* name = "/appext/Application")
                {
                    if (Wic.GetMetadataByName(reader, name, &application) < 0 || application.Vt != (WicConstants.VT_VECTOR | WicConstants.VT_UI1))
                        return 1;
                }

                var id = new ReadOnlySpan<byte>((void*)application.Value2, (int)(uint)application.Value);
                if (!id.SequenceEqual("NETSCAPE2.0"u8) && !id.SequenceEqual("ANIMEXTS1.0"u8))
                    return 1;
                fixed (char* name = "/appext/Data")
                {
                    if (Wic.GetMetadataByName(reader, name, &data) < 0 || data.Vt != (WicConstants.VT_VECTOR | WicConstants.VT_UI1))
                        return 1;
                }

                // Sub-blocks as stored: size 3, id 1, loop count (little-endian), terminator.
                var block = new ReadOnlySpan<byte>((void*)data.Value2, (int)(uint)data.Value);
                if (block.Length >= 4 && block[0] >= 3 && block[1] == 1)
                    return block[2] | (block[3] << 8);
                return 1;
            }
            finally
            {
                Ole32.PropVariantClear(&application);
                Ole32.PropVariantClear(&data);
                Com.Release(reader);
            }
        }

        /// <summary>An unsigned integer metadata value, or -1 when it is missing or of another type.</summary>
        private static int ReadNumber(void* reader, string query)
        {
            PROPVARIANT value = default;
            fixed (char* name = query)
            {
                if (Wic.GetMetadataByName(reader, name, &value) < 0)
                    return -1;
            }

            try
            {
                return value.Vt switch
                {
                    WicConstants.VT_UI1 => (byte)value.Value,
                    WicConstants.VT_UI2 => (ushort)value.Value,
                    WicConstants.VT_UI4 => (int)Math.Min((uint)value.Value, int.MaxValue),
                    _ => -1,
                };
            }
            finally
            {
                Ole32.PropVariantClear(&value);
            }
        }

        public void Dispose()
        {
            Com.Release(ref Frame0);
            Com.Release(ref _decoder);
            Com.Release(ref _stream);
        }

        private static void Check(int hr)
        {
            if (hr < 0)
                Throw(hr);
        }

        private static void Throw(int hr) =>
            throw new ImageDecodeException("The image could not be decoded (WIC HRESULT 0x" + ((uint)hr).ToString("X8", System.Globalization.CultureInfo.InvariantCulture) + ").");
    }
}
