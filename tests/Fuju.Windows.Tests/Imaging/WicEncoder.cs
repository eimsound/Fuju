using Fuju.Windows.Interop;

namespace Fuju.Windows.Tests.Imaging;

/// <summary>The vtable slots of the WIC encoder methods the tests call; checked against <c>wincodec.h</c> by the ABI probe.</summary>
internal static class EncoderSlots
{
    public const int IWICImagingFactory_CreateEncoder = 8;
    public const int IStream_Seek = 5;
    public const int IWICBitmapEncoder_Initialize = 3;
    public const int IWICBitmapEncoder_CreateNewFrame = 10;
    public const int IWICBitmapEncoder_Commit = 11;
    public const int IWICBitmapFrameEncode_Initialize = 3;
    public const int IWICBitmapFrameEncode_SetSize = 4;
    public const int IWICBitmapFrameEncode_SetPixelFormat = 6;
    public const int IWICBitmapFrameEncode_WritePixels = 10;
    public const int IWICBitmapFrameEncode_Commit = 12;
}

/// <summary>Constants of the test encoder, with the headers' names.</summary>
internal static class EncoderConstants
{
    public const int WICBitmapEncoderNoCache = 2;
    public const int STREAM_SEEK_CUR = 1;
}

/// <summary>Container and pixel formats of the test encoder, with the headers' names.</summary>
internal static class EncoderGuids
{
    public static readonly Guid GUID_ContainerFormatPng = new(0x1b7cfaf4, 0x713f, 0x473c, 0xbb, 0xcd, 0x61, 0x37, 0x42, 0x5f, 0xae, 0xaf);
    public static readonly Guid GUID_WICPixelFormat24bppBGR = new(0x6fddc324, 0x4e03, 0x4bfe, 0xb1, 0x85, 0x3d, 0x77, 0x76, 0x8d, 0xc9, 0x0c);
}

/// <summary>Encodes test images with WIC (JPEG at WIC's default quality, 0.9; PNG), so large inputs need not be committed.</summary>
internal static unsafe class WicEncoder
{
    private static void* Factory()
    {
        Guid clsid = WicGuids.CLSID_WICImagingFactory2;
        Guid iid = WicIids.IWICImagingFactory;
        void* factory = null;
        Com.Check(Ole32.CoCreateInstance(&clsid, null, WicConstants.CLSCTX_INPROC_SERVER, &iid, &factory), "CoCreateInstance");
        return factory;
    }

    /// <summary>Encodes straight BGRA (PNG) or BGR (JPEG) pixels.</summary>
    /// <param name="jpeg">JPEG of BGR pixels if set, else PNG of BGRA pixels.</param>
    public static byte[] Encode(bool jpeg, int width, int height, byte[] pixels)
    {
        void* factory = Factory();
        void* stream = null, encoder = null, frame = null;
        byte[] buffer = new byte[pixels.Length + (1 << 20)];
        try
        {
            fixed (byte* output = buffer)
            fixed (byte* input = pixels)
            {
                Com.Check(Wic.CreateStream(factory, &stream), "CreateStream");
                Com.Check(Wic.StreamInitializeFromMemory(stream, output, (uint)buffer.Length), "InitializeFromMemory");
                Guid container = jpeg ? WicGuids.GUID_ContainerFormatJpeg : EncoderGuids.GUID_ContainerFormatPng;
                Com.Check(((delegate* unmanaged[Stdcall]<void*, Guid*, Guid*, void**, int>)Com.Slot(factory, EncoderSlots.IWICImagingFactory_CreateEncoder))(factory, &container, null, &encoder), "CreateEncoder");
                Com.Check(((delegate* unmanaged[Stdcall]<void*, void*, int, int>)Com.Slot(encoder, EncoderSlots.IWICBitmapEncoder_Initialize))(encoder, stream, EncoderConstants.WICBitmapEncoderNoCache), "Initialize");
                Com.Check(((delegate* unmanaged[Stdcall]<void*, void**, void*, int>)Com.Slot(encoder, EncoderSlots.IWICBitmapEncoder_CreateNewFrame))(encoder, &frame, null), "CreateNewFrame");
                Com.Check(((delegate* unmanaged[Stdcall]<void*, void*, int>)Com.Slot(frame, EncoderSlots.IWICBitmapFrameEncode_Initialize))(frame, null), "Frame.Initialize");
                Com.Check(((delegate* unmanaged[Stdcall]<void*, uint, uint, int>)Com.Slot(frame, EncoderSlots.IWICBitmapFrameEncode_SetSize))(frame, (uint)width, (uint)height), "SetSize");
                Guid format = jpeg ? EncoderGuids.GUID_WICPixelFormat24bppBGR : WicGuids.GUID_WICPixelFormat32bppBGRA;
                Com.Check(((delegate* unmanaged[Stdcall]<void*, Guid*, int>)Com.Slot(frame, EncoderSlots.IWICBitmapFrameEncode_SetPixelFormat))(frame, &format), "SetPixelFormat");
                int bpp = jpeg ? 3 : 4;
                Com.Check(((delegate* unmanaged[Stdcall]<void*, uint, uint, uint, byte*, int>)Com.Slot(frame, EncoderSlots.IWICBitmapFrameEncode_WritePixels))(frame, (uint)height, (uint)(width * bpp), (uint)pixels.Length, input), "WritePixels");
                Com.Check(((delegate* unmanaged[Stdcall]<void*, int>)Com.Slot(frame, EncoderSlots.IWICBitmapFrameEncode_Commit))(frame), "Frame.Commit");
                Com.Check(((delegate* unmanaged[Stdcall]<void*, int>)Com.Slot(encoder, EncoderSlots.IWICBitmapEncoder_Commit))(encoder), "Commit");
                ulong position;
                Com.Check(((delegate* unmanaged[Stdcall]<void*, long, int, ulong*, int>)Com.Slot(stream, EncoderSlots.IStream_Seek))(stream, 0, EncoderConstants.STREAM_SEEK_CUR, &position), "Seek");
                return buffer.AsSpan(0, (int)position).ToArray();
            }
        }
        finally
        {
            Com.Release(frame);
            Com.Release(encoder);
            Com.Release(stream);
            Com.Release(factory);
        }
    }

    /// <summary>
    /// Deterministic "photographic" content: smooth gradients with blobs and fine noise, so that JPEG and PNG
    /// compress it about as they do a photograph. <paramref name="channels"/> is 3 (BGR) or 4 (BGRA, opaque).
    /// </summary>
    public static byte[] Photo(int width, int height, int channels)
    {
        var pixels = new byte[width * height * channels];
        uint seed = 12345;
        for (int y = 0; y < height; y++)
        {
            int row = y * width * channels;
            float fy = (float)y / height;
            for (int x = 0; x < width; x++)
            {
                float fx = (float)x / width;
                seed = seed * 1664525 + 1013904223;
                int noise = (int)(seed >> 28) - 8;
                float blob = MathF.Sin(fx * 9.1f + MathF.Cos(fy * 7.3f)) * MathF.Cos(fy * 5.7f - fx * 2.1f);
                int i = row + x * channels;
                pixels[i] = (byte)Math.Clamp((int)(120 + 90 * blob + 40 * fy) + noise, 0, 255);
                pixels[i + 1] = (byte)Math.Clamp((int)(100 + 70 * MathF.Sin(fx * 4 + fy * 3)) + noise, 0, 255);
                pixels[i + 2] = (byte)Math.Clamp((int)(60 + 150 * fx * (1 - fy) + 30 * blob) + noise, 0, 255);
                if (channels == 4)
                    pixels[i + 3] = 255;
            }
        }

        return pixels;
    }
}
