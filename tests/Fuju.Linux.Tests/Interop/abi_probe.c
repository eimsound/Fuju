// Prints, from the C headers, what the hand-written C# bindings of Fuju.Linux assume: the size of every struct, the
// offset of every field and the value of every constant, one "key value" line each. Built and run by
// Interop/AbiProbe.targets; Interop/AbiTests.cs computes the same keys from the C# declarations and compares.
//
// Keys: sizeof_<type>, offsetof_<type>_<field> (nested fields joined with '_'), const_<name>.
#define _GNU_SOURCE
#include <stddef.h>
#include <stdio.h>

#include <dlfcn.h>
#include <fcntl.h>
#include <errno.h>
#include <poll.h>
#include <sys/eventfd.h>
#include <sys/mman.h>
#include <sys/timerfd.h>
#include <time.h>

#include <xcb/xcb.h>
#include <xcb/xinput.h>
#include <xcb/xkb.h>
#include <xcb/sync.h>
#include <xcb/present.h>
#include <X11/Xlib-xcb.h>

#include "webgpu.h"
#include "wgpu.h"
#include "hr.h"
#include "hr-paint.h"

#define SIZE(T) printf("sizeof_%s %zu\n", #T, sizeof(T))
#define SIZEN(T, NAME) printf("sizeof_%s %zu\n", NAME, sizeof(T))
#define OFFN(T, F, NAME) printf("offsetof_%s_%s %zu\n", NAME, #F, offsetof(T, F))
#define OFF(T, F) printf("offsetof_%s_%s %zu\n", #T, #F, offsetof(T, F))
#define OFF2(T, F, NAME) printf("offsetof_%s_%s %zu\n", #T, NAME, offsetof(T, F))
#define CONST(N) printf("const_%s %lld\n", #N, (long long)(N))

static void libc(void)
{
    SIZEN(struct pollfd, "pollfd");
    OFFN(struct pollfd, events, "pollfd");
    OFFN(struct pollfd, revents, "pollfd");
    SIZEN(struct timespec, "timespec");
    OFFN(struct timespec, tv_nsec, "timespec");
    SIZEN(struct itimerspec, "itimerspec");
    OFFN(struct itimerspec, it_value, "itimerspec");
    CONST(POLLIN); CONST(POLLOUT); CONST(POLLERR); CONST(POLLHUP); CONST(POLLNVAL);
    CONST(EINTR); CONST(EAGAIN); CONST(EPIPE);
    CONST(O_NONBLOCK); CONST(O_CLOEXEC); CONST(F_GETFL); CONST(F_SETFL);
    CONST(EFD_CLOEXEC); CONST(EFD_NONBLOCK);
    CONST(CLOCK_MONOTONIC); CONST(TFD_CLOEXEC); CONST(TFD_NONBLOCK); CONST(TFD_TIMER_ABSTIME);
    CONST(PROT_READ); CONST(PROT_WRITE); CONST(MAP_SHARED); CONST(MAP_PRIVATE);
    CONST(MFD_CLOEXEC); CONST(MFD_ALLOW_SEALING);
    CONST(RTLD_LAZY); CONST(RTLD_NOW); CONST(RTLD_LOCAL);
}

static void webgpu(void)
{
    SIZE(WGPUStringView);
    SIZE(WGPUChainedStruct);
    OFF(WGPUChainedStruct, sType);
    SIZE(WGPUInstanceDescriptor);
    OFF(WGPUInstanceDescriptor, requiredLimits);
    SIZE(WGPUInstanceExtras);
    OFF(WGPUInstanceExtras, backends);
    OFF(WGPUInstanceExtras, flags);
    OFF(WGPUInstanceExtras, dx12ShaderCompiler);
    OFF(WGPUInstanceExtras, gles3MinorVersion);
    OFF(WGPUInstanceExtras, glFenceBehaviour);
    OFF(WGPUInstanceExtras, dxcPath);
    OFF(WGPUInstanceExtras, dxcMaxShaderModel);
    OFF(WGPUInstanceExtras, dx12PresentationSystem);
    OFF(WGPUInstanceExtras, budgetForDeviceCreation);
    OFF(WGPUInstanceExtras, budgetForDeviceLoss);
    OFF(WGPUInstanceExtras, displayHandle);
    SIZE(WGPUNativeDisplayHandle);
    OFF2(WGPUNativeDisplayHandle, data.xlib.display, "display");
    OFF2(WGPUNativeDisplayHandle, data.xlib.screen, "screen");
    OFF2(WGPUNativeDisplayHandle, data.xcb.connection, "xcb_connection");
    OFF2(WGPUNativeDisplayHandle, data.xcb.screen, "xcb_screen");
    OFF2(WGPUNativeDisplayHandle, data.wayland.display, "wayland_display");
    SIZE(WGPURequestAdapterOptions);
    OFF(WGPURequestAdapterOptions, featureLevel);
    OFF(WGPURequestAdapterOptions, powerPreference);
    OFF(WGPURequestAdapterOptions, forceFallbackAdapter);
    OFF(WGPURequestAdapterOptions, backendType);
    OFF(WGPURequestAdapterOptions, compatibleSurface);
    SIZE(WGPURequestAdapterCallbackInfo);
    OFF(WGPURequestAdapterCallbackInfo, mode);
    OFF(WGPURequestAdapterCallbackInfo, callback);
    OFF(WGPURequestAdapterCallbackInfo, userdata1);
    OFF(WGPURequestAdapterCallbackInfo, userdata2);
    SIZE(WGPURequestDeviceCallbackInfo);
    OFF(WGPURequestDeviceCallbackInfo, callback);
    SIZE(WGPUAdapterInfo);
    OFF(WGPUAdapterInfo, vendor);
    OFF(WGPUAdapterInfo, architecture);
    OFF(WGPUAdapterInfo, device);
    OFF(WGPUAdapterInfo, description);
    OFF(WGPUAdapterInfo, backendType);
    OFF(WGPUAdapterInfo, adapterType);
    OFF(WGPUAdapterInfo, vendorID);
    OFF(WGPUAdapterInfo, deviceID);
    OFF(WGPUAdapterInfo, subgroupMaxSize);
    SIZE(WGPULimits);
    OFF(WGPULimits, maxTextureDimension2D);
    OFF(WGPULimits, maxStorageBuffersPerShaderStage);
    OFF(WGPULimits, maxUniformBufferBindingSize);
    OFF(WGPULimits, maxStorageBufferBindingSize);
    OFF(WGPULimits, minUniformBufferOffsetAlignment);
    OFF(WGPULimits, maxBufferSize);
    OFF(WGPULimits, maxVertexAttributes);
    OFF(WGPULimits, maxImmediateSize);
    SIZE(WGPUQueueDescriptor);
    SIZE(WGPUDeviceLostCallbackInfo);
    OFF(WGPUDeviceLostCallbackInfo, callback);
    SIZE(WGPUUncapturedErrorCallbackInfo);
    OFF(WGPUUncapturedErrorCallbackInfo, callback);
    OFF(WGPUUncapturedErrorCallbackInfo, userdata1);
    SIZE(WGPUDeviceDescriptor);
    OFF(WGPUDeviceDescriptor, label);
    OFF(WGPUDeviceDescriptor, requiredFeatureCount);
    OFF(WGPUDeviceDescriptor, requiredLimits);
    OFF(WGPUDeviceDescriptor, defaultQueue);
    OFF(WGPUDeviceDescriptor, deviceLostCallbackInfo);
    OFF(WGPUDeviceDescriptor, uncapturedErrorCallbackInfo);
    SIZE(WGPUBufferDescriptor);
    OFF(WGPUBufferDescriptor, usage);
    OFF(WGPUBufferDescriptor, size);
    OFF(WGPUBufferDescriptor, mappedAtCreation);
    SIZE(WGPUExtent3D);
    SIZE(WGPUOrigin3D);
    SIZE(WGPUTextureDescriptor);
    OFF(WGPUTextureDescriptor, usage);
    OFF(WGPUTextureDescriptor, dimension);
    OFF(WGPUTextureDescriptor, size);
    OFF(WGPUTextureDescriptor, format);
    OFF(WGPUTextureDescriptor, mipLevelCount);
    OFF(WGPUTextureDescriptor, sampleCount);
    OFF(WGPUTextureDescriptor, viewFormats);
    SIZE(WGPUShaderModuleDescriptor);
    SIZE(WGPUShaderSourceWGSL);
    OFF(WGPUShaderSourceWGSL, code);
    SIZE(WGPUBufferBindingLayout);
    OFF(WGPUBufferBindingLayout, type);
    OFF(WGPUBufferBindingLayout, minBindingSize);
    OFF(WGPUBufferBindingLayout, hasDynamicOffset);
    SIZE(WGPUSamplerBindingLayout);
    OFF(WGPUSamplerBindingLayout, type);
    SIZE(WGPUTextureViewDescriptor);
    OFF(WGPUTextureViewDescriptor, label);
    OFF(WGPUTextureViewDescriptor, format);
    OFF(WGPUTextureViewDescriptor, dimension);
    OFF(WGPUTextureViewDescriptor, baseMipLevel);
    OFF(WGPUTextureViewDescriptor, mipLevelCount);
    OFF(WGPUTextureViewDescriptor, baseArrayLayer);
    OFF(WGPUTextureViewDescriptor, arrayLayerCount);
    OFF(WGPUTextureViewDescriptor, aspect);
    OFF(WGPUTextureViewDescriptor, usage);
    SIZE(WGPUSamplerDescriptor);
    OFF(WGPUSamplerDescriptor, label);
    OFF(WGPUSamplerDescriptor, addressModeU);
    OFF(WGPUSamplerDescriptor, addressModeV);
    OFF(WGPUSamplerDescriptor, addressModeW);
    OFF(WGPUSamplerDescriptor, magFilter);
    OFF(WGPUSamplerDescriptor, minFilter);
    OFF(WGPUSamplerDescriptor, mipmapFilter);
    OFF(WGPUSamplerDescriptor, lodMinClamp);
    OFF(WGPUSamplerDescriptor, lodMaxClamp);
    OFF(WGPUSamplerDescriptor, compare);
    OFF(WGPUSamplerDescriptor, maxAnisotropy);
    SIZE(WGPUSampler);
    SIZE(WGPUTextureBindingLayout);
    OFF(WGPUTextureBindingLayout, sampleType);
    OFF(WGPUTextureBindingLayout, viewDimension);
    OFF(WGPUTextureBindingLayout, multisampled);
    SIZE(WGPUStorageTextureBindingLayout);
    SIZE(WGPUBindGroupLayoutEntry);
    OFF(WGPUBindGroupLayoutEntry, binding);
    OFF(WGPUBindGroupLayoutEntry, visibility);
    OFF(WGPUBindGroupLayoutEntry, bindingArraySize);
    OFF(WGPUBindGroupLayoutEntry, buffer);
    OFF(WGPUBindGroupLayoutEntry, sampler);
    OFF(WGPUBindGroupLayoutEntry, texture);
    OFF(WGPUBindGroupLayoutEntry, storageTexture);
    SIZE(WGPUBindGroupLayoutDescriptor);
    OFF(WGPUBindGroupLayoutDescriptor, entryCount);
    OFF(WGPUBindGroupLayoutDescriptor, entries);
    SIZE(WGPUBindGroupEntry);
    OFF(WGPUBindGroupEntry, binding);
    OFF(WGPUBindGroupEntry, buffer);
    OFF(WGPUBindGroupEntry, offset);
    OFF(WGPUBindGroupEntry, size);
    OFF(WGPUBindGroupEntry, sampler);
    OFF(WGPUBindGroupEntry, textureView);
    SIZE(WGPUBindGroupDescriptor);
    OFF(WGPUBindGroupDescriptor, layout);
    OFF(WGPUBindGroupDescriptor, entryCount);
    OFF(WGPUBindGroupDescriptor, entries);
    SIZE(WGPUPipelineLayoutDescriptor);
    OFF(WGPUPipelineLayoutDescriptor, bindGroupLayoutCount);
    OFF(WGPUPipelineLayoutDescriptor, bindGroupLayouts);
    OFF(WGPUPipelineLayoutDescriptor, immediateSize);
    SIZE(WGPUVertexState);
    OFF(WGPUVertexState, module);
    OFF(WGPUVertexState, entryPoint);
    OFF(WGPUVertexState, constantCount);
    OFF(WGPUVertexState, bufferCount);
    OFF(WGPUVertexState, buffers);
    SIZE(WGPUPrimitiveState);
    OFF(WGPUPrimitiveState, topology);
    OFF(WGPUPrimitiveState, stripIndexFormat);
    OFF(WGPUPrimitiveState, frontFace);
    OFF(WGPUPrimitiveState, cullMode);
    OFF(WGPUPrimitiveState, unclippedDepth);
    SIZE(WGPUMultisampleState);
    OFF(WGPUMultisampleState, count);
    OFF(WGPUMultisampleState, mask);
    OFF(WGPUMultisampleState, alphaToCoverageEnabled);
    SIZE(WGPUBlendComponent);
    SIZE(WGPUBlendState);
    OFF(WGPUBlendState, alpha);
    SIZE(WGPUColorTargetState);
    OFF(WGPUColorTargetState, format);
    OFF(WGPUColorTargetState, blend);
    OFF(WGPUColorTargetState, writeMask);
    SIZE(WGPUFragmentState);
    OFF(WGPUFragmentState, entryPoint);
    OFF(WGPUFragmentState, targetCount);
    OFF(WGPUFragmentState, targets);
    SIZE(WGPURenderPipelineDescriptor);
    OFF(WGPURenderPipelineDescriptor, layout);
    OFF(WGPURenderPipelineDescriptor, vertex);
    OFF(WGPURenderPipelineDescriptor, primitive);
    OFF(WGPURenderPipelineDescriptor, depthStencil);
    OFF(WGPURenderPipelineDescriptor, multisample);
    OFF(WGPURenderPipelineDescriptor, fragment);
    SIZE(WGPUColor);
    SIZE(WGPURenderPassColorAttachment);
    OFF(WGPURenderPassColorAttachment, view);
    OFF(WGPURenderPassColorAttachment, depthSlice);
    OFF(WGPURenderPassColorAttachment, resolveTarget);
    OFF(WGPURenderPassColorAttachment, loadOp);
    OFF(WGPURenderPassColorAttachment, storeOp);
    OFF(WGPURenderPassColorAttachment, clearValue);
    SIZE(WGPURenderPassDescriptor);
    OFF(WGPURenderPassDescriptor, colorAttachmentCount);
    OFF(WGPURenderPassDescriptor, colorAttachments);
    OFF(WGPURenderPassDescriptor, depthStencilAttachment);
    OFF(WGPURenderPassDescriptor, occlusionQuerySet);
    OFF(WGPURenderPassDescriptor, timestampWrites);
    SIZE(WGPUTexelCopyTextureInfo);
    OFF(WGPUTexelCopyTextureInfo, mipLevel);
    OFF(WGPUTexelCopyTextureInfo, origin);
    OFF(WGPUTexelCopyTextureInfo, aspect);
    SIZE(WGPUTexelCopyBufferLayout);
    OFF(WGPUTexelCopyBufferLayout, bytesPerRow);
    OFF(WGPUTexelCopyBufferLayout, rowsPerImage);
    SIZE(WGPUTexelCopyBufferInfo);
    OFF(WGPUTexelCopyBufferInfo, buffer);
    SIZE(WGPUBufferMapCallbackInfo);
    OFF(WGPUBufferMapCallbackInfo, callback);
    SIZE(WGPUSurfaceDescriptor);
    SIZE(WGPUSurfaceSourceWaylandSurface);
    OFF(WGPUSurfaceSourceWaylandSurface, display);
    OFF(WGPUSurfaceSourceWaylandSurface, surface);
    SIZE(WGPUSurfaceSourceXlibWindow);
    OFF(WGPUSurfaceSourceXlibWindow, display);
    OFF(WGPUSurfaceSourceXlibWindow, window);
    SIZE(WGPUSurfaceSourceXCBWindow);
    OFF(WGPUSurfaceSourceXCBWindow, connection);
    OFF(WGPUSurfaceSourceXCBWindow, window);
    SIZE(WGPUSurfaceSourceAndroidNativeWindow);
    OFF(WGPUSurfaceSourceAndroidNativeWindow, window);
    SIZE(WGPUSurfaceConfiguration);
    OFF(WGPUSurfaceConfiguration, device);
    OFF(WGPUSurfaceConfiguration, format);
    OFF(WGPUSurfaceConfiguration, usage);
    OFF(WGPUSurfaceConfiguration, width);
    OFF(WGPUSurfaceConfiguration, height);
    OFF(WGPUSurfaceConfiguration, viewFormatCount);
    OFF(WGPUSurfaceConfiguration, viewFormats);
    OFF(WGPUSurfaceConfiguration, alphaMode);
    OFF(WGPUSurfaceConfiguration, presentMode);
    SIZE(WGPUSurfaceCapabilities);
    OFF(WGPUSurfaceCapabilities, usages);
    OFF(WGPUSurfaceCapabilities, formatCount);
    OFF(WGPUSurfaceCapabilities, formats);
    OFF(WGPUSurfaceCapabilities, presentModeCount);
    OFF(WGPUSurfaceCapabilities, presentModes);
    OFF(WGPUSurfaceCapabilities, alphaModeCount);
    OFF(WGPUSurfaceCapabilities, alphaModes);
    SIZE(WGPUSurfaceTexture);
    OFF(WGPUSurfaceTexture, texture);
    OFF(WGPUSurfaceTexture, status);
    SIZE(WGPUFuture);

    CONST(WGPUSType_ShaderSourceWGSL); CONST(WGPUSType_SurfaceSourceXlibWindow); CONST(WGPUSType_SurfaceSourceWaylandSurface);
    CONST(WGPUSType_SurfaceSourceAndroidNativeWindow); CONST(WGPUSType_SurfaceSourceXCBWindow); CONST(WGPUSType_InstanceExtras);
    CONST(WGPUBackendType_Vulkan); CONST(WGPUBackendType_OpenGL); CONST(WGPUBackendType_OpenGLES);
    CONST(WGPUAdapterType_CPU);
    CONST(WGPUCallbackMode_AllowProcessEvents); CONST(WGPUCallbackMode_AllowSpontaneous);
    CONST(WGPURequestAdapterStatus_Success); CONST(WGPURequestDeviceStatus_Success); CONST(WGPUStatus_Success);
    CONST(WGPUDeviceLostReason_Destroyed); CONST(WGPUDeviceLostReason_CallbackCancelled);
    CONST(WGPUMapAsyncStatus_Success);
    CONST(WGPUBufferBindingType_Uniform); CONST(WGPUBufferBindingType_ReadOnlyStorage);
    CONST(WGPUTextureSampleType_UnfilterableFloat); CONST(WGPUTextureSampleType_Uint);
    CONST(WGPUTextureViewDimension_2D); CONST(WGPUTextureDimension_2D); CONST(WGPUTextureAspect_All);
    CONST(WGPUTextureFormat_R8Unorm); CONST(WGPUTextureFormat_RGBA8Unorm); CONST(WGPUTextureFormat_BGRA8Unorm);
    CONST(WGPUTextureFormat_RGBA32Uint);
    CONST(WGPUPrimitiveTopology_TriangleStrip); CONST(WGPUFrontFace_CCW); CONST(WGPUCullMode_None);
    CONST(WGPUBlendOperation_Add); CONST(WGPUBlendFactor_One); CONST(WGPUBlendFactor_OneMinusSrcAlpha);
    CONST(WGPULoadOp_Clear); CONST(WGPUStoreOp_Store);
    CONST(WGPUCompositeAlphaMode_Auto); CONST(WGPUCompositeAlphaMode_Opaque);
    CONST(WGPUPresentMode_Fifo); CONST(WGPUPresentMode_FifoRelaxed); CONST(WGPUPresentMode_Immediate); CONST(WGPUPresentMode_Mailbox);
    CONST(WGPUSurfaceGetCurrentTextureStatus_SuccessOptimal); CONST(WGPUSurfaceGetCurrentTextureStatus_SuccessSuboptimal);
    CONST(WGPUSurfaceGetCurrentTextureStatus_Timeout); CONST(WGPUSurfaceGetCurrentTextureStatus_Outdated);
    CONST(WGPUSurfaceGetCurrentTextureStatus_Lost); CONST(WGPUSurfaceGetCurrentTextureStatus_Error);
    CONST(WGPUBufferUsage_MapRead); CONST(WGPUBufferUsage_CopyDst); CONST(WGPUBufferUsage_Uniform); CONST(WGPUBufferUsage_Storage);
    CONST(WGPUTextureUsage_CopySrc); CONST(WGPUTextureUsage_CopyDst); CONST(WGPUTextureUsage_TextureBinding); CONST(WGPUTextureUsage_RenderAttachment);
    CONST(WGPUShaderStage_Vertex); CONST(WGPUShaderStage_Fragment);
    CONST(WGPUColorWriteMask_All); CONST(WGPUMapMode_Read);
    CONST(WGPUInstanceBackend_Vulkan); CONST(WGPUInstanceBackend_GL);
    CONST(WGPULogLevel_Error); CONST(WGPULogLevel_Trace);
    CONST(WGPUNativeDisplayHandleType_Xlib); CONST(WGPUNativeDisplayHandleType_Xcb); CONST(WGPUNativeDisplayHandleType_Wayland);
    CONST(WGPULoadOp_Load); CONST(WGPUTextureSampleType_Float); CONST(WGPUSamplerBindingType_Filtering);
    CONST(WGPUAddressMode_ClampToEdge); CONST(WGPUFilterMode_Linear); CONST(WGPUMipmapFilterMode_Linear);
    CONST(WGPUCompareFunction_Undefined);
    CONST(WGPU_MIP_LEVEL_COUNT_UNDEFINED); CONST(WGPU_ARRAY_LAYER_COUNT_UNDEFINED);
    CONST(WGPU_COPY_STRIDE_UNDEFINED); CONST(WGPU_DEPTH_SLICE_UNDEFINED);
}


// ---- X11 (src/Fuju.Linux/X11/Interop) ----

#define XS(T, NAME) SIZEN(T, NAME)
#define XO(T, F, NAME) OFFN(T, F, NAME)

static void x11(void)
{
    XS(xcb_generic_event_t, "xcb_generic_event"); XO(xcb_generic_event_t, sequence, "xcb_generic_event"); XO(xcb_generic_event_t, full_sequence, "xcb_generic_event");
    XS(xcb_ge_generic_event_t, "xcb_ge_generic_event"); XO(xcb_ge_generic_event_t, extension, "xcb_ge_generic_event"); XO(xcb_ge_generic_event_t, length, "xcb_ge_generic_event");
    XO(xcb_ge_generic_event_t, event_type, "xcb_ge_generic_event"); XO(xcb_ge_generic_event_t, full_sequence, "xcb_ge_generic_event");
    XS(xcb_key_press_event_t, "xcb_key_press_event"); XO(xcb_key_press_event_t, detail, "xcb_key_press_event"); XO(xcb_key_press_event_t, time, "xcb_key_press_event");
    XO(xcb_key_press_event_t, root, "xcb_key_press_event"); XO(xcb_key_press_event_t, event, "xcb_key_press_event"); XO(xcb_key_press_event_t, child, "xcb_key_press_event");
    XO(xcb_key_press_event_t, root_x, "xcb_key_press_event"); XO(xcb_key_press_event_t, event_x, "xcb_key_press_event"); XO(xcb_key_press_event_t, event_y, "xcb_key_press_event");
    XO(xcb_key_press_event_t, state, "xcb_key_press_event"); XO(xcb_key_press_event_t, same_screen, "xcb_key_press_event");
    XS(xcb_focus_in_event_t, "xcb_focus_in_event"); XO(xcb_focus_in_event_t, detail, "xcb_focus_in_event"); XO(xcb_focus_in_event_t, event, "xcb_focus_in_event"); XO(xcb_focus_in_event_t, mode, "xcb_focus_in_event");
    XS(xcb_configure_notify_event_t, "xcb_configure_notify_event"); XO(xcb_configure_notify_event_t, event, "xcb_configure_notify_event"); XO(xcb_configure_notify_event_t, window, "xcb_configure_notify_event");
    XO(xcb_configure_notify_event_t, x, "xcb_configure_notify_event"); XO(xcb_configure_notify_event_t, y, "xcb_configure_notify_event");
    XO(xcb_configure_notify_event_t, width, "xcb_configure_notify_event"); XO(xcb_configure_notify_event_t, height, "xcb_configure_notify_event"); XO(xcb_configure_notify_event_t, override_redirect, "xcb_configure_notify_event");
    XS(xcb_client_message_event_t, "xcb_client_message_event"); XO(xcb_client_message_event_t, format, "xcb_client_message_event"); XO(xcb_client_message_event_t, window, "xcb_client_message_event");
    XO(xcb_client_message_event_t, type, "xcb_client_message_event"); XO(xcb_client_message_event_t, data, "xcb_client_message_event");
    XS(xcb_property_notify_event_t, "xcb_property_notify_event"); XO(xcb_property_notify_event_t, window, "xcb_property_notify_event"); XO(xcb_property_notify_event_t, atom, "xcb_property_notify_event");
    XO(xcb_property_notify_event_t, time, "xcb_property_notify_event"); XO(xcb_property_notify_event_t, state, "xcb_property_notify_event");
    XS(xcb_selection_request_event_t, "xcb_selection_request_event"); XO(xcb_selection_request_event_t, time, "xcb_selection_request_event"); XO(xcb_selection_request_event_t, owner, "xcb_selection_request_event");
    XO(xcb_selection_request_event_t, requestor, "xcb_selection_request_event"); XO(xcb_selection_request_event_t, selection, "xcb_selection_request_event");
    XO(xcb_selection_request_event_t, target, "xcb_selection_request_event"); XO(xcb_selection_request_event_t, property, "xcb_selection_request_event");
    XS(xcb_selection_notify_event_t, "xcb_selection_notify_event"); XO(xcb_selection_notify_event_t, time, "xcb_selection_notify_event"); XO(xcb_selection_notify_event_t, requestor, "xcb_selection_notify_event");
    XO(xcb_selection_notify_event_t, selection, "xcb_selection_notify_event"); XO(xcb_selection_notify_event_t, target, "xcb_selection_notify_event"); XO(xcb_selection_notify_event_t, property, "xcb_selection_notify_event");
    XS(xcb_selection_clear_event_t, "xcb_selection_clear_event"); XO(xcb_selection_clear_event_t, time, "xcb_selection_clear_event"); XO(xcb_selection_clear_event_t, owner, "xcb_selection_clear_event"); XO(xcb_selection_clear_event_t, selection, "xcb_selection_clear_event");
    XS(xcb_screen_t, "xcb_screen"); XO(xcb_screen_t, default_colormap, "xcb_screen"); XO(xcb_screen_t, white_pixel, "xcb_screen"); XO(xcb_screen_t, black_pixel, "xcb_screen");
    XO(xcb_screen_t, width_in_pixels, "xcb_screen"); XO(xcb_screen_t, height_in_pixels, "xcb_screen"); XO(xcb_screen_t, root_visual, "xcb_screen"); XO(xcb_screen_t, root_depth, "xcb_screen");
    XS(xcb_screen_iterator_t, "xcb_screen_iterator"); XO(xcb_screen_iterator_t, rem, "xcb_screen_iterator"); XO(xcb_screen_iterator_t, index, "xcb_screen_iterator");
    XS(xcb_query_extension_reply_t, "xcb_query_extension_reply"); XO(xcb_query_extension_reply_t, present, "xcb_query_extension_reply"); XO(xcb_query_extension_reply_t, major_opcode, "xcb_query_extension_reply");
    XO(xcb_query_extension_reply_t, first_event, "xcb_query_extension_reply"); XO(xcb_query_extension_reply_t, first_error, "xcb_query_extension_reply");
    XS(xcb_intern_atom_reply_t, "xcb_intern_atom_reply"); XO(xcb_intern_atom_reply_t, atom, "xcb_intern_atom_reply");
    XS(xcb_get_selection_owner_reply_t, "xcb_get_selection_owner_reply"); XO(xcb_get_selection_owner_reply_t, owner, "xcb_get_selection_owner_reply");
    XS(xcb_get_property_reply_t, "xcb_get_property_reply"); XO(xcb_get_property_reply_t, format, "xcb_get_property_reply"); XO(xcb_get_property_reply_t, type, "xcb_get_property_reply");
    XO(xcb_get_property_reply_t, bytes_after, "xcb_get_property_reply"); XO(xcb_get_property_reply_t, value_len, "xcb_get_property_reply");
    XS(xcb_generic_error_t, "xcb_generic_error"); XO(xcb_generic_error_t, error_code, "xcb_generic_error"); XO(xcb_generic_error_t, resource_id, "xcb_generic_error");
    XO(xcb_generic_error_t, minor_code, "xcb_generic_error"); XO(xcb_generic_error_t, major_code, "xcb_generic_error");
    XS(xcb_sync_int64_t, "xcb_sync_int64"); XO(xcb_sync_int64_t, lo, "xcb_sync_int64");

    XS(xcb_input_button_press_event_t, "xcb_input_button_press_event");
    XO(xcb_input_button_press_event_t, event_type, "xcb_input_button_press_event"); XO(xcb_input_button_press_event_t, deviceid, "xcb_input_button_press_event");
    XO(xcb_input_button_press_event_t, time, "xcb_input_button_press_event"); XO(xcb_input_button_press_event_t, detail, "xcb_input_button_press_event");
    XO(xcb_input_button_press_event_t, root, "xcb_input_button_press_event"); XO(xcb_input_button_press_event_t, event, "xcb_input_button_press_event");
    XO(xcb_input_button_press_event_t, child, "xcb_input_button_press_event"); XO(xcb_input_button_press_event_t, full_sequence, "xcb_input_button_press_event");
    XO(xcb_input_button_press_event_t, root_x, "xcb_input_button_press_event"); XO(xcb_input_button_press_event_t, root_y, "xcb_input_button_press_event");
    XO(xcb_input_button_press_event_t, event_x, "xcb_input_button_press_event"); XO(xcb_input_button_press_event_t, event_y, "xcb_input_button_press_event");
    XO(xcb_input_button_press_event_t, buttons_len, "xcb_input_button_press_event"); XO(xcb_input_button_press_event_t, valuators_len, "xcb_input_button_press_event");
    XO(xcb_input_button_press_event_t, sourceid, "xcb_input_button_press_event"); XO(xcb_input_button_press_event_t, flags, "xcb_input_button_press_event");
    XO(xcb_input_button_press_event_t, mods.base, "xcb_input_button_press_event"); XO(xcb_input_button_press_event_t, mods.effective, "xcb_input_button_press_event");
    XS(xcb_input_enter_event_t, "xcb_input_enter_event"); XO(xcb_input_enter_event_t, event_type, "xcb_input_enter_event"); XO(xcb_input_enter_event_t, deviceid, "xcb_input_enter_event");
    XO(xcb_input_enter_event_t, time, "xcb_input_enter_event"); XO(xcb_input_enter_event_t, sourceid, "xcb_input_enter_event"); XO(xcb_input_enter_event_t, mode, "xcb_input_enter_event");
    XO(xcb_input_enter_event_t, detail, "xcb_input_enter_event"); XO(xcb_input_enter_event_t, event, "xcb_input_enter_event");
    XO(xcb_input_enter_event_t, event_x, "xcb_input_enter_event"); XO(xcb_input_enter_event_t, event_y, "xcb_input_enter_event");
    XS(xcb_input_device_changed_event_t, "xcb_input_device_changed_event"); XO(xcb_input_device_changed_event_t, event_type, "xcb_input_device_changed_event");
    XO(xcb_input_device_changed_event_t, deviceid, "xcb_input_device_changed_event"); XO(xcb_input_device_changed_event_t, num_classes, "xcb_input_device_changed_event");
    XO(xcb_input_device_changed_event_t, sourceid, "xcb_input_device_changed_event"); XO(xcb_input_device_changed_event_t, reason, "xcb_input_device_changed_event");
    XS(xcb_input_event_mask_t, "xcb_input_event_mask"); XO(xcb_input_event_mask_t, mask_len, "xcb_input_event_mask");
    XS(xcb_input_fp3232_t, "xcb_input_fp3232"); XO(xcb_input_fp3232_t, frac, "xcb_input_fp3232");
    XS(xcb_input_xi_device_info_t, "xcb_input_xi_device_info"); XO(xcb_input_xi_device_info_t, type, "xcb_input_xi_device_info");
    XO(xcb_input_xi_device_info_t, attachment, "xcb_input_xi_device_info"); XO(xcb_input_xi_device_info_t, num_classes, "xcb_input_xi_device_info");
    XO(xcb_input_xi_device_info_t, name_len, "xcb_input_xi_device_info"); XO(xcb_input_xi_device_info_t, enabled, "xcb_input_xi_device_info");
    XS(xcb_input_xi_query_device_reply_t, "xcb_input_xi_query_device_reply"); XO(xcb_input_xi_query_device_reply_t, num_infos, "xcb_input_xi_query_device_reply");
    XS(xcb_input_device_class_t, "xcb_input_device_class"); XO(xcb_input_device_class_t, len, "xcb_input_device_class"); XO(xcb_input_device_class_t, sourceid, "xcb_input_device_class");
    XS(xcb_input_valuator_class_t, "xcb_input_valuator_class"); XO(xcb_input_valuator_class_t, number, "xcb_input_valuator_class");
    XO(xcb_input_valuator_class_t, label, "xcb_input_valuator_class"); XO(xcb_input_valuator_class_t, min, "xcb_input_valuator_class");
    XO(xcb_input_valuator_class_t, max, "xcb_input_valuator_class"); XO(xcb_input_valuator_class_t, value, "xcb_input_valuator_class");
    XO(xcb_input_valuator_class_t, resolution, "xcb_input_valuator_class"); XO(xcb_input_valuator_class_t, mode, "xcb_input_valuator_class");
    XS(xcb_input_scroll_class_t, "xcb_input_scroll_class"); XO(xcb_input_scroll_class_t, number, "xcb_input_scroll_class");
    XO(xcb_input_scroll_class_t, scroll_type, "xcb_input_scroll_class"); XO(xcb_input_scroll_class_t, flags, "xcb_input_scroll_class"); XO(xcb_input_scroll_class_t, increment, "xcb_input_scroll_class");
    XS(xcb_xkb_state_notify_event_t, "xcb_xkb_state_notify_event"); XO(xcb_xkb_state_notify_event_t, xkbType, "xcb_xkb_state_notify_event");
    XO(xcb_xkb_state_notify_event_t, time, "xcb_xkb_state_notify_event"); XO(xcb_xkb_state_notify_event_t, deviceID, "xcb_xkb_state_notify_event");
    XO(xcb_xkb_state_notify_event_t, mods, "xcb_xkb_state_notify_event"); XO(xcb_xkb_state_notify_event_t, baseMods, "xcb_xkb_state_notify_event");
    XO(xcb_xkb_state_notify_event_t, latchedMods, "xcb_xkb_state_notify_event"); XO(xcb_xkb_state_notify_event_t, lockedMods, "xcb_xkb_state_notify_event");
    XO(xcb_xkb_state_notify_event_t, group, "xcb_xkb_state_notify_event"); XO(xcb_xkb_state_notify_event_t, baseGroup, "xcb_xkb_state_notify_event");
    XO(xcb_xkb_state_notify_event_t, latchedGroup, "xcb_xkb_state_notify_event"); XO(xcb_xkb_state_notify_event_t, lockedGroup, "xcb_xkb_state_notify_event");
    XS(xcb_present_complete_notify_event_t, "xcb_present_complete_notify_event"); XO(xcb_present_complete_notify_event_t, event_type, "xcb_present_complete_notify_event");
    XO(xcb_present_complete_notify_event_t, kind, "xcb_present_complete_notify_event"); XO(xcb_present_complete_notify_event_t, mode, "xcb_present_complete_notify_event");
    XO(xcb_present_complete_notify_event_t, event, "xcb_present_complete_notify_event"); XO(xcb_present_complete_notify_event_t, window, "xcb_present_complete_notify_event");
    XO(xcb_present_complete_notify_event_t, serial, "xcb_present_complete_notify_event"); XO(xcb_present_complete_notify_event_t, ust, "xcb_present_complete_notify_event");
    XO(xcb_present_complete_notify_event_t, full_sequence, "xcb_present_complete_notify_event"); XO(xcb_present_complete_notify_event_t, msc, "xcb_present_complete_notify_event");

    CONST(XCB_KEY_PRESS); CONST(XCB_KEY_RELEASE); CONST(XCB_FOCUS_IN); CONST(XCB_FOCUS_OUT); CONST(XCB_EXPOSE);
    CONST(XCB_DESTROY_NOTIFY); CONST(XCB_UNMAP_NOTIFY); CONST(XCB_MAP_NOTIFY); CONST(XCB_CONFIGURE_NOTIFY); CONST(XCB_PROPERTY_NOTIFY);
    CONST(XCB_SELECTION_CLEAR); CONST(XCB_SELECTION_REQUEST); CONST(XCB_SELECTION_NOTIFY); CONST(XCB_CLIENT_MESSAGE);
    CONST(XCB_MAPPING_NOTIFY); CONST(XCB_GE_GENERIC);
    CONST(XCB_EVENT_MASK_KEY_PRESS); CONST(XCB_EVENT_MASK_KEY_RELEASE); CONST(XCB_EVENT_MASK_EXPOSURE); CONST(XCB_EVENT_MASK_STRUCTURE_NOTIFY);
    CONST(XCB_EVENT_MASK_SUBSTRUCTURE_NOTIFY); CONST(XCB_EVENT_MASK_SUBSTRUCTURE_REDIRECT); CONST(XCB_EVENT_MASK_FOCUS_CHANGE); CONST(XCB_EVENT_MASK_PROPERTY_CHANGE);
    CONST(XCB_CW_BACK_PIXMAP); CONST(XCB_CW_BIT_GRAVITY); CONST(XCB_CW_EVENT_MASK); CONST(XCB_CW_CURSOR);
    CONST(XCB_CONFIG_WINDOW_WIDTH); CONST(XCB_CONFIG_WINDOW_HEIGHT); CONST(XCB_WINDOW_CLASS_INPUT_OUTPUT); CONST(XCB_WINDOW_CLASS_INPUT_ONLY);
    CONST(XCB_PROP_MODE_REPLACE); CONST(XCB_PROP_MODE_APPEND); CONST(XCB_ATOM_NONE); CONST(XCB_GET_PROPERTY_TYPE_ANY); CONST(XCB_ATOM_ATOM); CONST(XCB_ATOM_CARDINAL);
    CONST(XCB_ATOM_STRING); CONST(XCB_ATOM_WINDOW); CONST(XCB_ATOM_WM_NAME); CONST(XCB_ATOM_WM_CLASS); CONST(XCB_ATOM_WM_HINTS); CONST(XCB_CURRENT_TIME);
    CONST(XCB_PROPERTY_NEW_VALUE); CONST(XCB_PROPERTY_DELETE); CONST(XCB_NOTIFY_MODE_NORMAL); CONST(XCB_NOTIFY_MODE_WHILE_GRABBED);
    CONST(XCB_NOTIFY_DETAIL_POINTER); CONST(XCB_NOTIFY_DETAIL_INFERIOR); CONST(XCB_INPUT_FOCUS_PARENT); CONST(XCBOwnsEventQueue);
    CONST(XCB_INPUT_DEVICE_ALL); CONST(XCB_INPUT_DEVICE_ALL_MASTER);
    CONST(XCB_INPUT_DEVICE_CHANGED); CONST(XCB_INPUT_BUTTON_PRESS); CONST(XCB_INPUT_BUTTON_RELEASE); CONST(XCB_INPUT_MOTION);
    CONST(XCB_INPUT_ENTER); CONST(XCB_INPUT_LEAVE); CONST(XCB_INPUT_TOUCH_BEGIN); CONST(XCB_INPUT_TOUCH_UPDATE); CONST(XCB_INPUT_TOUCH_END);
    CONST(XCB_INPUT_POINTER_EVENT_FLAGS_POINTER_EMULATED); CONST(XCB_INPUT_DEVICE_CLASS_TYPE_VALUATOR); CONST(XCB_INPUT_DEVICE_CLASS_TYPE_SCROLL);
    CONST(XCB_INPUT_SCROLL_TYPE_VERTICAL); CONST(XCB_INPUT_SCROLL_TYPE_HORIZONTAL); CONST(XCB_INPUT_NOTIFY_MODE_NORMAL); CONST(XCB_INPUT_NOTIFY_MODE_UNGRAB);
    CONST(XCB_XKB_NEW_KEYBOARD_NOTIFY); CONST(XCB_XKB_MAP_NOTIFY); CONST(XCB_XKB_STATE_NOTIFY);
    CONST(XCB_XKB_EVENT_TYPE_NEW_KEYBOARD_NOTIFY); CONST(XCB_XKB_EVENT_TYPE_MAP_NOTIFY); CONST(XCB_XKB_EVENT_TYPE_STATE_NOTIFY);
    CONST(XCB_XKB_ID_USE_CORE_KBD); CONST(XCB_XKB_PER_CLIENT_FLAG_DETECTABLE_AUTO_REPEAT);
    CONST(XCB_PRESENT_COMPLETE_NOTIFY); CONST(XCB_PRESENT_EVENT_MASK_COMPLETE_NOTIFY); CONST(XCB_PRESENT_COMPLETE_KIND_NOTIFY_MSC);

    // Drag and drop (X11/Interop/XcbDragDrop.cs).
    XS(xcb_query_tree_reply_t, "xcb_query_tree_reply"); XO(xcb_query_tree_reply_t, root, "xcb_query_tree_reply");
    XO(xcb_query_tree_reply_t, parent, "xcb_query_tree_reply"); XO(xcb_query_tree_reply_t, children_len, "xcb_query_tree_reply");
    XS(xcb_get_geometry_reply_t, "xcb_get_geometry_reply"); XO(xcb_get_geometry_reply_t, depth, "xcb_get_geometry_reply");
    XO(xcb_get_geometry_reply_t, x, "xcb_get_geometry_reply"); XO(xcb_get_geometry_reply_t, y, "xcb_get_geometry_reply");
    XO(xcb_get_geometry_reply_t, width, "xcb_get_geometry_reply"); XO(xcb_get_geometry_reply_t, height, "xcb_get_geometry_reply");
    XO(xcb_get_geometry_reply_t, border_width, "xcb_get_geometry_reply");
    XS(xcb_get_window_attributes_reply_t, "xcb_get_window_attributes_reply"); XO(xcb_get_window_attributes_reply_t, _class, "xcb_get_window_attributes_reply");
    XO(xcb_get_window_attributes_reply_t, map_state, "xcb_get_window_attributes_reply"); XO(xcb_get_window_attributes_reply_t, override_redirect, "xcb_get_window_attributes_reply");
    XS(xcb_get_atom_name_reply_t, "xcb_get_atom_name_reply"); XO(xcb_get_atom_name_reply_t, name_len, "xcb_get_atom_name_reply");
    XS(xcb_query_pointer_reply_t, "xcb_query_pointer_reply"); XO(xcb_query_pointer_reply_t, root_x, "xcb_query_pointer_reply");
    XO(xcb_query_pointer_reply_t, root_y, "xcb_query_pointer_reply"); XO(xcb_query_pointer_reply_t, mask, "xcb_query_pointer_reply");
    XS(xcb_grab_keyboard_reply_t, "xcb_grab_keyboard_reply"); XO(xcb_grab_keyboard_reply_t, status, "xcb_grab_keyboard_reply");
    XS(xcb_input_xi_grab_device_reply_t, "xcb_input_xi_grab_device_reply"); XO(xcb_input_xi_grab_device_reply_t, status, "xcb_input_xi_grab_device_reply");
    XS(xcb_translate_coordinates_reply_t, "xcb_translate_coordinates_reply"); XO(xcb_translate_coordinates_reply_t, child, "xcb_translate_coordinates_reply");
    XO(xcb_translate_coordinates_reply_t, dst_x, "xcb_translate_coordinates_reply"); XO(xcb_translate_coordinates_reply_t, dst_y, "xcb_translate_coordinates_reply");
    CONST(XCB_MAP_STATE_VIEWABLE); CONST(XCB_GRAB_MODE_ASYNC); CONST(XCB_IMAGE_FORMAT_Z_PIXMAP); CONST(XCB_BUTTON_MASK_1);
    CONST(XCB_MOD_MASK_SHIFT); CONST(XCB_MOD_MASK_CONTROL); CONST(XCB_MOD_MASK_1); CONST(XCB_MOD_MASK_4);
    CONST(XCB_INPUT_GRAB_MODE_22_ASYNC);
}

static void harfrust(void)
{
    SIZE(hr_glyph_info_t); OFF(hr_glyph_info_t, cluster);
    SIZE(hr_glyph_position_t); OFF(hr_glyph_position_t, x_offset); OFF(hr_glyph_position_t, y_offset);
    SIZE(hr_variation_t); OFF(hr_variation_t, value);
    SIZE(hr_ot_var_axis_info_t); OFF(hr_ot_var_axis_info_t, tag); OFF(hr_ot_var_axis_info_t, min_value); OFF(hr_ot_var_axis_info_t, max_value);
    CONST(HR_MEMORY_MODE_READONLY); CONST(HR_DIRECTION_LTR); CONST(HR_DIRECTION_RTL); CONST(HR_BUFFER_FLAG_BOT); CONST(HR_BUFFER_FLAG_EOT);
    CONST(HR_BUFFER_CLUSTER_LEVEL_MONOTONE_GRAPHEMES);
    SIZE(hr_glyph_extents_t); OFF(hr_glyph_extents_t, y_bearing); OFF(hr_glyph_extents_t, height);
    SIZE(hr_color_stop_t); OFF(hr_color_stop_t, is_foreground); OFF(hr_color_stop_t, color);
    SIZE(hr_color_line_t);
    CONST(HR_PAINT_IMAGE_FORMAT_PNG); CONST(HR_PAINT_IMAGE_FORMAT_SVG); CONST(HR_PAINT_IMAGE_FORMAT_BGRA);
    CONST(HR_PAINT_EXTEND_PAD); CONST(HR_PAINT_EXTEND_REPEAT); CONST(HR_PAINT_EXTEND_REFLECT);
    CONST(HR_PAINT_COMPOSITE_MODE_SRC_OVER); CONST(HR_PAINT_COMPOSITE_MODE_PLUS); CONST(HR_PAINT_COMPOSITE_MODE_SCREEN);
    CONST(HR_PAINT_COMPOSITE_MODE_MULTIPLY); CONST(HR_PAINT_COMPOSITE_MODE_HSL_HUE); CONST(HR_PAINT_COMPOSITE_MODE_HSL_LUMINOSITY);
}

int main(void)
{
    harfrust();
    x11();
    libc();
    webgpu();
    return 0;
}
