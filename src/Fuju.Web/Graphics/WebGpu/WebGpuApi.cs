// Hand-written bindings for webgpu.h: the declarations every implementation of the header shares.
//
// This file is written to be shared, unchanged, by every renderer that calls webgpu.h: the browser's
// (emdawnwebgpu v20260423.175430, the version the .NET 11 SDK's Emscripten pins in tools/ports/emdawnwebgpu.py)
// and native wgpu's (wgpu-native v29.0.1.1). It names no platform: the module name comes from
// WebGpuLibrary.Name and the type of string views passed to callbacks from WGPUCallbackStringView, both
// declared by each platform's own file (here WebGpuApi.Browser.cs), which also holds what only one
// implementation has (the surface sources; wgpu-native's wgpu.h extensions; wgpuSurfacePresent, which
// emdawnwebgpu defines as an abort).
//
// Only what the renderers call is declared. Struct layouts follow the header.
//
// ABI facts (from the header):
//   - WGPUFlags (texture, buffer, shader-stage, colour-write and map flags) are uint64_t; WGPUBool is uint32_t.
//   - Strings are WGPUStringView { data, length }; length SIZE_MAX means NUL-terminated.
//   - Asynchronous entry points take a callback-info struct by value and return WGPUFuture { uint64_t }.
//   - Enum value 0 is "undefined" or "binding not used" almost everywhere.
//   - Extension structs chain through WGPUChainedStruct { next, sType } placed first.

#pragma warning disable CS0649 // fields written by native code

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Fuju.Interop.WebGpu;

// ---- Opaque handles: pointer-sized, passed and returned like a pointer ----

internal readonly struct WGPUInstance { public readonly nint Handle; public bool IsNull => Handle == 0; }
internal readonly struct WGPUAdapter { public readonly nint Handle; public bool IsNull => Handle == 0; }
internal readonly struct WGPUDevice { public readonly nint Handle; public bool IsNull => Handle == 0; }
internal readonly struct WGPUQueue { public readonly nint Handle; public bool IsNull => Handle == 0; }
internal readonly struct WGPUSurface { public readonly nint Handle; public bool IsNull => Handle == 0; }
internal readonly struct WGPUTexture { public readonly nint Handle; public bool IsNull => Handle == 0; }
internal readonly struct WGPUTextureView { public readonly nint Handle; public bool IsNull => Handle == 0; }
internal readonly struct WGPUShaderModule { public readonly nint Handle; public bool IsNull => Handle == 0; }
internal readonly struct WGPUBindGroupLayout { public readonly nint Handle; public bool IsNull => Handle == 0; }
internal readonly struct WGPUPipelineLayout { public readonly nint Handle; public bool IsNull => Handle == 0; }
internal readonly struct WGPURenderPipeline { public readonly nint Handle; public bool IsNull => Handle == 0; }
internal readonly struct WGPUBuffer { public readonly nint Handle; public bool IsNull => Handle == 0; }
internal readonly struct WGPUBindGroup { public readonly nint Handle; public bool IsNull => Handle == 0; }
internal readonly struct WGPUCommandEncoder { public readonly nint Handle; public bool IsNull => Handle == 0; }
internal readonly struct WGPURenderPassEncoder { public readonly nint Handle; public bool IsNull => Handle == 0; }
internal readonly struct WGPUCommandBuffer { public readonly nint Handle; public bool IsNull => Handle == 0; }
internal readonly struct WGPUSampler { public readonly nint Handle; public bool IsNull => Handle == 0; }

// ---- Enumerations (uint32_t) ----

internal enum WGPUCallbackMode : uint { WaitAnyOnly = 1, AllowProcessEvents = 2, AllowSpontaneous = 3 }
internal enum WGPUStatus : uint { Success = 1, Error = 2 }
internal enum WGPURequestAdapterStatus : uint { Success = 1, CallbackCancelled = 2, Unavailable = 3, Error = 4 }
internal enum WGPURequestDeviceStatus : uint { Success = 1, CallbackCancelled = 2, Error = 3 }
internal enum WGPUMapAsyncStatus : uint { Success = 1, CallbackCancelled = 2, Error = 3, Aborted = 4 }
internal enum WGPUErrorType : uint { NoError = 1, Validation = 2, OutOfMemory = 3, Internal = 4, Unknown = 5 }
internal enum WGPUErrorFilter : uint { Validation = 1, OutOfMemory = 2, Internal = 3 }
internal enum WGPUPopErrorScopeStatus : uint { Success = 1, CallbackCancelled = 2, Error = 3 }
internal enum WGPUDeviceLostReason : uint { Unknown = 1, Destroyed = 2, CallbackCancelled = 3, FailedCreation = 4 }
internal enum WGPUFeatureLevel : uint { Undefined = 0, Compatibility = 1, Core = 2 }
internal enum WGPUPowerPreference : uint { Undefined = 0, LowPower = 1, HighPerformance = 2 }
internal enum WGPUBackendType : uint { Undefined = 0, Null = 1, WebGPU = 2, D3D11 = 3, D3D12 = 4, Metal = 5, Vulkan = 6, OpenGL = 7, OpenGLES = 8 }

internal enum WGPUTextureFormat : uint
{
    Undefined = 0,
    R8Unorm = 0x01,
    RG8Unorm = 0x0A,
    RGBA8Unorm = 0x16,
    RGBA8UnormSrgb = 0x17,
    BGRA8Unorm = 0x1B,
    BGRA8UnormSrgb = 0x1C,
    Stencil8 = 0x2C,
}

internal enum WGPUPresentMode : uint { Undefined = 0, Fifo = 1, FifoRelaxed = 2, Immediate = 3, Mailbox = 4 }
internal enum WGPUCompositeAlphaMode : uint { Auto = 0, Opaque = 1, Premultiplied = 2, Unpremultiplied = 3, Inherit = 4 }
internal enum WGPUSurfaceGetCurrentTextureStatus : uint { SuccessOptimal = 1, SuccessSuboptimal = 2, Timeout = 3, Outdated = 4, Lost = 5, Error = 6 }
internal enum WGPUBufferBindingType : uint { BindingNotUsed = 0, Undefined = 1, Uniform = 2, Storage = 3, ReadOnlyStorage = 4 }
internal enum WGPUTextureSampleType : uint { BindingNotUsed = 0, Undefined = 1, Float = 2, UnfilterableFloat = 3, Depth = 4, Sint = 5, Uint = 6 }
internal enum WGPUTextureViewDimension : uint { Undefined = 0, D1 = 1, D2 = 2, D2Array = 3 }
internal enum WGPUPrimitiveTopology : uint { Undefined = 0, PointList = 1, LineList = 2, LineStrip = 3, TriangleList = 4, TriangleStrip = 5 }
internal enum WGPUIndexFormat : uint { Undefined = 0, Uint16 = 1, Uint32 = 2 }
internal enum WGPUFrontFace : uint { Undefined = 0, CCW = 1, CW = 2 }
internal enum WGPUCullMode : uint { Undefined = 0, None = 1, Front = 2, Back = 3 }
internal enum WGPUBlendOperation : uint { Undefined = 0, Add = 1 }
internal enum WGPUBlendFactor : uint { Undefined = 0, Zero = 1, One = 2, SrcAlpha = 5, OneMinusSrcAlpha = 6, Constant = 0x0C, OneMinusConstant = 0x0D }
internal enum WGPULoadOp : uint { Undefined = 0, Load = 1, Clear = 2 }
internal enum WGPUStoreOp : uint { Undefined = 0, Store = 1, Discard = 2 }
internal enum WGPUTextureDimension : uint { Undefined = 0, D1 = 1, D2 = 2, D3 = 3 }
internal enum WGPUTextureAspect : uint { Undefined = 0, All = 1, StencilOnly = 2, DepthOnly = 3 }
internal enum WGPUAddressMode : uint { Undefined = 0, ClampToEdge = 1, Repeat = 2, MirrorRepeat = 3 }
internal enum WGPUFilterMode : uint { Undefined = 0, Nearest = 1, Linear = 2 }
internal enum WGPUMipmapFilterMode : uint { Undefined = 0, Nearest = 1, Linear = 2 }
internal enum WGPUSamplerBindingType : uint { BindingNotUsed = 0, Undefined = 1, Filtering = 2, NonFiltering = 3, Comparison = 4 }
internal enum WGPUOptionalBool : uint { False = 0, True = 1, Undefined = 2 }
internal enum WGPUCompareFunction : uint { Undefined = 0, Never = 1, Less = 2, Equal = 3, LessEqual = 4, Greater = 5, NotEqual = 6, GreaterEqual = 7, Always = 8 }
internal enum WGPUStencilOperation : uint { Undefined = 0, Keep = 1, Zero = 2, Replace = 3, Invert = 4, IncrementClamp = 5, DecrementClamp = 6, IncrementWrap = 7, DecrementWrap = 8 }
internal enum WGPUVertexFormat : uint { Float32x2 = 0x1D }
internal enum WGPUVertexStepMode : uint { Undefined = 0, Vertex = 1, Instance = 2 }

// ---- Flags (uint64_t) ----

[Flags] internal enum WGPUTextureUsage : ulong { None = 0, CopySrc = 1, CopyDst = 2, TextureBinding = 4, StorageBinding = 8, RenderAttachment = 0x10 }
[Flags] internal enum WGPUBufferUsage : ulong { None = 0, MapRead = 1, MapWrite = 2, CopySrc = 4, CopyDst = 8, Index = 0x10, Vertex = 0x20, Uniform = 0x40, Storage = 0x80 }
[Flags] internal enum WGPUShaderStage : ulong { None = 0, Vertex = 1, Fragment = 2, Compute = 4 }
[Flags] internal enum WGPUColorWriteMask : ulong { None = 0, All = 0xF }
[Flags] internal enum WGPUMapMode : ulong { None = 0, Read = 1, Write = 2 }

// ---- Structs ----

internal unsafe struct WGPUStringView
{
    public byte* Data;
    public nuint Length;

    /// <summary>A view of a UTF-8 literal (<c>"..."u8</c>), which lives in the image's read-only data and needs no pinning.</summary>
    public static WGPUStringView Literal(ReadOnlySpan<byte> utf8)
    {
        WGPUStringView view;
        view.Data = (byte*)Unsafe.AsPointer(ref MemoryMarshal.GetReference(utf8));
        view.Length = (nuint)utf8.Length;
        return view;
    }

    public readonly ReadOnlySpan<byte> AsSpan() =>
        Data == null || Length == nuint.MaxValue ? default : new ReadOnlySpan<byte>(Data, (int)Length);
}

internal unsafe struct WGPUChainedStruct
{
    public WGPUChainedStruct* Next;
    public WGPUSType SType;
}

internal struct WGPUFuture { public ulong Id; }

internal unsafe struct WGPUSurfaceDescriptor
{
    public WGPUChainedStruct* NextInChain;
    public WGPUStringView Label;
}

internal unsafe struct WGPURequestAdapterOptions
{
    public WGPUChainedStruct* NextInChain;
    public WGPUFeatureLevel FeatureLevel;
    public WGPUPowerPreference PowerPreference;
    public uint ForceFallbackAdapter;
    public WGPUBackendType BackendType;
    public WGPUSurface CompatibleSurface;
}

internal unsafe struct WGPURequestAdapterCallbackInfo
{
    public WGPUChainedStruct* NextInChain;
    public WGPUCallbackMode Mode;
    public delegate* unmanaged[Cdecl]<WGPURequestAdapterStatus, WGPUAdapter, WGPUCallbackStringView, void*, void*, void> Callback;
    public void* Userdata1;
    public void* Userdata2;
}

internal unsafe struct WGPURequestDeviceCallbackInfo
{
    public WGPUChainedStruct* NextInChain;
    public WGPUCallbackMode Mode;
    public delegate* unmanaged[Cdecl]<WGPURequestDeviceStatus, WGPUDevice, WGPUCallbackStringView, void*, void*, void> Callback;
    public void* Userdata1;
    public void* Userdata2;
}

internal unsafe struct WGPUBufferMapCallbackInfo
{
    public WGPUChainedStruct* NextInChain;
    public WGPUCallbackMode Mode;
    public delegate* unmanaged[Cdecl]<WGPUMapAsyncStatus, WGPUCallbackStringView, void*, void*, void> Callback;
    public void* Userdata1;
    public void* Userdata2;
}

internal unsafe struct WGPUQueueDescriptor
{
    public WGPUChainedStruct* NextInChain;
    public WGPUStringView Label;
}

internal unsafe struct WGPUDeviceLostCallbackInfo
{
    public WGPUChainedStruct* NextInChain;
    public WGPUCallbackMode Mode;
    public delegate* unmanaged[Cdecl]<WGPUDevice*, WGPUDeviceLostReason, WGPUCallbackStringView, void*, void*, void> Callback;
    public void* Userdata1;
    public void* Userdata2;
}

internal unsafe struct WGPUUncapturedErrorCallbackInfo
{
    // Unlike the other callback-info structs, this one has no mode.
    public WGPUChainedStruct* NextInChain;
    public delegate* unmanaged[Cdecl]<WGPUDevice*, WGPUErrorType, WGPUCallbackStringView, void*, void*, void> Callback;
    public void* Userdata1;
    public void* Userdata2;
}

internal unsafe struct WGPUPopErrorScopeCallbackInfo
{
    public WGPUChainedStruct* NextInChain;
    public WGPUCallbackMode Mode;
    public delegate* unmanaged[Cdecl]<WGPUPopErrorScopeStatus, WGPUErrorType, WGPUCallbackStringView, void*, void*, void> Callback;
    public void* Userdata1;
    public void* Userdata2;
}

internal unsafe struct WGPUDeviceDescriptor
{
    public WGPUChainedStruct* NextInChain;
    public WGPUStringView Label;
    public nuint RequiredFeatureCount;
    public void* RequiredFeatures;
    public void* RequiredLimits;
    public WGPUQueueDescriptor DefaultQueue;
    public WGPUDeviceLostCallbackInfo DeviceLostCallbackInfo;
    public WGPUUncapturedErrorCallbackInfo UncapturedErrorCallbackInfo;
}

internal unsafe struct WGPUAdapterInfo
{
    public WGPUChainedStruct* NextInChain;
    public WGPUStringView Vendor;
    public WGPUStringView Architecture;
    public WGPUStringView Device;
    public WGPUStringView Description;
    public WGPUBackendType BackendType;
    public uint AdapterType;
    public uint VendorID;
    public uint DeviceID;
    public uint SubgroupMinSize;
    public uint SubgroupMaxSize;
}

internal unsafe struct WGPUSurfaceCapabilities
{
    public WGPUChainedStruct* NextInChain;
    public WGPUTextureUsage Usages;
    public nuint FormatCount;
    public WGPUTextureFormat* Formats;
    public nuint PresentModeCount;
    public WGPUPresentMode* PresentModes;
    public nuint AlphaModeCount;
    public WGPUCompositeAlphaMode* AlphaModes;
}

internal unsafe struct WGPUSurfaceConfiguration
{
    public WGPUChainedStruct* NextInChain;
    public WGPUDevice Device;
    public WGPUTextureFormat Format;
    public WGPUTextureUsage Usage;
    public uint Width;
    public uint Height;
    public nuint ViewFormatCount;
    public WGPUTextureFormat* ViewFormats;
    public WGPUCompositeAlphaMode AlphaMode;
    public WGPUPresentMode PresentMode;
}

internal unsafe struct WGPUSurfaceTexture
{
    public WGPUChainedStruct* NextInChain;
    public WGPUTexture Texture;
    public WGPUSurfaceGetCurrentTextureStatus Status;
}

internal unsafe struct WGPUShaderModuleDescriptor
{
    public WGPUChainedStruct* NextInChain;
    public WGPUStringView Label;
}

internal unsafe struct WGPUShaderSourceWGSL
{
    public WGPUChainedStruct Chain;
    public WGPUStringView Code;
}

internal unsafe struct WGPUBufferBindingLayout
{
    public WGPUChainedStruct* NextInChain;
    public WGPUBufferBindingType Type;
    public uint HasDynamicOffset;
    public ulong MinBindingSize;
}

internal unsafe struct WGPUSamplerBindingLayout
{
    public WGPUChainedStruct* NextInChain;
    public WGPUSamplerBindingType Type;
}

internal unsafe struct WGPUTextureBindingLayout
{
    public WGPUChainedStruct* NextInChain;
    public WGPUTextureSampleType SampleType;
    public WGPUTextureViewDimension ViewDimension;
    public uint Multisampled;
}

internal unsafe struct WGPUStorageTextureBindingLayout
{
    public WGPUChainedStruct* NextInChain;
    public uint Access;
    public uint Format;
    public uint ViewDimension;
}

internal unsafe struct WGPUBindGroupLayoutEntry
{
    public WGPUChainedStruct* NextInChain;
    public uint Binding;
    public WGPUShaderStage Visibility;
    public uint BindingArraySize;
    public WGPUBufferBindingLayout Buffer;
    public WGPUSamplerBindingLayout Sampler;
    public WGPUTextureBindingLayout Texture;
    public WGPUStorageTextureBindingLayout StorageTexture;
}

internal unsafe struct WGPUBindGroupLayoutDescriptor
{
    public WGPUChainedStruct* NextInChain;
    public WGPUStringView Label;
    public nuint EntryCount;
    public WGPUBindGroupLayoutEntry* Entries;
}

internal unsafe struct WGPUPipelineLayoutDescriptor
{
    public WGPUChainedStruct* NextInChain;
    public WGPUStringView Label;
    public nuint BindGroupLayoutCount;
    public WGPUBindGroupLayout* BindGroupLayouts;
    public uint ImmediateSize;
}

internal unsafe struct WGPUVertexAttribute
{
    public WGPUChainedStruct* NextInChain;
    public WGPUVertexFormat Format;
    public ulong Offset;
    public uint ShaderLocation;
}

internal unsafe struct WGPUVertexBufferLayout
{
    public WGPUChainedStruct* NextInChain;
    public WGPUVertexStepMode StepMode;
    public ulong ArrayStride;
    public nuint AttributeCount;
    public WGPUVertexAttribute* Attributes;
}

internal unsafe struct WGPUVertexState
{
    public WGPUChainedStruct* NextInChain;
    public WGPUShaderModule Module;
    public WGPUStringView EntryPoint;
    public nuint ConstantCount;
    public void* Constants;
    public nuint BufferCount;
    public void* Buffers;
}

internal unsafe struct WGPUPrimitiveState
{
    public WGPUChainedStruct* NextInChain;
    public WGPUPrimitiveTopology Topology;
    public WGPUIndexFormat StripIndexFormat;
    public WGPUFrontFace FrontFace;
    public WGPUCullMode CullMode;
    public uint UnclippedDepth;
}

internal unsafe struct WGPUMultisampleState
{
    public WGPUChainedStruct* NextInChain;
    public uint Count;
    public uint Mask;
    public uint AlphaToCoverageEnabled;
}

internal struct WGPUStencilFaceState
{
    public WGPUCompareFunction Compare;
    public WGPUStencilOperation FailOp;
    public WGPUStencilOperation DepthFailOp;
    public WGPUStencilOperation PassOp;
}

internal unsafe struct WGPUDepthStencilState
{
    public WGPUChainedStruct* NextInChain;
    public WGPUTextureFormat Format;
    public WGPUOptionalBool DepthWriteEnabled;
    public WGPUCompareFunction DepthCompare;
    public WGPUStencilFaceState StencilFront;
    public WGPUStencilFaceState StencilBack;
    public uint StencilReadMask;
    public uint StencilWriteMask;
    public int DepthBias;
    public float DepthBiasSlopeScale;
    public float DepthBiasClamp;
}

internal struct WGPUBlendComponent
{
    public WGPUBlendOperation Operation;
    public WGPUBlendFactor SrcFactor;
    public WGPUBlendFactor DstFactor;
}

internal struct WGPUBlendState
{
    public WGPUBlendComponent Color;
    public WGPUBlendComponent Alpha;
}

internal unsafe struct WGPUColorTargetState
{
    public WGPUChainedStruct* NextInChain;
    public WGPUTextureFormat Format;
    public WGPUBlendState* Blend;
    public WGPUColorWriteMask WriteMask;
}

internal unsafe struct WGPUFragmentState
{
    public WGPUChainedStruct* NextInChain;
    public WGPUShaderModule Module;
    public WGPUStringView EntryPoint;
    public nuint ConstantCount;
    public void* Constants;
    public nuint TargetCount;
    public WGPUColorTargetState* Targets;
}

internal unsafe struct WGPURenderPipelineDescriptor
{
    public WGPUChainedStruct* NextInChain;
    public WGPUStringView Label;
    public WGPUPipelineLayout Layout;
    public WGPUVertexState Vertex;
    public WGPUPrimitiveState Primitive;
    public void* DepthStencil;
    public WGPUMultisampleState Multisample;
    public WGPUFragmentState* Fragment;
}

internal unsafe struct WGPUBufferDescriptor
{
    public WGPUChainedStruct* NextInChain;
    public WGPUStringView Label;
    public WGPUBufferUsage Usage;
    public ulong Size;
    public uint MappedAtCreation;
}

internal unsafe struct WGPUBindGroupEntry
{
    public WGPUChainedStruct* NextInChain;
    public uint Binding;
    public WGPUBuffer Buffer;
    public ulong Offset;
    public ulong Size;
    public nint Sampler;
    public WGPUTextureView TextureView;
}

internal unsafe struct WGPUBindGroupDescriptor
{
    public WGPUChainedStruct* NextInChain;
    public WGPUStringView Label;
    public WGPUBindGroupLayout Layout;
    public nuint EntryCount;
    public WGPUBindGroupEntry* Entries;
}

internal struct WGPUColor
{
    public double R, G, B, A;
}

internal unsafe struct WGPURenderPassColorAttachment
{
    public WGPUChainedStruct* NextInChain;
    public WGPUTextureView View;
    public uint DepthSlice;
    public WGPUTextureView ResolveTarget;
    public WGPULoadOp LoadOp;
    public WGPUStoreOp StoreOp;
    public WGPUColor ClearValue;
}

internal unsafe struct WGPURenderPassDepthStencilAttachment
{
    public WGPUChainedStruct* NextInChain;
    public WGPUTextureView View;
    public WGPULoadOp DepthLoadOp;
    public WGPUStoreOp DepthStoreOp;
    public float DepthClearValue;
    public uint DepthReadOnly;
    public WGPULoadOp StencilLoadOp;
    public WGPUStoreOp StencilStoreOp;
    public uint StencilClearValue;
    public uint StencilReadOnly;
}

internal unsafe struct WGPURenderPassDescriptor
{
    public WGPUChainedStruct* NextInChain;
    public WGPUStringView Label;
    public nuint ColorAttachmentCount;
    public WGPURenderPassColorAttachment* ColorAttachments;
    public void* DepthStencilAttachment;
    public nint OcclusionQuerySet;
    public void* TimestampWrites;
}

internal struct WGPUExtent3D
{
    public uint Width, Height, DepthOrArrayLayers;
}

internal struct WGPUOrigin3D
{
    public uint X, Y, Z;
}

internal unsafe struct WGPUSamplerDescriptor
{
    public WGPUChainedStruct* NextInChain;
    public WGPUStringView Label;
    public WGPUAddressMode AddressModeU;
    public WGPUAddressMode AddressModeV;
    public WGPUAddressMode AddressModeW;
    public WGPUFilterMode MagFilter;
    public WGPUFilterMode MinFilter;
    public WGPUMipmapFilterMode MipmapFilter;
    public float LodMinClamp;
    public float LodMaxClamp;
    public uint Compare;
    public ushort MaxAnisotropy;
}

internal unsafe struct WGPUTextureViewDescriptor
{
    public WGPUChainedStruct* NextInChain;
    public WGPUStringView Label;
    public WGPUTextureFormat Format;
    public WGPUTextureViewDimension Dimension;
    public uint BaseMipLevel;
    public uint MipLevelCount;
    public uint BaseArrayLayer;
    public uint ArrayLayerCount;
    public WGPUTextureAspect Aspect;
    public WGPUTextureUsage Usage;
}

internal unsafe struct WGPUTextureDescriptor
{
    public WGPUChainedStruct* NextInChain;
    public WGPUStringView Label;
    public WGPUTextureUsage Usage;
    public WGPUTextureDimension Dimension;
    public WGPUExtent3D Size;
    public WGPUTextureFormat Format;
    public uint MipLevelCount;
    public uint SampleCount;
    public nuint ViewFormatCount;
    public WGPUTextureFormat* ViewFormats;
}

internal struct WGPUTexelCopyTextureInfo
{
    public WGPUTexture Texture;
    public uint MipLevel;
    public WGPUOrigin3D Origin;
    public WGPUTextureAspect Aspect;
}

internal struct WGPUTexelCopyBufferLayout
{
    public ulong Offset;
    public uint BytesPerRow;
    public uint RowsPerImage;
}

internal struct WGPUTexelCopyBufferInfo
{
    public WGPUTexelCopyBufferLayout Layout;
    public WGPUBuffer Buffer;
}

// ---- Functions ----

internal static unsafe partial class WebGpuApi
{
    private const string Lib = WebGpuLibrary.Name;

    /// <summary>WGPU_DEPTH_SLICE_UNDEFINED.</summary>
    public const uint DepthSliceUndefined = uint.MaxValue;

    /// <summary>WGPU_WHOLE_SIZE.</summary>
    public const ulong WholeSize = ulong.MaxValue;

    [DllImport(Lib)] public static extern WGPUInstance wgpuCreateInstance(void* descriptor);
    [DllImport(Lib)] public static extern WGPUSurface wgpuInstanceCreateSurface(WGPUInstance instance, WGPUSurfaceDescriptor* descriptor);
    [DllImport(Lib)] public static extern WGPUFuture wgpuInstanceRequestAdapter(WGPUInstance instance, WGPURequestAdapterOptions* options, WGPURequestAdapterCallbackInfo callbackInfo);
    [DllImport(Lib)] public static extern WGPUStatus wgpuAdapterGetInfo(WGPUAdapter adapter, WGPUAdapterInfo* info);
    [DllImport(Lib)] public static extern void wgpuAdapterInfoFreeMembers(WGPUAdapterInfo adapterInfo);
    [DllImport(Lib)] public static extern WGPUFuture wgpuAdapterRequestDevice(WGPUAdapter adapter, WGPUDeviceDescriptor* descriptor, WGPURequestDeviceCallbackInfo callbackInfo);
    [DllImport(Lib)] public static extern WGPUQueue wgpuDeviceGetQueue(WGPUDevice device);
    [DllImport(Lib)] public static extern void wgpuDeviceDestroy(WGPUDevice device);
    [DllImport(Lib)] public static extern void wgpuDevicePushErrorScope(WGPUDevice device, WGPUErrorFilter filter);
    [DllImport(Lib)] public static extern WGPUFuture wgpuDevicePopErrorScope(WGPUDevice device, WGPUPopErrorScopeCallbackInfo callbackInfo);

    [DllImport(Lib)] public static extern WGPUStatus wgpuSurfaceGetCapabilities(WGPUSurface surface, WGPUAdapter adapter, WGPUSurfaceCapabilities* capabilities);
    [DllImport(Lib)] public static extern void wgpuSurfaceCapabilitiesFreeMembers(WGPUSurfaceCapabilities surfaceCapabilities);
    [DllImport(Lib)] public static extern void wgpuSurfaceConfigure(WGPUSurface surface, WGPUSurfaceConfiguration* config);
    [DllImport(Lib)] public static extern void wgpuSurfaceUnconfigure(WGPUSurface surface);
    [DllImport(Lib)] public static extern void wgpuSurfaceGetCurrentTexture(WGPUSurface surface, WGPUSurfaceTexture* surfaceTexture);

    [DllImport(Lib)] public static extern WGPUShaderModule wgpuDeviceCreateShaderModule(WGPUDevice device, WGPUShaderModuleDescriptor* descriptor);
    [DllImport(Lib)] public static extern WGPUBindGroupLayout wgpuDeviceCreateBindGroupLayout(WGPUDevice device, WGPUBindGroupLayoutDescriptor* descriptor);
    [DllImport(Lib)] public static extern WGPUPipelineLayout wgpuDeviceCreatePipelineLayout(WGPUDevice device, WGPUPipelineLayoutDescriptor* descriptor);
    [DllImport(Lib)] public static extern WGPURenderPipeline wgpuDeviceCreateRenderPipeline(WGPUDevice device, WGPURenderPipelineDescriptor* descriptor);
    [DllImport(Lib)] public static extern WGPUBuffer wgpuDeviceCreateBuffer(WGPUDevice device, WGPUBufferDescriptor* descriptor);
    [DllImport(Lib)] public static extern WGPUBindGroup wgpuDeviceCreateBindGroup(WGPUDevice device, WGPUBindGroupDescriptor* descriptor);
    [DllImport(Lib)] public static extern WGPUTexture wgpuDeviceCreateTexture(WGPUDevice device, WGPUTextureDescriptor* descriptor);
    [DllImport(Lib)] public static extern WGPUTextureView wgpuTextureCreateView(WGPUTexture texture, void* descriptor);
    [DllImport(Lib)] public static extern WGPUSampler wgpuDeviceCreateSampler(WGPUDevice device, WGPUSamplerDescriptor* descriptor);
    [DllImport(Lib)] public static extern void wgpuSamplerRelease(WGPUSampler sampler);
    [DllImport(Lib)] public static extern WGPUCommandEncoder wgpuDeviceCreateCommandEncoder(WGPUDevice device, void* descriptor);

    [DllImport(Lib)] public static extern void wgpuQueueWriteBuffer(WGPUQueue queue, WGPUBuffer buffer, ulong bufferOffset, void* data, nuint size);
    [DllImport(Lib)] public static extern void wgpuQueueWriteTexture(WGPUQueue queue, WGPUTexelCopyTextureInfo* destination, void* data, nuint dataSize, WGPUTexelCopyBufferLayout* dataLayout, WGPUExtent3D* writeSize);
    [DllImport(Lib)] public static extern void wgpuQueueSubmit(WGPUQueue queue, nuint commandCount, WGPUCommandBuffer* commands);

    [DllImport(Lib)] public static extern WGPURenderPassEncoder wgpuCommandEncoderBeginRenderPass(WGPUCommandEncoder commandEncoder, WGPURenderPassDescriptor* descriptor);
    [DllImport(Lib)] public static extern void wgpuCommandEncoderCopyTextureToBuffer(WGPUCommandEncoder commandEncoder, WGPUTexelCopyTextureInfo* source, WGPUTexelCopyBufferInfo* destination, WGPUExtent3D* copySize);
    [DllImport(Lib)] public static extern WGPUCommandBuffer wgpuCommandEncoderFinish(WGPUCommandEncoder commandEncoder, void* descriptor);
    [DllImport(Lib)] public static extern void wgpuRenderPassEncoderSetPipeline(WGPURenderPassEncoder renderPassEncoder, WGPURenderPipeline pipeline);
    [DllImport(Lib)] public static extern void wgpuRenderPassEncoderSetBindGroup(WGPURenderPassEncoder renderPassEncoder, uint groupIndex, WGPUBindGroup group, nuint dynamicOffsetCount, uint* dynamicOffsets);
    [DllImport(Lib)] public static extern void wgpuRenderPassEncoderSetViewport(WGPURenderPassEncoder renderPassEncoder, float x, float y, float width, float height, float minDepth, float maxDepth);
    [DllImport(Lib)] public static extern void wgpuRenderPassEncoderSetScissorRect(WGPURenderPassEncoder renderPassEncoder, uint x, uint y, uint width, uint height);
    [DllImport(Lib)] public static extern void wgpuRenderPassEncoderSetBlendConstant(WGPURenderPassEncoder renderPassEncoder, WGPUColor* color);
    [DllImport(Lib)] public static extern void wgpuRenderPassEncoderSetVertexBuffer(WGPURenderPassEncoder renderPassEncoder, uint slot, WGPUBuffer buffer, ulong offset, ulong size);
    [DllImport(Lib)] public static extern void wgpuRenderPassEncoderDraw(WGPURenderPassEncoder renderPassEncoder, uint vertexCount, uint instanceCount, uint firstVertex, uint firstInstance);
    [DllImport(Lib)] public static extern void wgpuRenderPassEncoderEnd(WGPURenderPassEncoder renderPassEncoder);

    [DllImport(Lib)] public static extern WGPUFuture wgpuBufferMapAsync(WGPUBuffer buffer, WGPUMapMode mode, nuint offset, nuint size, WGPUBufferMapCallbackInfo callbackInfo);
    [DllImport(Lib)] public static extern void* wgpuBufferGetConstMappedRange(WGPUBuffer buffer, nuint offset, nuint size);
    [DllImport(Lib)] public static extern void wgpuBufferUnmap(WGPUBuffer buffer);

    [DllImport(Lib)] public static extern void wgpuInstanceRelease(WGPUInstance instance);
    [DllImport(Lib)] public static extern void wgpuAdapterRelease(WGPUAdapter adapter);
    [DllImport(Lib)] public static extern void wgpuDeviceRelease(WGPUDevice device);
    [DllImport(Lib)] public static extern void wgpuQueueRelease(WGPUQueue queue);
    [DllImport(Lib)] public static extern void wgpuSurfaceRelease(WGPUSurface surface);
    [DllImport(Lib)] public static extern void wgpuTextureDestroy(WGPUTexture texture);
    [DllImport(Lib)] public static extern void wgpuTextureRelease(WGPUTexture texture);
    [DllImport(Lib)] public static extern void wgpuTextureViewRelease(WGPUTextureView textureView);
    [DllImport(Lib)] public static extern void wgpuShaderModuleRelease(WGPUShaderModule shaderModule);
    [DllImport(Lib)] public static extern void wgpuBindGroupLayoutRelease(WGPUBindGroupLayout bindGroupLayout);
    [DllImport(Lib)] public static extern void wgpuPipelineLayoutRelease(WGPUPipelineLayout pipelineLayout);
    [DllImport(Lib)] public static extern void wgpuRenderPipelineRelease(WGPURenderPipeline renderPipeline);
    [DllImport(Lib)] public static extern void wgpuBufferDestroy(WGPUBuffer buffer);
    [DllImport(Lib)] public static extern void wgpuBufferRelease(WGPUBuffer buffer);
    [DllImport(Lib)] public static extern void wgpuBindGroupRelease(WGPUBindGroup bindGroup);
    [DllImport(Lib)] public static extern void wgpuCommandEncoderRelease(WGPUCommandEncoder commandEncoder);
    [DllImport(Lib)] public static extern void wgpuRenderPassEncoderRelease(WGPURenderPassEncoder renderPassEncoder);
    [DllImport(Lib)] public static extern void wgpuCommandBufferRelease(WGPUCommandBuffer commandBuffer);
}
