using System.Runtime.InteropServices;

namespace Fuju.Wgpu.Interop;

/// <summary>
/// The functions of webgpu.h and wgpu.h the renderer calls, bound directly to Fuju's native library (see
/// <c>native/build/Fuju.Native.targets</c>); the module name is the same on every platform that uses wgpu.
/// </summary>
internal static unsafe partial class WebGpu
{
    /// <summary>The native library's module name; each platform's build targets list it for direct binding.</summary>
    public const string Library = "fuju_native";

    /// <summary>The wgpu-native release these bindings were written for: v29.0.1.1, as <c>wgpuGetVersion</c> encodes it.</summary>
    public const uint ExpectedVersion = (29u << 24) | (0u << 16) | (1u << 8) | 1u;

    /// <summary><c>WGPU_WHOLE_SIZE</c>.</summary>
    public const ulong WholeSize = ulong.MaxValue;

    /// <summary><c>WGPU_DEPTH_SLICE_UNDEFINED</c>.</summary>
    public const uint DepthSliceUndefined = uint.MaxValue;

    /// <summary><c>WGPU_COPY_STRIDE_UNDEFINED</c>.</summary>
    public const uint CopyStrideUndefined = uint.MaxValue;

    /// <summary><c>WGPU_MIP_LEVEL_COUNT_UNDEFINED</c>.</summary>
    public const uint MipLevelCountUndefined = uint.MaxValue;

    /// <summary><c>WGPU_ARRAY_LAYER_COUNT_UNDEFINED</c>.</summary>
    public const uint ArrayLayerCountUndefined = uint.MaxValue;

    /// <summary>The alignment of <c>bytesPerRow</c> in buffer-texture copies (<c>COPY_BYTES_PER_ROW_ALIGNMENT</c>).</summary>
    public const uint CopyBytesPerRowAlignment = 256;

    // ---- Instance, adapter, device ----

    [LibraryImport(Library)] public static partial WGPUInstance wgpuCreateInstance(WGPUInstanceDescriptor* descriptor);
    [LibraryImport(Library)] public static partial WGPUFuture wgpuInstanceRequestAdapter(WGPUInstance instance, WGPURequestAdapterOptions* options, WGPURequestAdapterCallbackInfo callbackInfo);
    [LibraryImport(Library)] public static partial void wgpuInstanceProcessEvents(WGPUInstance instance);
    [LibraryImport(Library)] public static partial WGPUSurface wgpuInstanceCreateSurface(WGPUInstance instance, WGPUSurfaceDescriptor* descriptor);
    [LibraryImport(Library)] public static partial void wgpuInstanceRelease(WGPUInstance instance);

    [LibraryImport(Library)] public static partial WGPUStatus wgpuAdapterGetInfo(WGPUAdapter adapter, WGPUAdapterInfo* info);
    [LibraryImport(Library)] public static partial void wgpuAdapterInfoFreeMembers(WGPUAdapterInfo info);
    [LibraryImport(Library)] public static partial WGPUStatus wgpuAdapterGetLimits(WGPUAdapter adapter, WGPULimits* limits);
    [LibraryImport(Library)] public static partial WGPUFuture wgpuAdapterRequestDevice(WGPUAdapter adapter, WGPUDeviceDescriptor* descriptor, WGPURequestDeviceCallbackInfo callbackInfo);
    [LibraryImport(Library)] public static partial void wgpuAdapterRelease(WGPUAdapter adapter);

    [LibraryImport(Library)] public static partial WGPUQueue wgpuDeviceGetQueue(WGPUDevice device);
    [LibraryImport(Library)] public static partial WGPUStatus wgpuDeviceGetLimits(WGPUDevice device, WGPULimits* limits);
    [LibraryImport(Library)] public static partial WGPUBuffer wgpuDeviceCreateBuffer(WGPUDevice device, WGPUBufferDescriptor* descriptor);
    [LibraryImport(Library)] public static partial WGPUTexture wgpuDeviceCreateTexture(WGPUDevice device, WGPUTextureDescriptor* descriptor);
    [LibraryImport(Library)] public static partial WGPUShaderModule wgpuDeviceCreateShaderModule(WGPUDevice device, WGPUShaderModuleDescriptor* descriptor);
    [LibraryImport(Library)] public static partial WGPUBindGroupLayout wgpuDeviceCreateBindGroupLayout(WGPUDevice device, WGPUBindGroupLayoutDescriptor* descriptor);
    [LibraryImport(Library)] public static partial WGPUBindGroup wgpuDeviceCreateBindGroup(WGPUDevice device, WGPUBindGroupDescriptor* descriptor);
    [LibraryImport(Library)] public static partial WGPUPipelineLayout wgpuDeviceCreatePipelineLayout(WGPUDevice device, WGPUPipelineLayoutDescriptor* descriptor);
    [LibraryImport(Library)] public static partial WGPURenderPipeline wgpuDeviceCreateRenderPipeline(WGPUDevice device, WGPURenderPipelineDescriptor* descriptor);
    [LibraryImport(Library)] public static partial WGPUSampler wgpuDeviceCreateSampler(WGPUDevice device, WGPUSamplerDescriptor* descriptor);
    [LibraryImport(Library)] public static partial WGPUCommandEncoder wgpuDeviceCreateCommandEncoder(WGPUDevice device, void* descriptor);
    [LibraryImport(Library)] public static partial void wgpuDevicePushErrorScope(WGPUDevice device, WGPUErrorFilter filter);
    [LibraryImport(Library)] public static partial WGPUFuture wgpuDevicePopErrorScope(WGPUDevice device, WGPUPopErrorScopeCallbackInfo callbackInfo);
    [LibraryImport(Library)] public static partial void wgpuDeviceRelease(WGPUDevice device);

    // ---- Queue ----

    [LibraryImport(Library)] public static partial void wgpuQueueWriteBuffer(WGPUQueue queue, WGPUBuffer buffer, ulong offset, void* data, nuint size);
    [LibraryImport(Library)] public static partial void wgpuQueueWriteTexture(WGPUQueue queue, WGPUTexelCopyTextureInfo* destination, void* data, nuint dataSize, WGPUTexelCopyBufferLayout* layout, WGPUExtent3D* size);
    [LibraryImport(Library)] public static partial void wgpuQueueSubmit(WGPUQueue queue, nuint count, WGPUCommandBuffer* commands);
    [LibraryImport(Library)] public static partial void wgpuQueueRelease(WGPUQueue queue);

    // ---- Resources ----

    [LibraryImport(Library)] public static partial WGPUTextureView wgpuTextureCreateView(WGPUTexture texture, WGPUTextureViewDescriptor* descriptor);
    [LibraryImport(Library)] public static partial void wgpuTextureDestroy(WGPUTexture texture);
    [LibraryImport(Library)] public static partial void wgpuTextureRelease(WGPUTexture texture);
    [LibraryImport(Library)] public static partial void wgpuTextureViewRelease(WGPUTextureView view);
    [LibraryImport(Library)] public static partial WGPUFuture wgpuBufferMapAsync(WGPUBuffer buffer, WGPUMapMode mode, nuint offset, nuint size, WGPUBufferMapCallbackInfo callbackInfo);
    [LibraryImport(Library)] public static partial void* wgpuBufferGetConstMappedRange(WGPUBuffer buffer, nuint offset, nuint size);
    [LibraryImport(Library)] public static partial void wgpuBufferUnmap(WGPUBuffer buffer);
    [LibraryImport(Library)] public static partial void wgpuBufferDestroy(WGPUBuffer buffer);
    [LibraryImport(Library)] public static partial void wgpuBufferRelease(WGPUBuffer buffer);
    [LibraryImport(Library)] public static partial void wgpuSamplerRelease(WGPUSampler sampler);
    [LibraryImport(Library)] public static partial void wgpuBindGroupRelease(WGPUBindGroup group);
    [LibraryImport(Library)] public static partial void wgpuBindGroupLayoutRelease(WGPUBindGroupLayout layout);
    [LibraryImport(Library)] public static partial void wgpuPipelineLayoutRelease(WGPUPipelineLayout layout);
    [LibraryImport(Library)] public static partial void wgpuRenderPipelineRelease(WGPURenderPipeline pipeline);
    [LibraryImport(Library)] public static partial void wgpuShaderModuleRelease(WGPUShaderModule module);

    // ---- Encoding ----

    [LibraryImport(Library)] public static partial WGPURenderPassEncoder wgpuCommandEncoderBeginRenderPass(WGPUCommandEncoder encoder, WGPURenderPassDescriptor* descriptor);
    [LibraryImport(Library)] public static partial void wgpuCommandEncoderCopyTextureToBuffer(WGPUCommandEncoder encoder, WGPUTexelCopyTextureInfo* source, WGPUTexelCopyBufferInfo* destination, WGPUExtent3D* size);
    [LibraryImport(Library)] public static partial WGPUCommandBuffer wgpuCommandEncoderFinish(WGPUCommandEncoder encoder, void* descriptor);
    [LibraryImport(Library)] public static partial void wgpuCommandEncoderRelease(WGPUCommandEncoder encoder);
    [LibraryImport(Library)] public static partial void wgpuCommandBufferRelease(WGPUCommandBuffer buffer);
    [LibraryImport(Library)] public static partial void wgpuRenderPassEncoderSetPipeline(WGPURenderPassEncoder pass, WGPURenderPipeline pipeline);
    [LibraryImport(Library)] public static partial void wgpuRenderPassEncoderSetBindGroup(WGPURenderPassEncoder pass, uint index, WGPUBindGroup group, nuint dynamicOffsetCount, uint* dynamicOffsets);
    [LibraryImport(Library)] public static partial void wgpuRenderPassEncoderDraw(WGPURenderPassEncoder pass, uint vertexCount, uint instanceCount, uint firstVertex, uint firstInstance);
    [LibraryImport(Library)] public static partial void wgpuRenderPassEncoderSetScissorRect(WGPURenderPassEncoder pass, uint x, uint y, uint width, uint height);
    [LibraryImport(Library)] public static partial void wgpuRenderPassEncoderSetVertexBuffer(WGPURenderPassEncoder pass, uint slot, WGPUBuffer buffer, ulong offset, ulong size);
    [LibraryImport(Library)] public static partial void wgpuRenderPassEncoderSetBlendConstant(WGPURenderPassEncoder pass, WGPUColor* color);
    [LibraryImport(Library)] public static partial void wgpuRenderPassEncoderEnd(WGPURenderPassEncoder pass);
    [LibraryImport(Library)] public static partial void wgpuRenderPassEncoderRelease(WGPURenderPassEncoder pass);

    // ---- Surfaces ----

    [LibraryImport(Library)] public static partial WGPUStatus wgpuSurfaceGetCapabilities(WGPUSurface surface, WGPUAdapter adapter, WGPUSurfaceCapabilities* capabilities);
    [LibraryImport(Library)] public static partial void wgpuSurfaceCapabilitiesFreeMembers(WGPUSurfaceCapabilities capabilities);
    [LibraryImport(Library)] public static partial void wgpuSurfaceConfigure(WGPUSurface surface, WGPUSurfaceConfiguration* configuration);
    [LibraryImport(Library)] public static partial void wgpuSurfaceUnconfigure(WGPUSurface surface);
    [LibraryImport(Library)] public static partial void wgpuSurfaceGetCurrentTexture(WGPUSurface surface, WGPUSurfaceTexture* texture);
    [LibraryImport(Library)] public static partial WGPUStatus wgpuSurfacePresent(WGPUSurface surface);
    [LibraryImport(Library)] public static partial void wgpuSurfaceRelease(WGPUSurface surface);

    // ---- wgpu.h ----

    [LibraryImport(Library)] public static partial uint wgpuGetVersion();
    [LibraryImport(Library)] public static partial uint wgpuDevicePoll(WGPUDevice device, uint wait, ulong* submissionIndex);
    [LibraryImport(Library)] public static partial void wgpuSetLogCallback(delegate* unmanaged<WGPULogLevel, WGPUStringView, void*, void> callback, void* userdata);
    [LibraryImport(Library)] public static partial void wgpuSetLogLevel(WGPULogLevel level);
#if ANDROID

    // ---- fuju_vulkan.h (Fuju's patch to wgpu-native: the Vulkan objects under wgpu's) ----

    [LibraryImport(Library)] public static partial byte fujuDeviceGetVulkan(WGPUDevice device, FujuVulkanDevice* result);
    [LibraryImport(Library)] public static partial ulong fujuTextureGetVulkanImage(WGPUTexture texture);
    [LibraryImport(Library)] public static partial byte fujuCommandEncoderRecordVulkan(WGPUCommandEncoder encoder, delegate* unmanaged<void*, nint, void> record, void* userdata);
    [LibraryImport(Library)] public static partial byte fujuQueueAddVulkanSignalSemaphore(WGPUQueue queue, ulong semaphore);
#endif
}
