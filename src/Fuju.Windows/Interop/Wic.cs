using System.Runtime.InteropServices;

namespace Fuju.Windows.Interop;

/// <summary>The COM entry points of <c>ole32</c> the image decoder uses.</summary>
internal static unsafe partial class Ole32
{
    [LibraryImport(Libraries.Ole32)]
    internal static partial int CoCreateInstance(Guid* clsid, void* outer, uint context, Guid* iid, void** result);

    /// <summary>Keeps the process's multithreaded apartment alive, so that any thread without an apartment of its own is in it.</summary>
    [LibraryImport(Libraries.Ole32)]
    internal static partial int CoIncrementMTAUsage(nint* cookie);

    [LibraryImport(Libraries.Ole32)]
    internal static partial int PropVariantClear(PROPVARIANT* value);
}

/// <summary>
/// A <c>PROPVARIANT</c>, as far as the decoder reads one: the type and the first two pointer-sized words of the
/// value (a scalar, or a counted vector's count and elements).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct PROPVARIANT
{
    public ushort Vt;
    public ushort Reserved1;
    public ushort Reserved2;
    public ushort Reserved3;
    public nint Value;
    public nint Value2;
}

/// <summary>A <c>WICRect</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct WICRect
{
    public int X;
    public int Y;
    public int Width;
    public int Height;
}

/// <summary>Constants from <c>wincodec.h</c>, <c>wtypes.h</c>, <c>objbase.h</c> and <c>winerror.h</c>, with the headers' names.</summary>
/// <remarks>The ABI probe (<c>Fuju.Windows.Tests</c>, <c>Interop/AbiProbe.targets</c>) compares each with the C++ compiler's value.</remarks>
internal static class WicConstants
{
    public const uint CLSCTX_INPROC_SERVER = 1;
    public const int WICDecodeMetadataCacheOnDemand = 0;
    public const int WICBitmapDitherTypeNone = 0;
    public const int WICBitmapPaletteTypeCustom = 0;
    public const int WICBitmapInterpolationModeFant = 3;
    public const int WICBitmapCacheOnLoad = 2;
    public const int WICColorContextProfile = 1;
    public const int WICColorContextExifColorSpace = 2;
    public const ushort VT_UI1 = 17;
    public const ushort VT_UI2 = 18;
    public const ushort VT_UI4 = 19;
    public const ushort VT_VECTOR = 0x1000;
    public const int WICBitmapEncoderNoCache = 2;
    public const int WINCODEC_ERR_PROPERTYNOTFOUND = unchecked((int)0x88982F40);
    public const int WINCODEC_ERR_COMPONENTNOTFOUND = unchecked((int)0x88982F50);
}

/// <summary>The vtable slots of the WIC methods the decoder calls, named <c>Interface_Method</c> (see <c>Typography/Interop/Slots.cs</c>).</summary>
/// <remarks>Checked against <c>wincodec.h</c> by the ABI probe.</remarks>
internal static class WicSlots
{
    public const int IWICImagingFactory_CreateDecoderFromStream = 4;
    public const int IWICImagingFactory_CreateFormatConverter = 10;
    public const int IWICImagingFactory_CreateBitmapScaler = 11;
    public const int IWICImagingFactory_CreateStream = 14;
    public const int IWICImagingFactory_CreateColorContext = 15;
    public const int IWICImagingFactory_CreateColorTransformer = 16;
    public const int IWICImagingFactory_CreateBitmap = 17;
    public const int IWICImagingFactory_CreateEncoder = 8;
    public const int IWICImagingFactory_CreateBitmapFromHICON = 22;

    public const int IWICStream_InitializeFromFilename = 15;

    public const int IWICBitmapEncoder_Initialize = 3;
    public const int IWICBitmapEncoder_CreateNewFrame = 10;
    public const int IWICBitmapEncoder_Commit = 11;
    public const int IWICBitmapFrameEncode_Initialize = 3;
    public const int IWICBitmapFrameEncode_WriteSource = 11;
    public const int IWICBitmapFrameEncode_Commit = 12;

    public const int IWICStream_InitializeFromMemory = 16;

    public const int IWICBitmapDecoder_GetContainerFormat = 5;
    public const int IWICBitmapDecoder_GetMetadataQueryReader = 8;
    public const int IWICBitmapDecoder_GetFrameCount = 12;
    public const int IWICBitmapDecoder_GetFrame = 13;

    public const int IWICBitmapSource_GetSize = 3;
    public const int IWICBitmapSource_GetPixelFormat = 4;
    public const int IWICBitmapSource_CopyPixels = 7;

    public const int IWICBitmapFrameDecode_GetMetadataQueryReader = 8;
    public const int IWICBitmapFrameDecode_GetColorContexts = 9;

    public const int IWICFormatConverter_Initialize = 8;
    public const int IWICBitmapScaler_Initialize = 8;
    public const int IWICColorTransform_Initialize = 8;

    public const int IWICColorContext_InitializeFromExifColorSpace = 5;
    public const int IWICColorContext_GetType = 6;
    public const int IWICColorContext_GetExifColorSpace = 8;

    public const int IWICMetadataQueryReader_GetMetadataByName = 5;
}

/// <summary>Interface ids, named after their interfaces; the ABI probe compares each with <c>__uuidof</c>.</summary>
internal static class WicIids
{
    public static readonly Guid IWICImagingFactory = new(0xec5ec8a9, 0xc395, 0x4314, 0x9c, 0x77, 0x54, 0xd7, 0xa9, 0x35, 0xff, 0x70);
}

/// <summary>Class ids, pixel formats and container formats from <c>wincodec.h</c>, with the headers' names.</summary>
internal static class WicGuids
{
    public static readonly Guid CLSID_WICImagingFactory2 = new(0x317d06e8, 0x5f24, 0x433d, 0xbd, 0xf7, 0x79, 0xce, 0x68, 0xd8, 0xab, 0xc2);
    public static readonly Guid GUID_WICPixelFormat32bppPRGBA = new(0x3cc4a650, 0xa527, 0x4d37, 0xa9, 0x16, 0x31, 0x42, 0xc7, 0xeb, 0xed, 0xba);
    public static readonly Guid GUID_WICPixelFormat32bppRGBA = new(0xf5c7ad2d, 0x6a8d, 0x43dd, 0xa7, 0xa8, 0xa2, 0x99, 0x35, 0x26, 0x1a, 0xe9);
    public static readonly Guid GUID_WICPixelFormat32bppPBGRA = new(0x6fddc324, 0x4e03, 0x4bfe, 0xb1, 0x85, 0x3d, 0x77, 0x76, 0x8d, 0xc9, 0x10);
    public static readonly Guid GUID_WICPixelFormat32bppBGRA = new(0x6fddc324, 0x4e03, 0x4bfe, 0xb1, 0x85, 0x3d, 0x77, 0x76, 0x8d, 0xc9, 0x0f);
    public static readonly Guid GUID_ContainerFormatJpeg = new(0x19e4a5aa, 0x5662, 0x4fc5, 0xa0, 0xc0, 0x17, 0x58, 0x02, 0x8e, 0x10, 0x57);
    public static readonly Guid GUID_ContainerFormatPng = new(0x1b7cfaf4, 0x713f, 0x473c, 0xbb, 0xcd, 0x61, 0x37, 0x42, 0x5f, 0xae, 0xaf);
    public static readonly Guid GUID_ContainerFormatGif = new(0x1f8a5601, 0x7d4d, 0x4cbd, 0x9c, 0x82, 0x1b, 0xc8, 0xd4, 0xee, 0xb9, 0xa5);
}

/// <summary>Thin calls through the vtables of the WIC interfaces; every method returns the HRESULT.</summary>
internal static unsafe class Wic
{
    private static void* S(void* o, int slot) => Com.Slot(o, slot);

    public static int CreateDecoderFromStream(void* factory, void* stream, void** decoder) =>
        ((delegate* unmanaged[Stdcall]<void*, void*, Guid*, int, void**, int>)S(factory, WicSlots.IWICImagingFactory_CreateDecoderFromStream))(
            factory, stream, null, WicConstants.WICDecodeMetadataCacheOnDemand, decoder);

    public static int CreateFormatConverter(void* factory, void** converter) =>
        ((delegate* unmanaged[Stdcall]<void*, void**, int>)S(factory, WicSlots.IWICImagingFactory_CreateFormatConverter))(factory, converter);

    public static int CreateBitmapScaler(void* factory, void** scaler) =>
        ((delegate* unmanaged[Stdcall]<void*, void**, int>)S(factory, WicSlots.IWICImagingFactory_CreateBitmapScaler))(factory, scaler);

    public static int CreateStream(void* factory, void** stream) =>
        ((delegate* unmanaged[Stdcall]<void*, void**, int>)S(factory, WicSlots.IWICImagingFactory_CreateStream))(factory, stream);

    public static int CreateColorContext(void* factory, void** context) =>
        ((delegate* unmanaged[Stdcall]<void*, void**, int>)S(factory, WicSlots.IWICImagingFactory_CreateColorContext))(factory, context);

    public static int CreateColorTransformer(void* factory, void** transform) =>
        ((delegate* unmanaged[Stdcall]<void*, void**, int>)S(factory, WicSlots.IWICImagingFactory_CreateColorTransformer))(factory, transform);

    public static int StreamInitializeFromMemory(void* stream, byte* data, uint size) =>
        ((delegate* unmanaged[Stdcall]<void*, byte*, uint, int>)S(stream, WicSlots.IWICStream_InitializeFromMemory))(stream, data, size);

    public static int GetContainerFormat(void* decoder, Guid* format) =>
        ((delegate* unmanaged[Stdcall]<void*, Guid*, int>)S(decoder, WicSlots.IWICBitmapDecoder_GetContainerFormat))(decoder, format);

    public static int DecoderGetMetadataQueryReader(void* decoder, void** reader) =>
        ((delegate* unmanaged[Stdcall]<void*, void**, int>)S(decoder, WicSlots.IWICBitmapDecoder_GetMetadataQueryReader))(decoder, reader);

    public static int GetFrameCount(void* decoder, uint* count) =>
        ((delegate* unmanaged[Stdcall]<void*, uint*, int>)S(decoder, WicSlots.IWICBitmapDecoder_GetFrameCount))(decoder, count);

    public static int GetFrame(void* decoder, uint index, void** frame) =>
        ((delegate* unmanaged[Stdcall]<void*, uint, void**, int>)S(decoder, WicSlots.IWICBitmapDecoder_GetFrame))(decoder, index, frame);

    public static int GetSize(void* source, uint* width, uint* height) =>
        ((delegate* unmanaged[Stdcall]<void*, uint*, uint*, int>)S(source, WicSlots.IWICBitmapSource_GetSize))(source, width, height);

    public static int GetPixelFormat(void* source, Guid* format) =>
        ((delegate* unmanaged[Stdcall]<void*, Guid*, int>)S(source, WicSlots.IWICBitmapSource_GetPixelFormat))(source, format);

    public static int CreateBitmap(void* factory, uint width, uint height, Guid* format, int cacheOption, void** bitmap) =>
        ((delegate* unmanaged[Stdcall]<void*, uint, uint, Guid*, int, void**, int>)S(factory, WicSlots.IWICImagingFactory_CreateBitmap))(factory, width, height, format, cacheOption, bitmap);

    public static int CopyPixels(void* source, WICRect* rect, uint stride, uint size, byte* buffer) =>
        ((delegate* unmanaged[Stdcall]<void*, WICRect*, uint, uint, byte*, int>)S(source, WicSlots.IWICBitmapSource_CopyPixels))(source, rect, stride, size, buffer);

    public static int FrameGetMetadataQueryReader(void* frame, void** reader) =>
        ((delegate* unmanaged[Stdcall]<void*, void**, int>)S(frame, WicSlots.IWICBitmapFrameDecode_GetMetadataQueryReader))(frame, reader);

    public static int GetColorContexts(void* frame, uint count, void** contexts, uint* actual) =>
        ((delegate* unmanaged[Stdcall]<void*, uint, void**, uint*, int>)S(frame, WicSlots.IWICBitmapFrameDecode_GetColorContexts))(frame, count, contexts, actual);

    public static int FormatConverterInitialize(void* converter, void* source, Guid* format) =>
        ((delegate* unmanaged[Stdcall]<void*, void*, Guid*, int, void*, double, int, int>)S(converter, WicSlots.IWICFormatConverter_Initialize))(
            converter, source, format, WicConstants.WICBitmapDitherTypeNone, null, 0.0, WicConstants.WICBitmapPaletteTypeCustom);

    public static int ScalerInitialize(void* scaler, void* source, uint width, uint height, int mode) =>
        ((delegate* unmanaged[Stdcall]<void*, void*, uint, uint, int, int>)S(scaler, WicSlots.IWICBitmapScaler_Initialize))(scaler, source, width, height, mode);

    public static int ColorTransformInitialize(void* transform, void* source, void* from, void* to, Guid* format) =>
        ((delegate* unmanaged[Stdcall]<void*, void*, void*, void*, Guid*, int>)S(transform, WicSlots.IWICColorTransform_Initialize))(transform, source, from, to, format);

    public static int ColorContextInitializeFromExifColorSpace(void* context, uint value) =>
        ((delegate* unmanaged[Stdcall]<void*, uint, int>)S(context, WicSlots.IWICColorContext_InitializeFromExifColorSpace))(context, value);

    public static int ColorContextGetType(void* context, int* type) =>
        ((delegate* unmanaged[Stdcall]<void*, int*, int>)S(context, WicSlots.IWICColorContext_GetType))(context, type);

    public static int ColorContextGetExifColorSpace(void* context, uint* value) =>
        ((delegate* unmanaged[Stdcall]<void*, uint*, int>)S(context, WicSlots.IWICColorContext_GetExifColorSpace))(context, value);

    public static int GetMetadataByName(void* reader, char* name, PROPVARIANT* value) =>
        ((delegate* unmanaged[Stdcall]<void*, char*, PROPVARIANT*, int>)S(reader, WicSlots.IWICMetadataQueryReader_GetMetadataByName))(reader, name, value);
}
