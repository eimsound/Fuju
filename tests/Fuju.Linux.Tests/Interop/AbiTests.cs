using Fuju.Linux.Interop;
using LibcApi = Fuju.Linux.Interop.Libc;
using Fuju.Wgpu;
using Fuju.Wgpu.Interop;

namespace Fuju.Linux.Tests.Interop;

/// <summary>
/// Compares the hand-written bindings with the C headers: every size, offset and constant the C# side declares against
/// what <c>abi_probe.c</c> printed when it was compiled against the headers (see <c>AbiProbe.targets</c>).
/// </summary>
[TestClass]
public sealed unsafe partial class AbiTests
{
    public TestContext TestContext { get; set; } = null!;

    private sealed class Table
    {
        public readonly Dictionary<string, long> Values = new(StringComparer.Ordinal);

        public void Size<T>(string name) where T : unmanaged => Values["sizeof_" + name] = sizeof(T);

        public void Offset(string name, void* owner, void* field) => Values["offsetof_" + name] = (byte*)field - (byte*)owner;

        public void Const(string name, long value) => Values["const_" + name] = value;
    }

    [TestMethod]
    public void EveryDeclarationMatchesTheHeaders()
    {
        if (!AbiHeaders.Available)
            Assert.Inconclusive("The ABI probe was not built (it needs Linux, a C compiler and the -devel headers; see Interop/AbiProbe.targets).");

        Table csharp = new();
        Libc(csharp);
        WebGpu(csharp);
        Wayland(csharp);
        X11(csharp);
        Xkb(csharp);
        HarfRustDeclarations(csharp);

        Dictionary<string, long> headers = new(StringComparer.Ordinal);
        foreach ((string key, long value) in AbiHeaders.Values)
            headers[key] = value;

        List<string> problems = [];
        foreach ((string key, long value) in headers)
        {
            if (!csharp.Values.TryGetValue(key, out long ours))
                problems.Add(key + ": in the headers (" + value + ") but not declared in C#");
            else if (ours != value)
                problems.Add(key + ": C# " + ours + ", headers " + value);
        }
        foreach ((string key, long value) in csharp.Values)
        {
            if (!headers.ContainsKey(key))
                problems.Add(key + ": declared in C# (" + value + ") but not printed by the probe");
        }
        TestContext.WriteLine("Compared " + headers.Count + " sizes, offsets and constants.");
        if (problems.Count > 0)
            Assert.Fail(problems.Count + " mismatches:\n" + string.Join("\n", problems));
    }

    private static void Libc(Table t)
    {
        PollFd poll = default;
        Timespec ts = default;
        Itimerspec its = default;
        t.Size<PollFd>("pollfd");
        t.Offset("pollfd_events", &poll, &poll.Events);
        t.Offset("pollfd_revents", &poll, &poll.Revents);
        t.Size<Timespec>("timespec");
        t.Offset("timespec_tv_nsec", &ts, &ts.Nanoseconds);
        t.Size<Itimerspec>("itimerspec");
        t.Offset("itimerspec_it_value", &its, &its.Value);
        t.Const("POLLIN", LibcApi.POLLIN);
        t.Const("POLLOUT", LibcApi.POLLOUT);
        t.Const("POLLERR", LibcApi.POLLERR);
        t.Const("POLLHUP", LibcApi.POLLHUP);
        t.Const("POLLNVAL", LibcApi.POLLNVAL);
        t.Const("EINTR", LibcApi.EINTR);
        t.Const("EAGAIN", LibcApi.EAGAIN);
        t.Const("EPIPE", LibcApi.EPIPE);
        t.Const("O_NONBLOCK", LibcApi.O_NONBLOCK);
        t.Const("O_CLOEXEC", LibcApi.O_CLOEXEC);
        t.Const("F_GETFL", LibcApi.F_GETFL);
        t.Const("F_SETFL", LibcApi.F_SETFL);
        t.Const("EFD_CLOEXEC", LibcApi.EFD_CLOEXEC);
        t.Const("EFD_NONBLOCK", LibcApi.EFD_NONBLOCK);
        t.Const("CLOCK_MONOTONIC", LibcApi.CLOCK_MONOTONIC);
        t.Const("TFD_CLOEXEC", LibcApi.TFD_CLOEXEC);
        t.Const("TFD_NONBLOCK", LibcApi.TFD_NONBLOCK);
        t.Const("TFD_TIMER_ABSTIME", LibcApi.TFD_TIMER_ABSTIME);
        t.Const("PROT_READ", LibcApi.PROT_READ);
        t.Const("PROT_WRITE", LibcApi.PROT_WRITE);
        t.Const("MAP_SHARED", LibcApi.MAP_SHARED);
        t.Const("MAP_PRIVATE", LibcApi.MAP_PRIVATE);
        t.Const("MFD_CLOEXEC", LibcApi.MFD_CLOEXEC);
        t.Const("MFD_ALLOW_SEALING", LibcApi.MFD_ALLOW_SEALING);
        t.Const("RTLD_LAZY", LibcApi.RTLD_LAZY);
        t.Const("RTLD_NOW", LibcApi.RTLD_NOW);
        t.Const("RTLD_LOCAL", LibcApi.RTLD_LOCAL);
    }

    private static void WebGpu(Table t)
    {
        t.Size<WGPUStringView>("WGPUStringView");
        WGPUChainedStruct chain = default;
        t.Size<WGPUChainedStruct>("WGPUChainedStruct");
        t.Offset("WGPUChainedStruct_sType", &chain, &chain.SType);

        WGPUInstanceDescriptor instance = default;
        t.Size<WGPUInstanceDescriptor>("WGPUInstanceDescriptor");
        t.Offset("WGPUInstanceDescriptor_requiredLimits", &instance, &instance.RequiredLimits);

        WGPUInstanceExtras extras = default;
        t.Size<WGPUInstanceExtras>("WGPUInstanceExtras");
        t.Offset("WGPUInstanceExtras_backends", &extras, &extras.Backends);
        t.Offset("WGPUInstanceExtras_flags", &extras, &extras.Flags);
        t.Offset("WGPUInstanceExtras_dx12ShaderCompiler", &extras, &extras.Dx12ShaderCompiler);
        t.Offset("WGPUInstanceExtras_gles3MinorVersion", &extras, &extras.Gles3MinorVersion);
        t.Offset("WGPUInstanceExtras_glFenceBehaviour", &extras, &extras.GlFenceBehaviour);
        t.Offset("WGPUInstanceExtras_dxcPath", &extras, &extras.DxcPath);
        t.Offset("WGPUInstanceExtras_dxcMaxShaderModel", &extras, &extras.DxcMaxShaderModel);
        t.Offset("WGPUInstanceExtras_dx12PresentationSystem", &extras, &extras.Dx12PresentationSystem);
        t.Offset("WGPUInstanceExtras_budgetForDeviceCreation", &extras, &extras.BudgetForDeviceCreation);
        t.Offset("WGPUInstanceExtras_budgetForDeviceLoss", &extras, &extras.BudgetForDeviceLoss);
        t.Offset("WGPUInstanceExtras_displayHandle", &extras, &extras.DisplayHandle);

        WGPUNativeDisplayHandle display = default;
        t.Size<WGPUNativeDisplayHandle>("WGPUNativeDisplayHandle");
        t.Offset("WGPUNativeDisplayHandle_display", &display, &display.Display);
        t.Offset("WGPUNativeDisplayHandle_screen", &display, &display.Screen);
        t.Offset("WGPUNativeDisplayHandle_xcb_connection", &display, &display.Display);
        t.Offset("WGPUNativeDisplayHandle_xcb_screen", &display, &display.Screen);
        t.Offset("WGPUNativeDisplayHandle_wayland_display", &display, &display.Display);

        WGPURequestAdapterOptions options = default;
        t.Size<WGPURequestAdapterOptions>("WGPURequestAdapterOptions");
        t.Offset("WGPURequestAdapterOptions_featureLevel", &options, &options.FeatureLevel);
        t.Offset("WGPURequestAdapterOptions_powerPreference", &options, &options.PowerPreference);
        t.Offset("WGPURequestAdapterOptions_forceFallbackAdapter", &options, &options.ForceFallbackAdapter);
        t.Offset("WGPURequestAdapterOptions_backendType", &options, &options.BackendType);
        t.Offset("WGPURequestAdapterOptions_compatibleSurface", &options, &options.CompatibleSurface);

        WGPURequestAdapterCallbackInfo adapterCallback = default;
        t.Size<WGPURequestAdapterCallbackInfo>("WGPURequestAdapterCallbackInfo");
        t.Offset("WGPURequestAdapterCallbackInfo_mode", &adapterCallback, &adapterCallback.Mode);
        t.Offset("WGPURequestAdapterCallbackInfo_callback", &adapterCallback, &adapterCallback.Callback);
        t.Offset("WGPURequestAdapterCallbackInfo_userdata1", &adapterCallback, &adapterCallback.Userdata1);
        t.Offset("WGPURequestAdapterCallbackInfo_userdata2", &adapterCallback, &adapterCallback.Userdata2);
        WGPURequestDeviceCallbackInfo deviceCallback = default;
        t.Size<WGPURequestDeviceCallbackInfo>("WGPURequestDeviceCallbackInfo");
        t.Offset("WGPURequestDeviceCallbackInfo_callback", &deviceCallback, &deviceCallback.Callback);

        WGPUAdapterInfo info = default;
        t.Size<WGPUAdapterInfo>("WGPUAdapterInfo");
        t.Offset("WGPUAdapterInfo_vendor", &info, &info.Vendor);
        t.Offset("WGPUAdapterInfo_architecture", &info, &info.Architecture);
        t.Offset("WGPUAdapterInfo_device", &info, &info.Device);
        t.Offset("WGPUAdapterInfo_description", &info, &info.Description);
        t.Offset("WGPUAdapterInfo_backendType", &info, &info.BackendType);
        t.Offset("WGPUAdapterInfo_adapterType", &info, &info.AdapterType);
        t.Offset("WGPUAdapterInfo_vendorID", &info, &info.VendorID);
        t.Offset("WGPUAdapterInfo_deviceID", &info, &info.DeviceID);
        t.Offset("WGPUAdapterInfo_subgroupMaxSize", &info, &info.SubgroupMaxSize);

        WGPULimits limits = default;
        t.Size<WGPULimits>("WGPULimits");
        t.Offset("WGPULimits_maxTextureDimension2D", &limits, &limits.MaxTextureDimension2D);
        t.Offset("WGPULimits_maxStorageBuffersPerShaderStage", &limits, &limits.MaxStorageBuffersPerShaderStage);
        t.Offset("WGPULimits_maxUniformBufferBindingSize", &limits, &limits.MaxUniformBufferBindingSize);
        t.Offset("WGPULimits_maxStorageBufferBindingSize", &limits, &limits.MaxStorageBufferBindingSize);
        t.Offset("WGPULimits_minUniformBufferOffsetAlignment", &limits, &limits.MinUniformBufferOffsetAlignment);
        t.Offset("WGPULimits_maxBufferSize", &limits, &limits.MaxBufferSize);
        t.Offset("WGPULimits_maxVertexAttributes", &limits, &limits.MaxVertexAttributes);
        t.Offset("WGPULimits_maxImmediateSize", &limits, &limits.MaxImmediateSize);

        t.Size<WGPUQueueDescriptor>("WGPUQueueDescriptor");
        WGPUDeviceLostCallbackInfo lost = default;
        t.Size<WGPUDeviceLostCallbackInfo>("WGPUDeviceLostCallbackInfo");
        t.Offset("WGPUDeviceLostCallbackInfo_callback", &lost, &lost.Callback);
        WGPUUncapturedErrorCallbackInfo uncaptured = default;
        t.Size<WGPUUncapturedErrorCallbackInfo>("WGPUUncapturedErrorCallbackInfo");
        t.Offset("WGPUUncapturedErrorCallbackInfo_callback", &uncaptured, &uncaptured.Callback);
        t.Offset("WGPUUncapturedErrorCallbackInfo_userdata1", &uncaptured, &uncaptured.Userdata1);

        WGPUDeviceDescriptor device = default;
        t.Size<WGPUDeviceDescriptor>("WGPUDeviceDescriptor");
        t.Offset("WGPUDeviceDescriptor_label", &device, &device.Label);
        t.Offset("WGPUDeviceDescriptor_requiredFeatureCount", &device, &device.RequiredFeatureCount);
        t.Offset("WGPUDeviceDescriptor_requiredLimits", &device, &device.RequiredLimits);
        t.Offset("WGPUDeviceDescriptor_defaultQueue", &device, &device.DefaultQueue);
        t.Offset("WGPUDeviceDescriptor_deviceLostCallbackInfo", &device, &device.DeviceLostCallbackInfo);
        t.Offset("WGPUDeviceDescriptor_uncapturedErrorCallbackInfo", &device, &device.UncapturedErrorCallbackInfo);

        WGPUBufferDescriptor buffer = default;
        t.Size<WGPUBufferDescriptor>("WGPUBufferDescriptor");
        t.Offset("WGPUBufferDescriptor_usage", &buffer, &buffer.Usage);
        t.Offset("WGPUBufferDescriptor_size", &buffer, &buffer.Size);
        t.Offset("WGPUBufferDescriptor_mappedAtCreation", &buffer, &buffer.MappedAtCreation);
        t.Size<WGPUExtent3D>("WGPUExtent3D");
        t.Size<WGPUOrigin3D>("WGPUOrigin3D");

        WGPUTextureDescriptor texture = default;
        t.Size<WGPUTextureDescriptor>("WGPUTextureDescriptor");
        t.Offset("WGPUTextureDescriptor_usage", &texture, &texture.Usage);
        t.Offset("WGPUTextureDescriptor_dimension", &texture, &texture.Dimension);
        t.Offset("WGPUTextureDescriptor_size", &texture, &texture.Size);
        t.Offset("WGPUTextureDescriptor_format", &texture, &texture.Format);
        t.Offset("WGPUTextureDescriptor_mipLevelCount", &texture, &texture.MipLevelCount);
        t.Offset("WGPUTextureDescriptor_sampleCount", &texture, &texture.SampleCount);
        t.Offset("WGPUTextureDescriptor_viewFormats", &texture, &texture.ViewFormats);

        t.Size<WGPUShaderModuleDescriptor>("WGPUShaderModuleDescriptor");
        WGPUShaderSourceWGSL wgsl = default;
        t.Size<WGPUShaderSourceWGSL>("WGPUShaderSourceWGSL");
        t.Offset("WGPUShaderSourceWGSL_code", &wgsl, &wgsl.Code);

        WGPUBufferBindingLayout bufferLayout = default;
        t.Size<WGPUBufferBindingLayout>("WGPUBufferBindingLayout");
        t.Offset("WGPUBufferBindingLayout_type", &bufferLayout, &bufferLayout.Type);
        t.Offset("WGPUBufferBindingLayout_minBindingSize", &bufferLayout, &bufferLayout.MinBindingSize);
        t.Offset("WGPUBufferBindingLayout_hasDynamicOffset", &bufferLayout, &bufferLayout.HasDynamicOffset);
        WGPUSamplerBindingLayout samplerLayout = default;
        t.Size<WGPUSamplerBindingLayout>("WGPUSamplerBindingLayout");
        t.Offset("WGPUSamplerBindingLayout_type", &samplerLayout, &samplerLayout.Type);
        WGPUTextureViewDescriptor view = default;
        t.Size<WGPUTextureViewDescriptor>("WGPUTextureViewDescriptor");
        t.Offset("WGPUTextureViewDescriptor_label", &view, &view.Label);
        t.Offset("WGPUTextureViewDescriptor_format", &view, &view.Format);
        t.Offset("WGPUTextureViewDescriptor_dimension", &view, &view.Dimension);
        t.Offset("WGPUTextureViewDescriptor_baseMipLevel", &view, &view.BaseMipLevel);
        t.Offset("WGPUTextureViewDescriptor_mipLevelCount", &view, &view.MipLevelCount);
        t.Offset("WGPUTextureViewDescriptor_baseArrayLayer", &view, &view.BaseArrayLayer);
        t.Offset("WGPUTextureViewDescriptor_arrayLayerCount", &view, &view.ArrayLayerCount);
        t.Offset("WGPUTextureViewDescriptor_aspect", &view, &view.Aspect);
        t.Offset("WGPUTextureViewDescriptor_usage", &view, &view.Usage);
        WGPUSamplerDescriptor sampler = default;
        t.Size<WGPUSamplerDescriptor>("WGPUSamplerDescriptor");
        t.Offset("WGPUSamplerDescriptor_label", &sampler, &sampler.Label);
        t.Offset("WGPUSamplerDescriptor_addressModeU", &sampler, &sampler.AddressModeU);
        t.Offset("WGPUSamplerDescriptor_addressModeV", &sampler, &sampler.AddressModeV);
        t.Offset("WGPUSamplerDescriptor_addressModeW", &sampler, &sampler.AddressModeW);
        t.Offset("WGPUSamplerDescriptor_magFilter", &sampler, &sampler.MagFilter);
        t.Offset("WGPUSamplerDescriptor_minFilter", &sampler, &sampler.MinFilter);
        t.Offset("WGPUSamplerDescriptor_mipmapFilter", &sampler, &sampler.MipmapFilter);
        t.Offset("WGPUSamplerDescriptor_lodMinClamp", &sampler, &sampler.LodMinClamp);
        t.Offset("WGPUSamplerDescriptor_lodMaxClamp", &sampler, &sampler.LodMaxClamp);
        t.Offset("WGPUSamplerDescriptor_compare", &sampler, &sampler.Compare);
        t.Offset("WGPUSamplerDescriptor_maxAnisotropy", &sampler, &sampler.MaxAnisotropy);
        t.Size<WGPUSampler>("WGPUSampler");
        WGPUTextureBindingLayout textureLayout = default;
        t.Size<WGPUTextureBindingLayout>("WGPUTextureBindingLayout");
        t.Offset("WGPUTextureBindingLayout_sampleType", &textureLayout, &textureLayout.SampleType);
        t.Offset("WGPUTextureBindingLayout_viewDimension", &textureLayout, &textureLayout.ViewDimension);
        t.Offset("WGPUTextureBindingLayout_multisampled", &textureLayout, &textureLayout.Multisampled);
        t.Size<WGPUStorageTextureBindingLayout>("WGPUStorageTextureBindingLayout");

        WGPUBindGroupLayoutEntry layoutEntry = default;
        t.Size<WGPUBindGroupLayoutEntry>("WGPUBindGroupLayoutEntry");
        t.Offset("WGPUBindGroupLayoutEntry_binding", &layoutEntry, &layoutEntry.Binding);
        t.Offset("WGPUBindGroupLayoutEntry_visibility", &layoutEntry, &layoutEntry.Visibility);
        t.Offset("WGPUBindGroupLayoutEntry_bindingArraySize", &layoutEntry, &layoutEntry.BindingArraySize);
        t.Offset("WGPUBindGroupLayoutEntry_buffer", &layoutEntry, &layoutEntry.Buffer);
        t.Offset("WGPUBindGroupLayoutEntry_sampler", &layoutEntry, &layoutEntry.Sampler);
        t.Offset("WGPUBindGroupLayoutEntry_texture", &layoutEntry, &layoutEntry.Texture);
        t.Offset("WGPUBindGroupLayoutEntry_storageTexture", &layoutEntry, &layoutEntry.StorageTexture);

        WGPUBindGroupLayoutDescriptor layoutDescriptor = default;
        t.Size<WGPUBindGroupLayoutDescriptor>("WGPUBindGroupLayoutDescriptor");
        t.Offset("WGPUBindGroupLayoutDescriptor_entryCount", &layoutDescriptor, &layoutDescriptor.EntryCount);
        t.Offset("WGPUBindGroupLayoutDescriptor_entries", &layoutDescriptor, &layoutDescriptor.Entries);

        WGPUBindGroupEntry groupEntry = default;
        t.Size<WGPUBindGroupEntry>("WGPUBindGroupEntry");
        t.Offset("WGPUBindGroupEntry_binding", &groupEntry, &groupEntry.Binding);
        t.Offset("WGPUBindGroupEntry_buffer", &groupEntry, &groupEntry.Buffer);
        t.Offset("WGPUBindGroupEntry_offset", &groupEntry, &groupEntry.Offset);
        t.Offset("WGPUBindGroupEntry_size", &groupEntry, &groupEntry.Size);
        t.Offset("WGPUBindGroupEntry_sampler", &groupEntry, &groupEntry.Sampler);
        t.Offset("WGPUBindGroupEntry_textureView", &groupEntry, &groupEntry.TextureView);

        WGPUBindGroupDescriptor groupDescriptor = default;
        t.Size<WGPUBindGroupDescriptor>("WGPUBindGroupDescriptor");
        t.Offset("WGPUBindGroupDescriptor_layout", &groupDescriptor, &groupDescriptor.Layout);
        t.Offset("WGPUBindGroupDescriptor_entryCount", &groupDescriptor, &groupDescriptor.EntryCount);
        t.Offset("WGPUBindGroupDescriptor_entries", &groupDescriptor, &groupDescriptor.Entries);

        WGPUPipelineLayoutDescriptor pipelineLayout = default;
        t.Size<WGPUPipelineLayoutDescriptor>("WGPUPipelineLayoutDescriptor");
        t.Offset("WGPUPipelineLayoutDescriptor_bindGroupLayoutCount", &pipelineLayout, &pipelineLayout.BindGroupLayoutCount);
        t.Offset("WGPUPipelineLayoutDescriptor_bindGroupLayouts", &pipelineLayout, &pipelineLayout.BindGroupLayouts);
        t.Offset("WGPUPipelineLayoutDescriptor_immediateSize", &pipelineLayout, &pipelineLayout.ImmediateSize);

        WGPUVertexState vertex = default;
        t.Size<WGPUVertexState>("WGPUVertexState");
        t.Offset("WGPUVertexState_module", &vertex, &vertex.Module);
        t.Offset("WGPUVertexState_entryPoint", &vertex, &vertex.EntryPoint);
        t.Offset("WGPUVertexState_constantCount", &vertex, &vertex.ConstantCount);
        t.Offset("WGPUVertexState_bufferCount", &vertex, &vertex.BufferCount);
        t.Offset("WGPUVertexState_buffers", &vertex, &vertex.Buffers);

        WGPUPrimitiveState primitive = default;
        t.Size<WGPUPrimitiveState>("WGPUPrimitiveState");
        t.Offset("WGPUPrimitiveState_topology", &primitive, &primitive.Topology);
        t.Offset("WGPUPrimitiveState_stripIndexFormat", &primitive, &primitive.StripIndexFormat);
        t.Offset("WGPUPrimitiveState_frontFace", &primitive, &primitive.FrontFace);
        t.Offset("WGPUPrimitiveState_cullMode", &primitive, &primitive.CullMode);
        t.Offset("WGPUPrimitiveState_unclippedDepth", &primitive, &primitive.UnclippedDepth);

        WGPUMultisampleState multisample = default;
        t.Size<WGPUMultisampleState>("WGPUMultisampleState");
        t.Offset("WGPUMultisampleState_count", &multisample, &multisample.Count);
        t.Offset("WGPUMultisampleState_mask", &multisample, &multisample.Mask);
        t.Offset("WGPUMultisampleState_alphaToCoverageEnabled", &multisample, &multisample.AlphaToCoverageEnabled);

        t.Size<WGPUBlendComponent>("WGPUBlendComponent");
        WGPUBlendState blend = default;
        t.Size<WGPUBlendState>("WGPUBlendState");
        t.Offset("WGPUBlendState_alpha", &blend, &blend.Alpha);

        WGPUColorTargetState target = default;
        t.Size<WGPUColorTargetState>("WGPUColorTargetState");
        t.Offset("WGPUColorTargetState_format", &target, &target.Format);
        t.Offset("WGPUColorTargetState_blend", &target, &target.Blend);
        t.Offset("WGPUColorTargetState_writeMask", &target, &target.WriteMask);

        WGPUFragmentState fragment = default;
        t.Size<WGPUFragmentState>("WGPUFragmentState");
        t.Offset("WGPUFragmentState_entryPoint", &fragment, &fragment.EntryPoint);
        t.Offset("WGPUFragmentState_targetCount", &fragment, &fragment.TargetCount);
        t.Offset("WGPUFragmentState_targets", &fragment, &fragment.Targets);

        WGPURenderPipelineDescriptor pipeline = default;
        t.Size<WGPURenderPipelineDescriptor>("WGPURenderPipelineDescriptor");
        t.Offset("WGPURenderPipelineDescriptor_layout", &pipeline, &pipeline.Layout);
        t.Offset("WGPURenderPipelineDescriptor_vertex", &pipeline, &pipeline.Vertex);
        t.Offset("WGPURenderPipelineDescriptor_primitive", &pipeline, &pipeline.Primitive);
        t.Offset("WGPURenderPipelineDescriptor_depthStencil", &pipeline, &pipeline.DepthStencil);
        t.Offset("WGPURenderPipelineDescriptor_multisample", &pipeline, &pipeline.Multisample);
        t.Offset("WGPURenderPipelineDescriptor_fragment", &pipeline, &pipeline.Fragment);

        t.Size<WGPUColor>("WGPUColor");
        WGPURenderPassColorAttachment attachment = default;
        t.Size<WGPURenderPassColorAttachment>("WGPURenderPassColorAttachment");
        t.Offset("WGPURenderPassColorAttachment_view", &attachment, &attachment.View);
        t.Offset("WGPURenderPassColorAttachment_depthSlice", &attachment, &attachment.DepthSlice);
        t.Offset("WGPURenderPassColorAttachment_resolveTarget", &attachment, &attachment.ResolveTarget);
        t.Offset("WGPURenderPassColorAttachment_loadOp", &attachment, &attachment.LoadOp);
        t.Offset("WGPURenderPassColorAttachment_storeOp", &attachment, &attachment.StoreOp);
        t.Offset("WGPURenderPassColorAttachment_clearValue", &attachment, &attachment.ClearValue);

        WGPURenderPassDescriptor pass = default;
        t.Size<WGPURenderPassDescriptor>("WGPURenderPassDescriptor");
        t.Offset("WGPURenderPassDescriptor_colorAttachmentCount", &pass, &pass.ColorAttachmentCount);
        t.Offset("WGPURenderPassDescriptor_colorAttachments", &pass, &pass.ColorAttachments);
        t.Offset("WGPURenderPassDescriptor_depthStencilAttachment", &pass, &pass.DepthStencilAttachment);
        t.Offset("WGPURenderPassDescriptor_occlusionQuerySet", &pass, &pass.OcclusionQuerySet);
        t.Offset("WGPURenderPassDescriptor_timestampWrites", &pass, &pass.TimestampWrites);

        WGPUTexelCopyTextureInfo copyTexture = default;
        t.Size<WGPUTexelCopyTextureInfo>("WGPUTexelCopyTextureInfo");
        t.Offset("WGPUTexelCopyTextureInfo_mipLevel", &copyTexture, &copyTexture.MipLevel);
        t.Offset("WGPUTexelCopyTextureInfo_origin", &copyTexture, &copyTexture.Origin);
        t.Offset("WGPUTexelCopyTextureInfo_aspect", &copyTexture, &copyTexture.Aspect);
        WGPUTexelCopyBufferLayout copyLayout = default;
        t.Size<WGPUTexelCopyBufferLayout>("WGPUTexelCopyBufferLayout");
        t.Offset("WGPUTexelCopyBufferLayout_bytesPerRow", &copyLayout, &copyLayout.BytesPerRow);
        t.Offset("WGPUTexelCopyBufferLayout_rowsPerImage", &copyLayout, &copyLayout.RowsPerImage);
        WGPUTexelCopyBufferInfo copyBuffer = default;
        t.Size<WGPUTexelCopyBufferInfo>("WGPUTexelCopyBufferInfo");
        t.Offset("WGPUTexelCopyBufferInfo_buffer", &copyBuffer, &copyBuffer.Buffer);

        WGPUBufferMapCallbackInfo map = default;
        t.Size<WGPUBufferMapCallbackInfo>("WGPUBufferMapCallbackInfo");
        t.Offset("WGPUBufferMapCallbackInfo_callback", &map, &map.Callback);

        t.Size<WGPUSurfaceDescriptor>("WGPUSurfaceDescriptor");
        WGPUSurfaceSourceWaylandSurface wayland = default;
        t.Size<WGPUSurfaceSourceWaylandSurface>("WGPUSurfaceSourceWaylandSurface");
        t.Offset("WGPUSurfaceSourceWaylandSurface_display", &wayland, &wayland.Display);
        t.Offset("WGPUSurfaceSourceWaylandSurface_surface", &wayland, &wayland.Surface);
        WGPUSurfaceSourceXlibWindow xlib = default;
        t.Size<WGPUSurfaceSourceXlibWindow>("WGPUSurfaceSourceXlibWindow");
        t.Offset("WGPUSurfaceSourceXlibWindow_display", &xlib, &xlib.Display);
        t.Offset("WGPUSurfaceSourceXlibWindow_window", &xlib, &xlib.Window);
        WGPUSurfaceSourceXCBWindow xcb = default;
        t.Size<WGPUSurfaceSourceXCBWindow>("WGPUSurfaceSourceXCBWindow");
        t.Offset("WGPUSurfaceSourceXCBWindow_connection", &xcb, &xcb.Connection);
        t.Offset("WGPUSurfaceSourceXCBWindow_window", &xcb, &xcb.Window);
        WGPUSurfaceSourceAndroidNativeWindow android = default;
        t.Size<WGPUSurfaceSourceAndroidNativeWindow>("WGPUSurfaceSourceAndroidNativeWindow");
        t.Offset("WGPUSurfaceSourceAndroidNativeWindow_window", &android, &android.Window);

        WGPUSurfaceConfiguration configuration = default;
        t.Size<WGPUSurfaceConfiguration>("WGPUSurfaceConfiguration");
        t.Offset("WGPUSurfaceConfiguration_device", &configuration, &configuration.Device);
        t.Offset("WGPUSurfaceConfiguration_format", &configuration, &configuration.Format);
        t.Offset("WGPUSurfaceConfiguration_usage", &configuration, &configuration.Usage);
        t.Offset("WGPUSurfaceConfiguration_width", &configuration, &configuration.Width);
        t.Offset("WGPUSurfaceConfiguration_height", &configuration, &configuration.Height);
        t.Offset("WGPUSurfaceConfiguration_viewFormatCount", &configuration, &configuration.ViewFormatCount);
        t.Offset("WGPUSurfaceConfiguration_viewFormats", &configuration, &configuration.ViewFormats);
        t.Offset("WGPUSurfaceConfiguration_alphaMode", &configuration, &configuration.AlphaMode);
        t.Offset("WGPUSurfaceConfiguration_presentMode", &configuration, &configuration.PresentMode);

        WGPUSurfaceCapabilities capabilities = default;
        t.Size<WGPUSurfaceCapabilities>("WGPUSurfaceCapabilities");
        t.Offset("WGPUSurfaceCapabilities_usages", &capabilities, &capabilities.Usages);
        t.Offset("WGPUSurfaceCapabilities_formatCount", &capabilities, &capabilities.FormatCount);
        t.Offset("WGPUSurfaceCapabilities_formats", &capabilities, &capabilities.Formats);
        t.Offset("WGPUSurfaceCapabilities_presentModeCount", &capabilities, &capabilities.PresentModeCount);
        t.Offset("WGPUSurfaceCapabilities_presentModes", &capabilities, &capabilities.PresentModes);
        t.Offset("WGPUSurfaceCapabilities_alphaModeCount", &capabilities, &capabilities.AlphaModeCount);
        t.Offset("WGPUSurfaceCapabilities_alphaModes", &capabilities, &capabilities.AlphaModes);

        WGPUSurfaceTexture surfaceTexture = default;
        t.Size<WGPUSurfaceTexture>("WGPUSurfaceTexture");
        t.Offset("WGPUSurfaceTexture_texture", &surfaceTexture, &surfaceTexture.Texture);
        t.Offset("WGPUSurfaceTexture_status", &surfaceTexture, &surfaceTexture.Status);
        t.Size<WGPUFuture>("WGPUFuture");

        t.Const("WGPUSType_ShaderSourceWGSL", (long)WGPUSType.ShaderSourceWGSL);
        t.Const("WGPUSType_SurfaceSourceXlibWindow", (long)WGPUSType.SurfaceSourceXlibWindow);
        t.Const("WGPUSType_SurfaceSourceWaylandSurface", (long)WGPUSType.SurfaceSourceWaylandSurface);
        t.Const("WGPUSType_SurfaceSourceAndroidNativeWindow", (long)WGPUSType.SurfaceSourceAndroidNativeWindow);
        t.Const("WGPUSType_SurfaceSourceXCBWindow", (long)WGPUSType.SurfaceSourceXCBWindow);
        t.Const("WGPUSType_InstanceExtras", (long)WGPUSType.InstanceExtras);
        t.Const("WGPUBackendType_Vulkan", (long)WGPUBackendType.Vulkan);
        t.Const("WGPUBackendType_OpenGL", (long)WGPUBackendType.OpenGL);
        t.Const("WGPUBackendType_OpenGLES", (long)WGPUBackendType.OpenGLES);
        t.Const("WGPUAdapterType_CPU", (long)WGPUAdapterType.CPU);
        t.Const("WGPUCallbackMode_AllowProcessEvents", (long)WGPUCallbackMode.AllowProcessEvents);
        t.Const("WGPUCallbackMode_AllowSpontaneous", (long)WGPUCallbackMode.AllowSpontaneous);
        t.Const("WGPURequestAdapterStatus_Success", (long)WGPURequestAdapterStatus.Success);
        t.Const("WGPURequestDeviceStatus_Success", (long)WGPURequestDeviceStatus.Success);
        t.Const("WGPUStatus_Success", (long)WGPUStatus.Success);
        t.Const("WGPUDeviceLostReason_Destroyed", (long)WGPUDeviceLostReason.Destroyed);
        t.Const("WGPUDeviceLostReason_CallbackCancelled", (long)WGPUDeviceLostReason.CallbackCancelled);
        t.Const("WGPUMapAsyncStatus_Success", (long)WGPUMapAsyncStatus.Success);
        t.Const("WGPUBufferBindingType_Uniform", (long)WGPUBufferBindingType.Uniform);
        t.Const("WGPUBufferBindingType_ReadOnlyStorage", (long)WGPUBufferBindingType.ReadOnlyStorage);
        t.Const("WGPUTextureSampleType_UnfilterableFloat", (long)WGPUTextureSampleType.UnfilterableFloat);
        t.Const("WGPUTextureSampleType_Uint", (long)WGPUTextureSampleType.Uint);
        t.Const("WGPUTextureViewDimension_2D", (long)WGPUTextureViewDimension.D2);
        t.Const("WGPUTextureDimension_2D", (long)WGPUTextureDimension.D2);
        t.Const("WGPUTextureAspect_All", (long)WGPUTextureAspect.All);
        t.Const("WGPUTextureFormat_R8Unorm", (long)WGPUTextureFormat.R8Unorm);
        t.Const("WGPUTextureFormat_RGBA8Unorm", (long)WGPUTextureFormat.RGBA8Unorm);
        t.Const("WGPUTextureFormat_BGRA8Unorm", (long)WGPUTextureFormat.BGRA8Unorm);
        t.Const("WGPUTextureFormat_RGBA32Uint", (long)WGPUTextureFormat.RGBA32Uint);
        t.Const("WGPUPrimitiveTopology_TriangleStrip", (long)WGPUPrimitiveTopology.TriangleStrip);
        t.Const("WGPUFrontFace_CCW", (long)WGPUFrontFace.CCW);
        t.Const("WGPUCullMode_None", (long)WGPUCullMode.None);
        t.Const("WGPUBlendOperation_Add", (long)WGPUBlendOperation.Add);
        t.Const("WGPUBlendFactor_One", (long)WGPUBlendFactor.One);
        t.Const("WGPUBlendFactor_OneMinusSrcAlpha", (long)WGPUBlendFactor.OneMinusSrcAlpha);
        t.Const("WGPULoadOp_Clear", (long)WGPULoadOp.Clear);
        t.Const("WGPUStoreOp_Store", (long)WGPUStoreOp.Store);
        t.Const("WGPUCompositeAlphaMode_Auto", (long)WGPUCompositeAlphaMode.Auto);
        t.Const("WGPUCompositeAlphaMode_Opaque", (long)WGPUCompositeAlphaMode.Opaque);
        t.Const("WGPUPresentMode_Fifo", (long)WGPUPresentMode.Fifo);
        t.Const("WGPUPresentMode_FifoRelaxed", (long)WGPUPresentMode.FifoRelaxed);
        t.Const("WGPUPresentMode_Immediate", (long)WGPUPresentMode.Immediate);
        t.Const("WGPUPresentMode_Mailbox", (long)WGPUPresentMode.Mailbox);
        t.Const("WGPUSurfaceGetCurrentTextureStatus_SuccessOptimal", (long)WGPUSurfaceGetCurrentTextureStatus.SuccessOptimal);
        t.Const("WGPUSurfaceGetCurrentTextureStatus_SuccessSuboptimal", (long)WGPUSurfaceGetCurrentTextureStatus.SuccessSuboptimal);
        t.Const("WGPUSurfaceGetCurrentTextureStatus_Timeout", (long)WGPUSurfaceGetCurrentTextureStatus.Timeout);
        t.Const("WGPUSurfaceGetCurrentTextureStatus_Outdated", (long)WGPUSurfaceGetCurrentTextureStatus.Outdated);
        t.Const("WGPUSurfaceGetCurrentTextureStatus_Lost", (long)WGPUSurfaceGetCurrentTextureStatus.Lost);
        t.Const("WGPUSurfaceGetCurrentTextureStatus_Error", (long)WGPUSurfaceGetCurrentTextureStatus.Error);
        t.Const("WGPUBufferUsage_MapRead", (long)WGPUBufferUsage.MapRead);
        t.Const("WGPUBufferUsage_CopyDst", (long)WGPUBufferUsage.CopyDst);
        t.Const("WGPUBufferUsage_Uniform", (long)WGPUBufferUsage.Uniform);
        t.Const("WGPUBufferUsage_Storage", (long)WGPUBufferUsage.Storage);
        t.Const("WGPUTextureUsage_CopySrc", (long)WGPUTextureUsage.CopySrc);
        t.Const("WGPUTextureUsage_CopyDst", (long)WGPUTextureUsage.CopyDst);
        t.Const("WGPUTextureUsage_TextureBinding", (long)WGPUTextureUsage.TextureBinding);
        t.Const("WGPUTextureUsage_RenderAttachment", (long)WGPUTextureUsage.RenderAttachment);
        t.Const("WGPUShaderStage_Vertex", (long)WGPUShaderStage.Vertex);
        t.Const("WGPUShaderStage_Fragment", (long)WGPUShaderStage.Fragment);
        t.Const("WGPUColorWriteMask_All", (long)WGPUColorWriteMask.All);
        t.Const("WGPUMapMode_Read", (long)WGPUMapMode.Read);
        t.Const("WGPUInstanceBackend_Vulkan", (long)WGPUInstanceBackend.Vulkan);
        t.Const("WGPUInstanceBackend_GL", (long)WGPUInstanceBackend.GL);
        t.Const("WGPULogLevel_Error", (long)WGPULogLevel.Error);
        t.Const("WGPULogLevel_Trace", (long)WGPULogLevel.Trace);
        t.Const("WGPUNativeDisplayHandleType_Xlib", (long)WGPUNativeDisplayHandleType.Xlib);
        t.Const("WGPUNativeDisplayHandleType_Xcb", (long)WGPUNativeDisplayHandleType.Xcb);
        t.Const("WGPUNativeDisplayHandleType_Wayland", (long)WGPUNativeDisplayHandleType.Wayland);
        t.Const("WGPU_COPY_STRIDE_UNDEFINED", Fuju.Wgpu.Interop.WebGpu.CopyStrideUndefined);
        t.Const("WGPULoadOp_Load", (long)WGPULoadOp.Load);
        t.Const("WGPUTextureSampleType_Float", (long)WGPUTextureSampleType.Float);
        t.Const("WGPUSamplerBindingType_Filtering", (long)WGPUSamplerBindingType.Filtering);
        t.Const("WGPUAddressMode_ClampToEdge", (long)WGPUAddressMode.ClampToEdge);
        t.Const("WGPUFilterMode_Linear", (long)WGPUFilterMode.Linear);
        t.Const("WGPUMipmapFilterMode_Linear", (long)WGPUMipmapFilterMode.Linear);
        t.Const("WGPUCompareFunction_Undefined", (long)WGPUCompareFunction.Undefined);
        t.Const("WGPU_MIP_LEVEL_COUNT_UNDEFINED", Fuju.Wgpu.Interop.WebGpu.MipLevelCountUndefined);
        t.Const("WGPU_ARRAY_LAYER_COUNT_UNDEFINED", Fuju.Wgpu.Interop.WebGpu.ArrayLayerCountUndefined);
        t.Const("WGPU_DEPTH_SLICE_UNDEFINED", Fuju.Wgpu.Interop.WebGpu.DepthSliceUndefined);
    }

    static partial void WaylandDeclarations(Table t);

    static partial void X11Declarations(Table t);

    static partial void HarfRustDeclarations(Table t);

    static partial void XkbDeclarations(Table t);

    private static void Wayland(Table t) => WaylandDeclarations(t);

    private static void X11(Table t) => X11Declarations(t);

    private static void Xkb(Table t) => XkbDeclarations(t);
}
