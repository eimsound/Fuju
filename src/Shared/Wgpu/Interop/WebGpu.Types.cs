using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

#pragma warning disable CS0649 // Handle fields are written by native code only.

namespace Fuju.Wgpu.Interop;

// Hand-written declarations of exactly the parts of webgpu.h and wgpu.h (wgpu-native v29.0.1.1, the headers in
// native/include/wgpu/) that the renderer uses. Names are the C names without their WGPU prefix being dropped, so
// that each declaration can be compared with the header at a glance; tests/Fuju.Linux.Tests/Interop checks every
// size, offset and constant against the C compiler's view of the headers.
//
// ABI facts worth remembering (from the headers):
//   - WGPUFlags (usages, stages, write masks, map modes, instance backends and flags) is uint64_t; WGPUBool is uint32_t.
//   - Strings are WGPUStringView { data, length }; length SIZE_MAX means "NUL-terminated", { NULL, SIZE_MAX } "none".
//   - Asynchronous entry points take a *CallbackInfo struct by value and return WGPUFuture { uint64_t id }; callbacks
//     receive two user data pointers.
//   - Enum value 0 is "Undefined" or "BindingNotUsed" almost everywhere, so a zeroed struct means "not set".

// ---- Handles ----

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

// ---- Enums (uint32_t) ----

internal enum WGPUSType : uint
{
    ShaderSourceWGSL = 0x00000002,
    SurfaceSourceXlibWindow = 0x00000006,
    SurfaceSourceWaylandSurface = 0x00000007,
    SurfaceSourceAndroidNativeWindow = 0x00000008,
    SurfaceSourceXCBWindow = 0x00000009,

    /// <summary>wgpu.h: <c>WGPUSType_InstanceExtras</c>.</summary>
    InstanceExtras = 0x00030004,
}

internal enum WGPUBackendType : uint { Undefined = 0, Null = 1, WebGPU = 2, D3D11 = 3, D3D12 = 4, Metal = 5, Vulkan = 6, OpenGL = 7, OpenGLES = 8 }

internal enum WGPUAdapterType : uint { DiscreteGPU = 1, IntegratedGPU = 2, CPU = 3, Unknown = 4 }

internal enum WGPUFeatureLevel : uint { Undefined = 0, Compatibility = 1, Core = 2 }

internal enum WGPUPowerPreference : uint { Undefined = 0, LowPower = 1, HighPerformance = 2 }

internal enum WGPUCallbackMode : uint { WaitAnyOnly = 1, AllowProcessEvents = 2, AllowSpontaneous = 3 }

internal enum WGPURequestAdapterStatus : uint { Success = 1, CallbackCancelled = 2, Unavailable = 3, Error = 4 }

internal enum WGPURequestDeviceStatus : uint { Success = 1, CallbackCancelled = 2, Error = 3 }

internal enum WGPUStatus : uint { Success = 1, Error = 2 }

internal enum WGPUErrorFilter : uint { Validation = 1, OutOfMemory = 2, Internal = 3 }

internal enum WGPUPopErrorScopeStatus : uint { Success = 1, CallbackCancelled = 2, Error = 3 }

internal enum WGPUErrorType : uint { NoError = 1, Validation = 2, OutOfMemory = 3, Internal = 4, Unknown = 5 }

internal enum WGPUDeviceLostReason : uint { Unknown = 1, Destroyed = 2, CallbackCancelled = 3, FailedCreation = 4 }

internal enum WGPUMapAsyncStatus : uint { Success = 1, CallbackCancelled = 2, Error = 3, Aborted = 4 }

internal enum WGPUBufferBindingType : uint { BindingNotUsed = 0, Undefined = 1, Uniform = 2, Storage = 3, ReadOnlyStorage = 4 }

internal enum WGPUTextureSampleType : uint { BindingNotUsed = 0, Undefined = 1, Float = 2, UnfilterableFloat = 3, Depth = 4, Sint = 5, Uint = 6 }

internal enum WGPUTextureViewDimension : uint { Undefined = 0, D1 = 1, D2 = 2, D2Array = 3, Cube = 4, CubeArray = 5, D3 = 6 }

internal enum WGPUTextureDimension : uint { Undefined = 0, D1 = 1, D2 = 2, D3 = 3 }

internal enum WGPUSamplerBindingType : uint { BindingNotUsed = 0, Undefined = 1, Filtering = 2, NonFiltering = 3, Comparison = 4 }

internal enum WGPUAddressMode : uint { Undefined = 0, ClampToEdge = 1, Repeat = 2, MirrorRepeat = 3 }

internal enum WGPUFilterMode : uint { Undefined = 0, Nearest = 1, Linear = 2 }

internal enum WGPUMipmapFilterMode : uint { Undefined = 0, Nearest = 1, Linear = 2 }

internal enum WGPUCompareFunction : uint { Undefined = 0, NotEqual = 6, Always = 8 }

internal enum WGPUStencilOperation : uint { Undefined = 0, Keep = 1, Zero = 2, Invert = 4, IncrementWrap = 7, DecrementWrap = 8 }

internal enum WGPUOptionalBool : uint { False = 0, True = 1, Undefined = 2 }

internal enum WGPUVertexFormat : uint { Float32x2 = 0x1D }

internal enum WGPUVertexStepMode : uint { Undefined = 0, Vertex = 1 }

internal enum WGPUTextureAspect : uint { Undefined = 0, All = 1, StencilOnly = 2, DepthOnly = 3 }

internal enum WGPUTextureFormat : uint
{
    Undefined = 0x00,
    R8Unorm = 0x01,
    RG8Unorm = 0x0A,
    RGBA8Unorm = 0x16,
    RGBA8UnormSrgb = 0x17,
    BGRA8Unorm = 0x1B,
    BGRA8UnormSrgb = 0x1C,
    RGBA32Uint = 0x2A,
    Stencil8 = 0x2C,
}

internal enum WGPUPrimitiveTopology : uint { Undefined = 0, PointList = 1, LineList = 2, LineStrip = 3, TriangleList = 4, TriangleStrip = 5 }

internal enum WGPUIndexFormat : uint { Undefined = 0, Uint16 = 1, Uint32 = 2 }

internal enum WGPUFrontFace : uint { Undefined = 0, CCW = 1, CW = 2 }

internal enum WGPUCullMode : uint { Undefined = 0, None = 1, Front = 2, Back = 3 }

internal enum WGPUBlendOperation : uint { Undefined = 0, Add = 1 }

internal enum WGPUBlendFactor : uint { Undefined = 0, Zero = 1, One = 2, OneMinusSrcAlpha = 6, Constant = 0xC, OneMinusConstant = 0xD }

internal enum WGPULoadOp : uint { Undefined = 0, Load = 1, Clear = 2 }

internal enum WGPUStoreOp : uint { Undefined = 0, Store = 1, Discard = 2 }

internal enum WGPUCompositeAlphaMode : uint { Auto = 0, Opaque = 1, Premultiplied = 2, Unpremultiplied = 3, Inherit = 4 }

internal enum WGPUPresentMode : uint { Undefined = 0, Fifo = 1, FifoRelaxed = 2, Immediate = 3, Mailbox = 4 }

internal enum WGPUSurfaceGetCurrentTextureStatus : uint { SuccessOptimal = 1, SuccessSuboptimal = 2, Timeout = 3, Outdated = 4, Lost = 5, Error = 6 }

/// <summary>wgpu.h.</summary>
internal enum WGPULogLevel : uint { Off = 0, Error = 1, Warn = 2, Info = 3, Debug = 4, Trace = 5 }

/// <summary>wgpu.h.</summary>
internal enum WGPUNativeDisplayHandleType : uint { None = 0, Xlib = 1, Xcb = 2, Wayland = 3 }

// ---- Flags (uint64_t) ----

[Flags] internal enum WGPUBufferUsage : ulong { None = 0, MapRead = 0x1, MapWrite = 0x2, CopySrc = 0x4, CopyDst = 0x8, Index = 0x10, Vertex = 0x20, Uniform = 0x40, Storage = 0x80 }

[Flags] internal enum WGPUTextureUsage : ulong { None = 0, CopySrc = 0x1, CopyDst = 0x2, TextureBinding = 0x4, StorageBinding = 0x8, RenderAttachment = 0x10 }

[Flags] internal enum WGPUShaderStage : ulong { None = 0, Vertex = 0x1, Fragment = 0x2, Compute = 0x4 }

[Flags] internal enum WGPUColorWriteMask : ulong { None = 0, All = 0xF }

[Flags] internal enum WGPUMapMode : ulong { None = 0, Read = 0x1, Write = 0x2 }

/// <summary>wgpu.h: which backends an instance enables; zero is all that are compiled in.</summary>
[Flags] internal enum WGPUInstanceBackend : ulong { All = 0, Vulkan = 1 << 0, GL = 1 << 1 }

/// <summary>wgpu.h.</summary>
[Flags] internal enum WGPUInstanceFlag : ulong { Empty = 0, Debug = 1 << 0, Validation = 1 << 1, DiscardHalLabels = 1 << 2 }

// ---- Structs ----

internal unsafe struct WGPUStringView
{
    public byte* Data;
    public nuint Length;

    /// <summary>"No string": <c>{ NULL, WGPU_STRLEN }</c>.</summary>
    public static WGPUStringView None => new() { Data = null, Length = nuint.MaxValue };

    /// <summary>
    /// A view of a UTF-8 literal (<c>"..."u8</c>), which lives in the executable's read-only data, so the address
    /// stays valid without pinning.
    /// </summary>
    public static WGPUStringView Literal(ReadOnlySpan<byte> utf8) => new()
    {
        Data = (byte*)Unsafe.AsPointer(ref MemoryMarshal.GetReference(utf8)),
        Length = (nuint)utf8.Length,
    };

    /// <summary>The text, or the empty string for a null view.</summary>
    public readonly string ToManaged()
    {
        if (Data == null)
            return "";
        int length = Length == nuint.MaxValue ? MemoryMarshal.CreateReadOnlySpanFromNullTerminated(Data).Length : (int)Length;
        return System.Text.Encoding.UTF8.GetString(Data, length);
    }
}

internal unsafe struct WGPUChainedStruct
{
    public WGPUChainedStruct* Next;
    public WGPUSType SType;
}

internal struct WGPUFuture
{
    public ulong Id;
}

internal unsafe struct WGPUInstanceDescriptor
{
    public WGPUChainedStruct* NextInChain;
    public nuint RequiredFeatureCount;
    public void* RequiredFeatures;
    public void* RequiredLimits;
}

/// <summary>wgpu.h: <c>WGPUNativeDisplayHandle</c>, with the union's largest member (Xlib/XCB: a pointer and an int).</summary>
internal unsafe struct WGPUNativeDisplayHandle
{
    public WGPUNativeDisplayHandleType Type;
    /// <summary><c>data.xlib.display</c>, <c>data.xcb.connection</c> or <c>data.wayland.display</c>.</summary>
    public void* Display;
    /// <summary><c>data.xlib.screen</c> or <c>data.xcb.screen</c>.</summary>
    public int Screen;
}

/// <summary>wgpu.h.</summary>
internal unsafe struct WGPUInstanceExtras
{
    public WGPUChainedStruct Chain;
    public WGPUInstanceBackend Backends;
    public WGPUInstanceFlag Flags;
    public uint Dx12ShaderCompiler;
    public uint Gles3MinorVersion;
    public uint GlFenceBehaviour;
    public WGPUStringView DxcPath;
    public uint DxcMaxShaderModel;
    public uint Dx12PresentationSystem;
    public byte* BudgetForDeviceCreation;
    public byte* BudgetForDeviceLoss;
    public WGPUNativeDisplayHandle DisplayHandle;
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
    public delegate* unmanaged<WGPURequestAdapterStatus, WGPUAdapter, WGPUStringView, void*, void*, void> Callback;
    public void* Userdata1;
    public void* Userdata2;
}

internal unsafe struct WGPURequestDeviceCallbackInfo
{
    public WGPUChainedStruct* NextInChain;
    public WGPUCallbackMode Mode;
    public delegate* unmanaged<WGPURequestDeviceStatus, WGPUDevice, WGPUStringView, void*, void*, void> Callback;
    public void* Userdata1;
    public void* Userdata2;
}

internal unsafe struct WGPUPopErrorScopeCallbackInfo
{
    public WGPUChainedStruct* NextInChain;
    public WGPUCallbackMode Mode;
    public delegate* unmanaged<WGPUPopErrorScopeStatus, WGPUErrorType, WGPUStringView, void*, void*, void> Callback;
    public void* Userdata1;
    public void* Userdata2;
}

internal unsafe struct WGPUAdapterInfo
{
    public WGPUChainedStruct* NextInChain;
    public WGPUStringView Vendor;
    public WGPUStringView Architecture;
    public WGPUStringView Device;
    public WGPUStringView Description;
    public WGPUBackendType BackendType;
    public WGPUAdapterType AdapterType;
    public uint VendorID;
    public uint DeviceID;
    public uint SubgroupMinSize;
    public uint SubgroupMaxSize;
}

internal unsafe struct WGPULimits
{
    public WGPUChainedStruct* NextInChain;
    public uint MaxTextureDimension1D;
    public uint MaxTextureDimension2D;
    public uint MaxTextureDimension3D;
    public uint MaxTextureArrayLayers;
    public uint MaxBindGroups;
    public uint MaxBindGroupsPlusVertexBuffers;
    public uint MaxBindingsPerBindGroup;
    public uint MaxDynamicUniformBuffersPerPipelineLayout;
    public uint MaxDynamicStorageBuffersPerPipelineLayout;
    public uint MaxSampledTexturesPerShaderStage;
    public uint MaxSamplersPerShaderStage;
    public uint MaxStorageBuffersPerShaderStage;
    public uint MaxStorageTexturesPerShaderStage;
    public uint MaxUniformBuffersPerShaderStage;
    public ulong MaxUniformBufferBindingSize;
    public ulong MaxStorageBufferBindingSize;
    public uint MinUniformBufferOffsetAlignment;
    public uint MinStorageBufferOffsetAlignment;
    public uint MaxVertexBuffers;
    public ulong MaxBufferSize;
    public uint MaxVertexAttributes;
    public uint MaxVertexBufferArrayStride;
    public uint MaxInterStageShaderVariables;
    public uint MaxColorAttachments;
    public uint MaxColorAttachmentBytesPerSample;
    public uint MaxComputeWorkgroupStorageSize;
    public uint MaxComputeInvocationsPerWorkgroup;
    public uint MaxComputeWorkgroupSizeX;
    public uint MaxComputeWorkgroupSizeY;
    public uint MaxComputeWorkgroupSizeZ;
    public uint MaxComputeWorkgroupsPerDimension;
    public uint MaxImmediateSize;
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
    public delegate* unmanaged<WGPUDevice*, WGPUDeviceLostReason, WGPUStringView, void*, void*, void> Callback;
    public void* Userdata1;
    public void* Userdata2;
}

internal unsafe struct WGPUUncapturedErrorCallbackInfo
{
    public WGPUChainedStruct* NextInChain;
    public delegate* unmanaged<WGPUDevice*, WGPUErrorType, WGPUStringView, void*, void*, void> Callback;
    public void* Userdata1;
    public void* Userdata2;
}

internal unsafe struct WGPUDeviceDescriptor
{
    public WGPUChainedStruct* NextInChain;
    public WGPUStringView Label;
    public nuint RequiredFeatureCount;
    public void* RequiredFeatures;
    public WGPULimits* RequiredLimits;
    public WGPUQueueDescriptor DefaultQueue;
    public WGPUDeviceLostCallbackInfo DeviceLostCallbackInfo;
    public WGPUUncapturedErrorCallbackInfo UncapturedErrorCallbackInfo;
}

internal unsafe struct WGPUBufferDescriptor
{
    public WGPUChainedStruct* NextInChain;
    public WGPUStringView Label;
    public WGPUBufferUsage Usage;
    public ulong Size;
    public uint MappedAtCreation;
}

internal struct WGPUExtent3D
{
    public uint Width;
    public uint Height;
    public uint DepthOrArrayLayers;
}

internal struct WGPUOrigin3D
{
    public uint X;
    public uint Y;
    public uint Z;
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
    public WGPUCompareFunction Compare;
    public ushort MaxAnisotropy;
}

internal unsafe struct WGPUShaderModuleDescriptor
{
    public WGPUChainedStruct* NextInChain;
    public WGPUStringView Label;
}

internal struct WGPUShaderSourceWGSL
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
    public WGPUTextureFormat Format;
    public WGPUTextureViewDimension ViewDimension;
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

internal unsafe struct WGPUBindGroupEntry
{
    public WGPUChainedStruct* NextInChain;
    public uint Binding;
    public WGPUBuffer Buffer;
    public ulong Offset;
    public ulong Size;
    public WGPUSampler Sampler;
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
    public WGPUVertexBufferLayout* Buffers;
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

internal unsafe struct WGPURenderPipelineDescriptor
{
    public WGPUChainedStruct* NextInChain;
    public WGPUStringView Label;
    public WGPUPipelineLayout Layout;
    public WGPUVertexState Vertex;
    public WGPUPrimitiveState Primitive;
    public WGPUDepthStencilState* DepthStencil;
    public WGPUMultisampleState Multisample;
    public WGPUFragmentState* Fragment;
}

internal struct WGPUColor
{
    public double R;
    public double G;
    public double B;
    public double A;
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
    public WGPURenderPassDepthStencilAttachment* DepthStencilAttachment;
    public nint OcclusionQuerySet;
    public void* TimestampWrites;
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

internal unsafe struct WGPUBufferMapCallbackInfo
{
    public WGPUChainedStruct* NextInChain;
    public WGPUCallbackMode Mode;
    public delegate* unmanaged<WGPUMapAsyncStatus, WGPUStringView, void*, void*, void> Callback;
    public void* Userdata1;
    public void* Userdata2;
}

internal unsafe struct WGPUSurfaceDescriptor
{
    public WGPUChainedStruct* NextInChain;
    public WGPUStringView Label;
}

internal unsafe struct WGPUSurfaceSourceWaylandSurface
{
    public WGPUChainedStruct Chain;
    public void* Display;
    public void* Surface;
}

internal unsafe struct WGPUSurfaceSourceXlibWindow
{
    public WGPUChainedStruct Chain;
    public void* Display;
    public ulong Window;
}

internal unsafe struct WGPUSurfaceSourceXCBWindow
{
    public WGPUChainedStruct Chain;
    public void* Connection;
    public uint Window;
}

internal unsafe struct WGPUSurfaceSourceAndroidNativeWindow
{
    public WGPUChainedStruct Chain;
    public void* Window;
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

internal unsafe struct WGPUSurfaceTexture
{
    public WGPUChainedStruct* NextInChain;
    public WGPUTexture Texture;
    public WGPUSurfaceGetCurrentTextureStatus Status;
}
