using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Fuju.Windows.Direct3D;

// Structs from d3d11.h, dxgi.h and dxgi1_2.h, with the header's field order and types (UINT is uint,
// BOOL is int, enums are uint). Fuju.Windows.Tests compares every size and offset with the C++
// compiler's.

/// <summary>The interface identifiers this assembly asks for, from the SDK headers.</summary>
internal static class Iids
{
    public static readonly Guid IDXGIFactory2 = new(0x50c83a1c, 0xe072, 0x4c48, 0x87, 0xb0, 0x36, 0x30, 0xfa, 0x36, 0xa6, 0xd0);
    public static readonly Guid IDXGIAdapter1 = new(0x29038f61, 0x3839, 0x4626, 0x91, 0xfd, 0x08, 0x68, 0x79, 0x01, 0x1a, 0x05);
    public static readonly Guid IDXGIDevice = new(0x54ec77fa, 0x1377, 0x44e6, 0x8c, 0x32, 0x88, 0xfd, 0x5f, 0x44, 0xc8, 0x4c);
    public static readonly Guid IDXGISwapChain2 = new(0xa8be2ac4, 0x199f, 0x4946, 0xb3, 0x31, 0x79, 0x59, 0x9f, 0xb9, 0x8d, 0xe7);
    public static readonly Guid ID3D11Texture2D = new(0x6f15aaf2, 0xd208, 0x4e89, 0x9a, 0xb4, 0x48, 0x95, 0x35, 0xd3, 0x4f, 0x9c);
    public static readonly Guid ID3D11Device1 = new(0xa04bfb29, 0x08ef, 0x43d6, 0xa4, 0x9c, 0xa9, 0xbd, 0xbd, 0xcb, 0xe6, 0x86);
    public static readonly Guid IDXGIKeyedMutex = new(0x9d8e1289, 0xd7b3, 0x465f, 0x81, 0x26, 0x25, 0x0e, 0x34, 0x9a, 0xf8, 0x5d);
    public static readonly Guid ID3D11Device5 = new(0x8ffde202, 0xa0e7, 0x45df, 0x9e, 0x01, 0xe8, 0x37, 0x80, 0x1b, 0x5e, 0xa0);
    public static readonly Guid ID3D11DeviceContext4 = new(0x917600da, 0xf58c, 0x4c33, 0x98, 0xd8, 0x3e, 0x15, 0xb3, 0x90, 0xfa, 0x24);
    public static readonly Guid ID3D11Fence = new(0xaffde9d1, 0x1df7, 0x4bb7, 0x8a, 0x34, 0x0f, 0x46, 0x25, 0x1d, 0xab, 0x80);
    public static readonly Guid IDCompositionDevice = new(0xc37ea93a, 0xe7aa, 0x450d, 0xb1, 0x6f, 0x97, 0x46, 0xcb, 0x04, 0x07, 0xf3);
}

/// <summary>Constants from the headers.</summary>
internal static class D3D
{
    public const uint DXGI_FORMAT_UNKNOWN = 0;
    public const uint DXGI_FORMAT_R32G32_FLOAT = 16;
    public const uint DXGI_FORMAT_R32_UINT = 42;
    public const uint DXGI_FORMAT_R8G8B8A8_UNORM = 28;
    public const uint DXGI_FORMAT_R8G8_UNORM = 49;
    public const uint DXGI_FORMAT_R8_UNORM = 61;
    public const uint DXGI_FORMAT_B8G8R8A8_UNORM = 87;
    public const uint DXGI_FORMAT_NV12 = 103;
    public const uint DXGI_FORMAT_YUY2 = 107;
    public const uint DXGI_FORMAT_D24_UNORM_S8_UINT = 45;

    public const uint DXGI_USAGE_RENDER_TARGET_OUTPUT = 0x20;
    public const uint DXGI_USAGE_SHADER_INPUT = 0x10;
    public const uint DXGI_SCALING_STRETCH = 0;
    public const uint DXGI_SCALING_NONE = 1;
    public const uint DXGI_SWAP_EFFECT_FLIP_DISCARD = 4;
    public const uint DXGI_SWAP_EFFECT_FLIP_SEQUENTIAL = 3;
    public const uint DXGI_ALPHA_MODE_PREMULTIPLIED = 1;
    public const uint DXGI_ALPHA_MODE_IGNORE = 3;
    public const uint DXGI_SWAP_CHAIN_FLAG_FRAME_LATENCY_WAITABLE_OBJECT = 64;
    public const uint DXGI_MWA_NO_WINDOW_CHANGES = 1;
    public const uint DXGI_MWA_NO_ALT_ENTER = 2;
    public const uint DXGI_ADAPTER_FLAG_SOFTWARE = 2;
    public const int DXGI_ERROR_DEVICE_REMOVED = unchecked((int)0x887A0005);
    public const int DXGI_ERROR_DEVICE_RESET = unchecked((int)0x887A0007);
    public const int DXGI_STATUS_OCCLUDED = 0x087A0001;
    public const uint DXGI_PRESENT_TEST = 0x00000001;

    public const uint D3D_DRIVER_TYPE_HARDWARE = 1;
    public const uint D3D_DRIVER_TYPE_WARP = 5;
    public const uint D3D_FEATURE_LEVEL_11_0 = 0xb000;
    public const uint D3D_FEATURE_LEVEL_11_1 = 0xb100;
    public const uint D3D11_SDK_VERSION = 7;
    public const uint D3D11_CREATE_DEVICE_SINGLETHREADED = 0x1;
    public const uint D3D11_CREATE_DEVICE_BGRA_SUPPORT = 0x20;

    public const uint D3D11_USAGE_DEFAULT = 0;
    public const uint D3D11_USAGE_IMMUTABLE = 1;
    public const uint D3D11_USAGE_DYNAMIC = 2;
    public const uint D3D11_USAGE_STAGING = 3;
    public const uint D3D11_BIND_VERTEX_BUFFER = 0x1;
    public const uint D3D11_BIND_CONSTANT_BUFFER = 0x4;
    public const uint D3D11_BIND_SHADER_RESOURCE = 0x8;
    public const uint D3D11_BIND_RENDER_TARGET = 0x20;
    public const uint D3D11_BIND_DEPTH_STENCIL = 0x40;
    public const uint D3D11_CPU_ACCESS_WRITE = 0x10000;
    public const uint D3D11_CPU_ACCESS_READ = 0x20000;
    public const uint D3D11_RESOURCE_MISC_BUFFER_STRUCTURED = 0x40;
    public const uint D3D11_RESOURCE_MISC_GENERATE_MIPS = 0x1;
    public const uint D3D11_RESOURCE_MISC_SHARED = 0x2;
    public const uint D3D11_RESOURCE_MISC_SHARED_KEYEDMUTEX = 0x100;
    public const uint D3D11_FILTER_MIN_MAG_MIP_LINEAR = 0x15;
    public const uint D3D11_TEXTURE_ADDRESS_CLAMP = 3;
    public const uint D3D11_COMPARISON_NEVER = 1;
    public const float D3D11_FLOAT32_MAX = 3.402823466e+38f;
    public const uint D3D11_SRV_DIMENSION_BUFFER = 1;
    public const uint D3D11_SRV_DIMENSION_TEXTURE2D = 4;
    public const uint D3D11_SRV_DIMENSION_TEXTURE2DARRAY = 5;
    public const uint D3D11_RTV_DIMENSION_TEXTURE2DARRAY = 5;

    /// <summary>The standard sample positions of a multisampled texture, the same on every adapter (quality 0 is the vendor's).</summary>
    public const uint D3D11_STANDARD_MULTISAMPLE_PATTERN = 0xffffffff;
    public const uint D3D11_MAP_READ = 1;
    public const uint D3D11_MAP_WRITE_DISCARD = 4;
    public const uint D3D11_INPUT_PER_VERTEX_DATA = 0;
    public const uint D3D11_INPUT_PER_INSTANCE_DATA = 1;

    public const uint D3D11_BLEND_ZERO = 1;
    public const uint D3D11_BLEND_ONE = 2;
    public const uint D3D11_BLEND_INV_SRC_COLOR = 4;
    public const uint D3D11_BLEND_INV_SRC_ALPHA = 6;
    public const uint D3D11_BLEND_OP_ADD = 1;
    public const byte D3D11_COLOR_WRITE_ENABLE_ALL = 0xF;
    public const uint D3D11_FILL_SOLID = 3;
    public const uint D3D11_CULL_NONE = 1;
    public const uint D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST = 4;
    public const uint D3D11_PRIMITIVE_TOPOLOGY_TRIANGLESTRIP = 5;

    public const uint D3D11_COMPARISON_NOT_EQUAL = 6;
    public const uint D3D11_COMPARISON_ALWAYS = 8;
    public const uint D3D11_DEPTH_WRITE_MASK_ZERO = 0;
    public const uint D3D11_STENCIL_OP_KEEP = 1;
    public const uint D3D11_STENCIL_OP_ZERO = 2;
    public const uint D3D11_STENCIL_OP_INVERT = 6;
    public const uint D3D11_STENCIL_OP_INCR = 7;
    public const uint D3D11_STENCIL_OP_DECR = 8;
    public const uint D3D11_CLEAR_STENCIL = 0x2;

    /// <summary><c>D3D11_REQ_TEXTURE2D_U_OR_V_DIMENSION</c>: the largest 2D texture at feature level 11.</summary>
    public const int D3D11_REQ_TEXTURE2D_U_OR_V_DIMENSION = 16384;
}

[StructLayout(LayoutKind.Sequential)]
internal struct DXGI_SAMPLE_DESC
{
    public uint Count;
    public uint Quality;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct DXGI_ADAPTER_DESC1
{
    public fixed char Description[128];
    public uint VendorId;
    public uint DeviceId;
    public uint SubSysId;
    public uint Revision;
    public nuint DedicatedVideoMemory;
    public nuint DedicatedSystemMemory;
    public nuint SharedSystemMemory;
    public uint AdapterLuidLow;
    public int AdapterLuidHigh;
    public uint Flags;
}

[StructLayout(LayoutKind.Sequential)]
internal struct DXGI_SWAP_CHAIN_DESC1
{
    public uint Width;
    public uint Height;
    public uint Format;
    public int Stereo;
    public DXGI_SAMPLE_DESC SampleDesc;
    public uint BufferUsage;
    public uint BufferCount;
    public uint Scaling;
    public uint SwapEffect;
    public uint AlphaMode;
    public uint Flags;
}

[StructLayout(LayoutKind.Sequential)]
internal struct DXGI_FRAME_STATISTICS
{
    public uint PresentCount;
    public uint PresentRefreshCount;
    public uint SyncRefreshCount;
    public long SyncQPCTime;
    public long SyncGPUTime;
}

[StructLayout(LayoutKind.Sequential)]
internal struct D3D11_BUFFER_DESC
{
    public uint ByteWidth;
    public uint Usage;
    public uint BindFlags;
    public uint CPUAccessFlags;
    public uint MiscFlags;
    public uint StructureByteStride;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct D3D11_SUBRESOURCE_DATA
{
    public void* SysMem;
    public uint SysMemPitch;
    public uint SysMemSlicePitch;
}

[StructLayout(LayoutKind.Sequential)]
internal struct D3D11_TEXTURE2D_DESC
{
    public uint Width;
    public uint Height;
    public uint MipLevels;
    public uint ArraySize;
    public uint Format;
    public DXGI_SAMPLE_DESC SampleDesc;
    public uint Usage;
    public uint BindFlags;
    public uint CPUAccessFlags;
    public uint MiscFlags;
}

/// <summary>
/// <c>D3D11_SHADER_RESOURCE_VIEW_DESC</c> with the <c>Buffer</c>, <c>Texture2D</c> and <c>Texture2DArray</c> members of
/// its union. The union is 16 bytes (its largest members hold four UINTs).
/// </summary>
[StructLayout(LayoutKind.Explicit, Size = 24)]
internal struct D3D11_SHADER_RESOURCE_VIEW_DESC
{
    [FieldOffset(0)] public uint Format;
    [FieldOffset(4)] public uint ViewDimension;
    [FieldOffset(8)] public uint BufferFirstElement;
    [FieldOffset(12)] public uint BufferNumElements;
    [FieldOffset(8)] public uint Texture2DMostDetailedMip;
    [FieldOffset(12)] public uint Texture2DMipLevels;
    [FieldOffset(8)] public uint Texture2DArrayMostDetailedMip;
    [FieldOffset(12)] public uint Texture2DArrayMipLevels;
    [FieldOffset(16)] public uint Texture2DArrayFirstArraySlice;
    [FieldOffset(20)] public uint Texture2DArrayArraySize;
}

/// <summary>
/// <c>D3D11_RENDER_TARGET_VIEW_DESC</c> with the <c>Texture2DArray</c> member of its union. The union is 12 bytes (its
/// largest members hold three UINTs).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct D3D11_RENDER_TARGET_VIEW_DESC
{
    public uint Format;
    public uint ViewDimension;
    public uint Texture2DArrayMipSlice;
    public uint Texture2DArrayFirstArraySlice;
    public uint Texture2DArrayArraySize;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct D3D11_INPUT_ELEMENT_DESC
{
    public byte* SemanticName;
    public uint SemanticIndex;
    public uint Format;
    public uint InputSlot;
    public uint AlignedByteOffset;
    public uint InputSlotClass;
    public uint InstanceDataStepRate;
}

[StructLayout(LayoutKind.Sequential)]
internal struct D3D11_RENDER_TARGET_BLEND_DESC
{
    public int BlendEnable;
    public uint SrcBlend;
    public uint DestBlend;
    public uint BlendOp;
    public uint SrcBlendAlpha;
    public uint DestBlendAlpha;
    public uint BlendOpAlpha;
    public byte RenderTargetWriteMask;
}

[StructLayout(LayoutKind.Sequential)]
internal struct D3D11_BLEND_DESC
{
    public int AlphaToCoverageEnable;
    public int IndependentBlendEnable;
    public RenderTargetBlends RenderTarget;

    [InlineArray(8)]
    internal struct RenderTargetBlends
    {
        private D3D11_RENDER_TARGET_BLEND_DESC _element0;
    }
}

/// <summary><c>D3D11_RECT</c> (a <c>RECT</c>): a scissor rectangle, or a dirty rectangle of a present.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct D3D11_RECT
{
    public int Left;
    public int Top;
    public int Right;
    public int Bottom;
}

/// <summary><c>DXGI_PRESENT_PARAMETERS</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct DXGI_PRESENT_PARAMETERS
{
    public uint DirtyRectsCount;
    public D3D11_RECT* DirtyRects;
    public D3D11_RECT* ScrollRect;
    public void* ScrollOffset;
}

[StructLayout(LayoutKind.Sequential)]
internal struct D3D11_RASTERIZER_DESC
{
    public uint FillMode;
    public uint CullMode;
    public int FrontCounterClockwise;
    public int DepthBias;
    public float DepthBiasClamp;
    public float SlopeScaledDepthBias;
    public int DepthClipEnable;
    public int ScissorEnable;
    public int MultisampleEnable;
    public int AntialiasedLineEnable;
}

[StructLayout(LayoutKind.Sequential)]
internal struct D3D11_DEPTH_STENCILOP_DESC
{
    public uint StencilFailOp;
    public uint StencilDepthFailOp;
    public uint StencilPassOp;
    public uint StencilFunc;
}

[StructLayout(LayoutKind.Sequential)]
internal struct D3D11_DEPTH_STENCIL_DESC
{
    public int DepthEnable;
    public uint DepthWriteMask;
    public uint DepthFunc;
    public int StencilEnable;
    public byte StencilReadMask;
    public byte StencilWriteMask;
    public D3D11_DEPTH_STENCILOP_DESC FrontFace;
    public D3D11_DEPTH_STENCILOP_DESC BackFace;
}

[StructLayout(LayoutKind.Sequential)]
internal struct D3D11_VIEWPORT
{
    public float TopLeftX;
    public float TopLeftY;
    public float Width;
    public float Height;
    public float MinDepth;
    public float MaxDepth;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct D3D11_MAPPED_SUBRESOURCE
{
    public void* Data;
    public uint RowPitch;
    public uint DepthPitch;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct D3D11_SAMPLER_DESC
{
    public uint Filter;
    public uint AddressU;
    public uint AddressV;
    public uint AddressW;
    public float MipLODBias;
    public uint MaxAnisotropy;
    public uint ComparisonFunc;
    public fixed float BorderColor[4];
    public float MinLOD;
    public float MaxLOD;
}

internal struct D3D11_BOX
{
    public uint Left;
    public uint Top;
    public uint Front;
    public uint Right;
    public uint Bottom;
    public uint Back;
}

/// <summary>The exported functions of d3d11.dll, bound directly at link time.</summary>
internal static unsafe partial class D3D11Exports
{
    [LibraryImport(Interop.Libraries.D3D11)]
    internal static partial int D3D11CreateDevice(void* adapter, uint driverType, nint software, uint flags,
        uint* featureLevels, uint featureLevelCount, uint sdkVersion, ID3D11Device** device, uint* featureLevel,
        ID3D11DeviceContext** context);
}
