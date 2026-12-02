using System.Runtime.InteropServices;
using Fuju.Interop.WebGpu;
using Fuju.Web.Graphics.WebGl;

namespace Fuju.Web.TestApp;

/// <summary>
/// Compares the hand-written native layouts of Fuju.Web with the C compiler's (<c>Native/abi_probe.c</c>, built for
/// wasm32 by the SDK's emcc against emdawnwebgpu's <c>webgpu.h</c> and Emscripten's <c>html5_webgl.h</c>), on the
/// runtime that ships.
/// </summary>
internal static unsafe partial class AbiChecks
{
    [LibraryImport("abi_probe")]
    private static partial int fuju_abi_count();

    [LibraryImport("abi_probe")]
    private static partial int fuju_abi_value(int index);

    private static long Offset<T>(ref T value, ref byte field) where T : unmanaged =>
        (long)((byte*)System.Runtime.CompilerServices.Unsafe.AsPointer(ref field) - (byte*)System.Runtime.CompilerServices.Unsafe.AsPointer(ref value));

    /// <summary>Every entry: what it is, the C# value. The order is the C list's.</summary>
    private static (string Name, long Value)[] Entries()
    {
        WGPURequestAdapterOptions adapterOptions = default;
        WGPURequestAdapterCallbackInfo adapterCallback = default;
        WGPUDeviceDescriptor device = default;
        WGPUAdapterInfo adapterInfo = default;
        WGPUSurfaceCapabilities capabilities = default;
        WGPUSurfaceConfiguration configuration = default;
        WGPUSurfaceTexture surfaceTexture = default;
        WGPUBufferBindingLayout bufferLayout = default;
        WGPUBindGroupLayoutEntry layoutEntry = default;
        WGPUPipelineLayoutDescriptor pipelineLayout = default;
        WGPURenderPipelineDescriptor pipeline = default;
        WGPUColorTargetState colorTarget = default;
        WGPUBufferDescriptor buffer = default;
        WGPUBindGroupEntry groupEntry = default;
        WGPURenderPassColorAttachment attachment = default;
        WGPURenderPassDescriptor pass = default;
        WGPUTextureDescriptor texture = default;
        WGPUTexelCopyTextureInfo copyTexture = default;
        WGPUTexelCopyBufferInfo copyBuffer = default;
        EmscriptenWebGLContextAttributes attributes = default;
        WGPUSamplerDescriptor sampler = default;
        WGPUTextureViewDescriptor view = default;

        return
        [
            ("sizeof WGPUStringView", sizeof(WGPUStringView)),
            ("sizeof WGPUChainedStruct", sizeof(WGPUChainedStruct)),
            ("sizeof WGPUFuture", sizeof(WGPUFuture)),
            ("sizeof WGPUSurfaceDescriptor", sizeof(WGPUSurfaceDescriptor)),
            ("sizeof WGPUEmscriptenSurfaceSourceCanvasHTMLSelector", sizeof(WGPUEmscriptenSurfaceSourceCanvasHTMLSelector)),
            ("sizeof WGPURequestAdapterOptions", sizeof(WGPURequestAdapterOptions)),
            ("sizeof WGPURequestAdapterCallbackInfo", sizeof(WGPURequestAdapterCallbackInfo)),
            ("sizeof WGPURequestDeviceCallbackInfo", sizeof(WGPURequestDeviceCallbackInfo)),
            ("sizeof WGPUBufferMapCallbackInfo", sizeof(WGPUBufferMapCallbackInfo)),
            ("sizeof WGPUQueueDescriptor", sizeof(WGPUQueueDescriptor)),
            ("sizeof WGPUDeviceLostCallbackInfo", sizeof(WGPUDeviceLostCallbackInfo)),
            ("sizeof WGPUUncapturedErrorCallbackInfo", sizeof(WGPUUncapturedErrorCallbackInfo)),
            ("sizeof WGPUDeviceDescriptor", sizeof(WGPUDeviceDescriptor)),
            ("sizeof WGPUAdapterInfo", sizeof(WGPUAdapterInfo)),
            ("sizeof WGPUSurfaceCapabilities", sizeof(WGPUSurfaceCapabilities)),
            ("sizeof WGPUSurfaceConfiguration", sizeof(WGPUSurfaceConfiguration)),
            ("sizeof WGPUSurfaceTexture", sizeof(WGPUSurfaceTexture)),
            ("sizeof WGPUShaderModuleDescriptor", sizeof(WGPUShaderModuleDescriptor)),
            ("sizeof WGPUShaderSourceWGSL", sizeof(WGPUShaderSourceWGSL)),
            ("sizeof WGPUBufferBindingLayout", sizeof(WGPUBufferBindingLayout)),
            ("sizeof WGPUSamplerBindingLayout", sizeof(WGPUSamplerBindingLayout)),
            ("sizeof WGPUTextureBindingLayout", sizeof(WGPUTextureBindingLayout)),
            ("sizeof WGPUStorageTextureBindingLayout", sizeof(WGPUStorageTextureBindingLayout)),
            ("sizeof WGPUBindGroupLayoutEntry", sizeof(WGPUBindGroupLayoutEntry)),
            ("sizeof WGPUBindGroupLayoutDescriptor", sizeof(WGPUBindGroupLayoutDescriptor)),
            ("sizeof WGPUPipelineLayoutDescriptor", sizeof(WGPUPipelineLayoutDescriptor)),
            ("sizeof WGPUVertexState", sizeof(WGPUVertexState)),
            ("sizeof WGPUPrimitiveState", sizeof(WGPUPrimitiveState)),
            ("sizeof WGPUMultisampleState", sizeof(WGPUMultisampleState)),
            ("sizeof WGPUBlendComponent", sizeof(WGPUBlendComponent)),
            ("sizeof WGPUBlendState", sizeof(WGPUBlendState)),
            ("sizeof WGPUColorTargetState", sizeof(WGPUColorTargetState)),
            ("sizeof WGPUFragmentState", sizeof(WGPUFragmentState)),
            ("sizeof WGPURenderPipelineDescriptor", sizeof(WGPURenderPipelineDescriptor)),
            ("sizeof WGPUBufferDescriptor", sizeof(WGPUBufferDescriptor)),
            ("sizeof WGPUBindGroupEntry", sizeof(WGPUBindGroupEntry)),
            ("sizeof WGPUBindGroupDescriptor", sizeof(WGPUBindGroupDescriptor)),
            ("sizeof WGPUColor", sizeof(WGPUColor)),
            ("sizeof WGPURenderPassColorAttachment", sizeof(WGPURenderPassColorAttachment)),
            ("sizeof WGPURenderPassDescriptor", sizeof(WGPURenderPassDescriptor)),
            ("sizeof WGPUExtent3D", sizeof(WGPUExtent3D)),
            ("sizeof WGPUOrigin3D", sizeof(WGPUOrigin3D)),
            ("sizeof WGPUTextureDescriptor", sizeof(WGPUTextureDescriptor)),
            ("sizeof WGPUTexelCopyTextureInfo", sizeof(WGPUTexelCopyTextureInfo)),
            ("sizeof WGPUTexelCopyBufferLayout", sizeof(WGPUTexelCopyBufferLayout)),
            ("sizeof WGPUTexelCopyBufferInfo", sizeof(WGPUTexelCopyBufferInfo)),
            ("sizeof EmscriptenWebGLContextAttributes", sizeof(EmscriptenWebGLContextAttributes)),

            ("WGPURequestAdapterOptions.compatibleSurface", Offset(ref adapterOptions, ref *(byte*)&adapterOptions.CompatibleSurface)),
            ("WGPURequestAdapterCallbackInfo.callback", Offset(ref adapterCallback, ref *(byte*)&adapterCallback.Callback)),
            ("WGPUDeviceDescriptor.defaultQueue", Offset(ref device, ref *(byte*)&device.DefaultQueue)),
            ("WGPUDeviceDescriptor.deviceLostCallbackInfo", Offset(ref device, ref *(byte*)&device.DeviceLostCallbackInfo)),
            ("WGPUDeviceDescriptor.uncapturedErrorCallbackInfo", Offset(ref device, ref *(byte*)&device.UncapturedErrorCallbackInfo)),
            ("WGPUAdapterInfo.backendType", Offset(ref adapterInfo, ref *(byte*)&adapterInfo.BackendType)),
            ("WGPUSurfaceCapabilities.usages", Offset(ref capabilities, ref *(byte*)&capabilities.Usages)),
            ("WGPUSurfaceCapabilities.formatCount", Offset(ref capabilities, ref *(byte*)&capabilities.FormatCount)),
            ("WGPUSurfaceConfiguration.usage", Offset(ref configuration, ref *(byte*)&configuration.Usage)),
            ("WGPUSurfaceConfiguration.width", Offset(ref configuration, ref *(byte*)&configuration.Width)),
            ("WGPUSurfaceConfiguration.alphaMode", Offset(ref configuration, ref *(byte*)&configuration.AlphaMode)),
            ("WGPUSurfaceConfiguration.presentMode", Offset(ref configuration, ref *(byte*)&configuration.PresentMode)),
            ("WGPUSurfaceTexture.status", Offset(ref surfaceTexture, ref *(byte*)&surfaceTexture.Status)),
            ("WGPUBufferBindingLayout.minBindingSize", Offset(ref bufferLayout, ref *(byte*)&bufferLayout.MinBindingSize)),
            ("WGPUBindGroupLayoutEntry.visibility", Offset(ref layoutEntry, ref *(byte*)&layoutEntry.Visibility)),
            ("WGPUBindGroupLayoutEntry.bindingArraySize", Offset(ref layoutEntry, ref *(byte*)&layoutEntry.BindingArraySize)),
            ("WGPUBindGroupLayoutEntry.buffer", Offset(ref layoutEntry, ref *(byte*)&layoutEntry.Buffer)),
            ("WGPUBindGroupLayoutEntry.sampler", Offset(ref layoutEntry, ref *(byte*)&layoutEntry.Sampler)),
            ("WGPUBindGroupLayoutEntry.texture", Offset(ref layoutEntry, ref *(byte*)&layoutEntry.Texture)),
            ("WGPUBindGroupLayoutEntry.storageTexture", Offset(ref layoutEntry, ref *(byte*)&layoutEntry.StorageTexture)),
            ("WGPUPipelineLayoutDescriptor.immediateSize", Offset(ref pipelineLayout, ref *(byte*)&pipelineLayout.ImmediateSize)),
            ("WGPURenderPipelineDescriptor.vertex", Offset(ref pipeline, ref *(byte*)&pipeline.Vertex)),
            ("WGPURenderPipelineDescriptor.primitive", Offset(ref pipeline, ref *(byte*)&pipeline.Primitive)),
            ("WGPURenderPipelineDescriptor.depthStencil", Offset(ref pipeline, ref *(byte*)&pipeline.DepthStencil)),
            ("WGPURenderPipelineDescriptor.multisample", Offset(ref pipeline, ref *(byte*)&pipeline.Multisample)),
            ("WGPURenderPipelineDescriptor.fragment", Offset(ref pipeline, ref *(byte*)&pipeline.Fragment)),
            ("WGPUColorTargetState.writeMask", Offset(ref colorTarget, ref *(byte*)&colorTarget.WriteMask)),
            ("WGPUBufferDescriptor.usage", Offset(ref buffer, ref *(byte*)&buffer.Usage)),
            ("WGPUBufferDescriptor.size", Offset(ref buffer, ref *(byte*)&buffer.Size)),
            ("WGPUBindGroupEntry.offset", Offset(ref groupEntry, ref *(byte*)&groupEntry.Offset)),
            ("WGPUBindGroupEntry.size", Offset(ref groupEntry, ref *(byte*)&groupEntry.Size)),
            ("WGPUBindGroupEntry.sampler", Offset(ref groupEntry, ref *(byte*)&groupEntry.Sampler)),
            ("WGPUBindGroupEntry.textureView", Offset(ref groupEntry, ref *(byte*)&groupEntry.TextureView)),
            ("WGPURenderPassColorAttachment.loadOp", Offset(ref attachment, ref *(byte*)&attachment.LoadOp)),
            ("WGPURenderPassColorAttachment.clearValue", Offset(ref attachment, ref *(byte*)&attachment.ClearValue)),
            ("WGPURenderPassDescriptor.timestampWrites", Offset(ref pass, ref *(byte*)&pass.TimestampWrites)),
            ("WGPUTextureDescriptor.usage", Offset(ref texture, ref *(byte*)&texture.Usage)),
            ("WGPUTextureDescriptor.size", Offset(ref texture, ref *(byte*)&texture.Size)),
            ("WGPUTextureDescriptor.format", Offset(ref texture, ref *(byte*)&texture.Format)),
            ("WGPUTextureDescriptor.viewFormats", Offset(ref texture, ref *(byte*)&texture.ViewFormats)),
            ("WGPUTexelCopyTextureInfo.origin", Offset(ref copyTexture, ref *(byte*)&copyTexture.Origin)),
            ("WGPUTexelCopyTextureInfo.aspect", Offset(ref copyTexture, ref *(byte*)&copyTexture.Aspect)),
            ("WGPUTexelCopyBufferInfo.buffer", Offset(ref copyBuffer, ref *(byte*)&copyBuffer.Buffer)),
            ("EmscriptenWebGLContextAttributes.powerPreference", Offset(ref attributes, ref *(byte*)&attributes.PowerPreference)),
            ("EmscriptenWebGLContextAttributes.failIfMajorPerformanceCaveat", Offset(ref attributes, ref *(byte*)&attributes.FailIfMajorPerformanceCaveat)),
            ("EmscriptenWebGLContextAttributes.majorVersion", Offset(ref attributes, ref *(byte*)&attributes.MajorVersion)),
            ("EmscriptenWebGLContextAttributes.enableExtensionsByDefault", Offset(ref attributes, ref *(byte*)&attributes.EnableExtensionsByDefault)),
            ("EmscriptenWebGLContextAttributes.proxyContextToMainThread", Offset(ref attributes, ref *(byte*)&attributes.ProxyContextToMainThread)),
            ("EmscriptenWebGLContextAttributes.renderViaOffscreenBackBuffer", Offset(ref attributes, ref *(byte*)&attributes.RenderViaOffscreenBackBuffer)),

            ("WGPUSType_ShaderSourceWGSL", (long)WGPUSType.ShaderSourceWGSL),
            ("WGPUSType_EmscriptenSurfaceSourceCanvasHTMLSelector", (long)WGPUSType.EmscriptenSurfaceSourceCanvasHTMLSelector),
            ("WGPUTextureFormat_R8Unorm", (long)WGPUTextureFormat.R8Unorm),
            ("WGPUTextureFormat_RGBA8Unorm", (long)WGPUTextureFormat.RGBA8Unorm),
            ("WGPUTextureFormat_BGRA8Unorm", (long)WGPUTextureFormat.BGRA8Unorm),
            ("WGPUTextureSampleType_UnfilterableFloat", (long)WGPUTextureSampleType.UnfilterableFloat),
            ("WGPUTextureViewDimension_2D", (long)WGPUTextureViewDimension.D2),
            ("WGPUBufferBindingType_Uniform", (long)WGPUBufferBindingType.Uniform),
            ("WGPUBufferBindingType_ReadOnlyStorage", (long)WGPUBufferBindingType.ReadOnlyStorage),
            ("WGPUCallbackMode_AllowSpontaneous", (long)WGPUCallbackMode.AllowSpontaneous),
            ("WGPUFeatureLevel_Core", (long)WGPUFeatureLevel.Core),
            ("WGPUDeviceLostReason_Destroyed", (long)WGPUDeviceLostReason.Destroyed),
            ("WGPUSurfaceGetCurrentTextureStatus_SuccessSuboptimal", (long)WGPUSurfaceGetCurrentTextureStatus.SuccessSuboptimal),
            ("WGPUCompositeAlphaMode_Opaque", (long)WGPUCompositeAlphaMode.Opaque),
            ("WGPUPresentMode_Fifo", (long)WGPUPresentMode.Fifo),
            ("WGPUPrimitiveTopology_TriangleStrip", (long)WGPUPrimitiveTopology.TriangleStrip),
            ("WGPUBlendFactor_OneMinusSrcAlpha", (long)WGPUBlendFactor.OneMinusSrcAlpha),
            ("WGPULoadOp_Clear", (long)WGPULoadOp.Clear),
            ("WGPUStoreOp_Store", (long)WGPUStoreOp.Store),
            ("WGPUTextureAspect_All", (long)WGPUTextureAspect.All),
            ("WGPUTextureUsage_RenderAttachment", (long)WGPUTextureUsage.RenderAttachment),
            ("WGPUBufferUsage_Storage", (long)WGPUBufferUsage.Storage),
            ("WGPUShaderStage_Fragment", (long)WGPUShaderStage.Fragment),
            ("WGPUColorWriteMask_All", (long)WGPUColorWriteMask.All),

            ("sizeof WGPUSamplerDescriptor", sizeof(WGPUSamplerDescriptor)),
            ("WGPUSamplerDescriptor.addressModeU", Offset(ref sampler, ref *(byte*)&sampler.AddressModeU)),
            ("WGPUSamplerDescriptor.lodMinClamp", Offset(ref sampler, ref *(byte*)&sampler.LodMinClamp)),
            ("WGPUSamplerDescriptor.maxAnisotropy", Offset(ref sampler, ref *(byte*)&sampler.MaxAnisotropy)),
            ("sizeof WGPUTextureViewDescriptor", sizeof(WGPUTextureViewDescriptor)),
            ("WGPUTextureViewDescriptor.baseMipLevel", Offset(ref view, ref *(byte*)&view.BaseMipLevel)),
            ("WGPUTextureViewDescriptor.aspect", Offset(ref view, ref *(byte*)&view.Aspect)),
            ("WGPUTextureViewDescriptor.usage", Offset(ref view, ref *(byte*)&view.Usage)),
            ("WGPUAddressMode_ClampToEdge", (long)WGPUAddressMode.ClampToEdge),
            ("WGPUFilterMode_Linear", (long)WGPUFilterMode.Linear),
            ("WGPUMipmapFilterMode_Linear", (long)WGPUMipmapFilterMode.Linear),
            ("WGPUSamplerBindingType_Filtering", (long)WGPUSamplerBindingType.Filtering),
            ("WGPUTextureSampleType_Float", (long)WGPUTextureSampleType.Float),
        ];
    }

    /// <summary>Compares every entry; returns the mismatches (empty when all agree) and the number compared.</summary>
    public static (List<string> Failures, int Count) Run()
    {
        (string Name, long Value)[] entries = Entries();
        var failures = new List<string>();
        int count = fuju_abi_count();
        if (count != entries.Length)
            failures.Add("the C probe has " + count.ToString() + " entries, C# " + entries.Length.ToString());
        for (int i = 0; i < Math.Min(count, entries.Length); i++)
        {
            int c = fuju_abi_value(i);
            if (c != entries[i].Value)
                failures.Add(entries[i].Name + ": C " + c.ToString() + ", C# " + entries[i].Value.ToString());
        }
        return (failures, entries.Length);
    }
}
