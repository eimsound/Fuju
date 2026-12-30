using System.Runtime.InteropServices;

namespace Fuju.Wgpu.Interop;

// Hand-written declarations of exactly the parts of Vulkan that importing the system's buffers uses: Android's hardware
// buffers (WgpuRenderer.HardwareBuffer.cs; Vulkan 1.1, VK_ANDROID_external_memory_android_hardware_buffer) and Linux's
// DMA-BUFs (WgpuRenderer.DmaBuf.cs; Vulkan 1.2, VK_KHR_external_memory_fd, VK_EXT_external_memory_dma_buf,
// VK_EXT_image_drm_format_modifier), both with VK_EXT_queue_family_foreign and VK_KHR_external_semaphore_fd.
// Dispatchable handles are nint, the others ulong. The functions are resolved from wgpu's own instance and device
// (fujuDeviceGetVulkan), not from a library of their own.

internal static class Vk
{
    public const int Success = 0;
    public const uint QueueFamilyIgnored = ~0u;
    public const uint QueueFamilyForeign = ~2u;
    public const uint SubpassExternal = ~0u;

    public const uint FormatUndefined = 0;
    public const uint FormatR8G8B8A8Unorm = 37;
#if !ANDROID
    public const uint FormatR8Unorm = 9;
    public const uint FormatR8G8Unorm = 16;
    public const uint FormatB8G8R8A8Unorm = 44;
#endif

    public const uint LayoutUndefined = 0;
    public const uint LayoutGeneral = 1;
    public const uint LayoutColorAttachment = 2;
    public const uint LayoutShaderReadOnly = 5;
#if !ANDROID
    public const uint LayoutTransferSrc = 6;
    public const uint LayoutTransferDst = 7;
#endif

    public const uint StageTopOfPipe = 0x1;
    public const uint StageFragmentShader = 0x80;
    public const uint StageColorAttachmentOutput = 0x400;
#if !ANDROID
    public const uint StageTransfer = 0x1000;
#endif
    public const uint StageBottomOfPipe = 0x2000;

    public const uint AccessShaderRead = 0x20;
    public const uint AccessColorAttachmentWrite = 0x100;
#if !ANDROID
    public const uint AccessTransferRead = 0x800;
    public const uint AccessTransferWrite = 0x1000;

    public const uint TilingDrmFormatModifier = 1000158000;
    public const uint UsageTransferSrc = 0x1;
    public const uint FormatFeatureTransferSrc = 0x4000;
    public const uint ExternalMemoryDmaBuf = 0x200;
    public const uint ExternalMemoryImportable = 0x4;
#endif

    public const uint FormatFeatureYcbcrLinearFilter = 0x40000;

    public const uint ExternalMemoryAndroidHardwareBuffer = 0x400;
    public const uint ExternalSemaphoreSyncFd = 0x10;
    public const uint ExternalSemaphoreExportable = 0x1;

    // VkStructureType
    public const uint StructSemaphoreCreateInfo = 9;
    public const uint StructImageCreateInfo = 14;
    public const uint StructImageViewCreateInfo = 15;
    public const uint StructShaderModuleCreateInfo = 16;
    public const uint StructPipelineShaderStage = 18;
    public const uint StructPipelineVertexInput = 19;
    public const uint StructPipelineInputAssembly = 20;
    public const uint StructPipelineViewport = 22;
    public const uint StructPipelineRasterization = 23;
    public const uint StructPipelineMultisample = 24;
    public const uint StructPipelineColorBlend = 26;
    public const uint StructPipelineDynamic = 27;
    public const uint StructGraphicsPipelineCreateInfo = 28;
    public const uint StructPipelineLayoutCreateInfo = 30;
    public const uint StructSamplerCreateInfo = 31;
    public const uint StructDescriptorSetLayoutCreateInfo = 32;
    public const uint StructDescriptorPoolCreateInfo = 33;
    public const uint StructDescriptorSetAllocateInfo = 34;
    public const uint StructWriteDescriptorSet = 35;
    public const uint StructFramebufferCreateInfo = 37;
    public const uint StructRenderPassCreateInfo = 38;
    public const uint StructRenderPassBeginInfo = 43;
    public const uint StructImageMemoryBarrier = 45;
    public const uint StructMemoryAllocateInfo = 5;
    public const uint StructExternalSemaphoreInfo = 1000076000;
    public const uint StructExternalSemaphoreProperties = 1000076001;
    public const uint StructExportSemaphoreCreateInfo = 1000077000;
    public const uint StructSemaphoreGetFdInfo = 1000079001;
    public const uint StructExternalMemoryImageCreateInfo = 1000072001;
#if !ANDROID
    public const uint StructFormatProperties2 = 1000059002;
    public const uint StructImageFormatProperties2 = 1000059003;
    public const uint StructImageFormatInfo = 1000059004;
    public const uint StructExternalImageFormatInfo = 1000071000;
    public const uint StructExternalImageFormatProperties = 1000071001;
    public const uint StructImportMemoryFdInfo = 1000074000;
    public const uint StructMemoryFdProperties = 1000074001;
    public const uint StructDrmFormatModifierPropertiesList = 1000158000;
    public const uint StructImageDrmFormatModifierInfo = 1000158002;
    public const uint StructDrmFormatModifierExplicitCreateInfo = 1000158004;
#endif
    public const uint StructMemoryDedicatedAllocateInfo = 1000127001;
    public const uint StructHardwareBufferProperties = 1000129001;
    public const uint StructHardwareBufferFormatProperties = 1000129002;
    public const uint StructImportHardwareBufferInfo = 1000129003;
    public const uint StructExternalFormat = 1000129005;
    public const uint StructYcbcrConversionCreateInfo = 1000156000;
    public const uint StructYcbcrConversionInfo = 1000156001;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkExtent3D { public uint Width, Height, Depth; }

[StructLayout(LayoutKind.Sequential)]
internal struct VkImageSubresourceRange { public uint AspectMask, BaseMipLevel, LevelCount, BaseArrayLayer, LayerCount; }

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkExternalMemoryImageCreateInfo
{
    public uint SType;
    public void* Next;
    public uint HandleTypes;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkImageCreateInfo
{
    public uint SType;
    public void* Next;
    public uint Flags;
    public uint ImageType;
    public uint Format;
    public VkExtent3D Extent;
    public uint MipLevels;
    public uint ArrayLayers;
    public uint Samples;
    public uint Tiling;
    public uint Usage;
    public uint SharingMode;
    public uint QueueFamilyIndexCount;
    public uint* QueueFamilyIndices;
    public uint InitialLayout;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkMemoryDedicatedAllocateInfo
{
    public uint SType;
    public void* Next;
    public ulong Image;
    public ulong Buffer;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkMemoryAllocateInfo
{
    public uint SType;
    public void* Next;
    public ulong AllocationSize;
    public uint MemoryTypeIndex;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkImageMemoryBarrier
{
    public uint SType;
    public void* Next;
    public uint SrcAccessMask;
    public uint DstAccessMask;
    public uint OldLayout;
    public uint NewLayout;
    public uint SrcQueueFamilyIndex;
    public uint DstQueueFamilyIndex;
    public ulong Image;
    public VkImageSubresourceRange SubresourceRange;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkSemaphoreCreateInfo
{
    public uint SType;
    public void* Next;
    public uint Flags;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkExportSemaphoreCreateInfo
{
    public uint SType;
    public void* Next;
    public uint HandleTypes;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkSemaphoreGetFdInfo
{
    public uint SType;
    public void* Next;
    public ulong Semaphore;
    public uint HandleType;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkExternalSemaphoreInfo
{
    public uint SType;
    public void* Next;
    public uint HandleType;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkExternalSemaphoreProperties
{
    public uint SType;
    public void* Next;
    public uint ExportFromImportedHandleTypes;
    public uint CompatibleHandleTypes;
    public uint ExternalSemaphoreFeatures;
}

#if ANDROID
[StructLayout(LayoutKind.Sequential)]
internal struct VkComponentMapping { public uint R, G, B, A; }

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkHardwareBufferProperties
{
    public uint SType;
    public void* Next;
    public ulong AllocationSize;
    public uint MemoryTypeBits;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkHardwareBufferFormatProperties
{
    public uint SType;
    public void* Next;
    public uint Format;
    public ulong ExternalFormat;
    public uint FormatFeatures;
    public VkComponentMapping Components;
    public uint SuggestedYcbcrModel;
    public uint SuggestedYcbcrRange;
    public uint SuggestedXChromaOffset;
    public uint SuggestedYChromaOffset;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkExternalFormat
{
    public uint SType;
    public void* Next;
    public ulong ExternalFormat;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkImportHardwareBufferInfo
{
    public uint SType;
    public void* Next;
    public nint Buffer;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkYcbcrConversionCreateInfo
{
    public uint SType;
    public void* Next;
    public uint Format;
    public uint YcbcrModel;
    public uint YcbcrRange;
    public VkComponentMapping Components;
    public uint XChromaOffset;
    public uint YChromaOffset;
    public uint ChromaFilter;
    public uint ForceExplicitReconstruction;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkYcbcrConversionInfo
{
    public uint SType;
    public void* Next;
    public ulong Conversion;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkImageViewCreateInfo
{
    public uint SType;
    public void* Next;
    public uint Flags;
    public ulong Image;
    public uint ViewType;
    public uint Format;
    public VkComponentMapping Components;
    public VkImageSubresourceRange SubresourceRange;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkSamplerCreateInfo
{
    public uint SType;
    public void* Next;
    public uint Flags;
    public uint MagFilter;
    public uint MinFilter;
    public uint MipmapMode;
    public uint AddressModeU;
    public uint AddressModeV;
    public uint AddressModeW;
    public float MipLodBias;
    public uint AnisotropyEnable;
    public float MaxAnisotropy;
    public uint CompareEnable;
    public uint CompareOp;
    public float MinLod;
    public float MaxLod;
    public uint BorderColor;
    public uint UnnormalizedCoordinates;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkDescriptorSetLayoutBinding
{
    public uint Binding;
    public uint DescriptorType;
    public uint DescriptorCount;
    public uint StageFlags;
    public ulong* ImmutableSamplers;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkDescriptorSetLayoutCreateInfo
{
    public uint SType;
    public void* Next;
    public uint Flags;
    public uint BindingCount;
    public VkDescriptorSetLayoutBinding* Bindings;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkPushConstantRange { public uint StageFlags, Offset, Size; }

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkPipelineLayoutCreateInfo
{
    public uint SType;
    public void* Next;
    public uint Flags;
    public uint SetLayoutCount;
    public ulong* SetLayouts;
    public uint PushConstantRangeCount;
    public VkPushConstantRange* PushConstantRanges;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkDescriptorPoolSize { public uint Type, DescriptorCount; }

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkDescriptorPoolCreateInfo
{
    public uint SType;
    public void* Next;
    public uint Flags;
    public uint MaxSets;
    public uint PoolSizeCount;
    public VkDescriptorPoolSize* PoolSizes;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkDescriptorSetAllocateInfo
{
    public uint SType;
    public void* Next;
    public ulong DescriptorPool;
    public uint DescriptorSetCount;
    public ulong* SetLayouts;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkDescriptorImageInfo
{
    public ulong Sampler;
    public ulong ImageView;
    public uint ImageLayout;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkWriteDescriptorSet
{
    public uint SType;
    public void* Next;
    public ulong DstSet;
    public uint DstBinding;
    public uint DstArrayElement;
    public uint DescriptorCount;
    public uint DescriptorType;
    public VkDescriptorImageInfo* ImageInfo;
    public void* BufferInfo;
    public void* TexelBufferView;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkAttachmentDescription
{
    public uint Flags, Format, Samples, LoadOp, StoreOp, StencilLoadOp, StencilStoreOp, InitialLayout, FinalLayout;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkAttachmentReference { public uint Attachment, Layout; }

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkSubpassDescription
{
    public uint Flags;
    public uint PipelineBindPoint;
    public uint InputAttachmentCount;
    public VkAttachmentReference* InputAttachments;
    public uint ColorAttachmentCount;
    public VkAttachmentReference* ColorAttachments;
    public VkAttachmentReference* ResolveAttachments;
    public VkAttachmentReference* DepthStencilAttachment;
    public uint PreserveAttachmentCount;
    public uint* PreserveAttachments;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkSubpassDependency
{
    public uint SrcSubpass, DstSubpass, SrcStageMask, DstStageMask, SrcAccessMask, DstAccessMask, DependencyFlags;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkRenderPassCreateInfo
{
    public uint SType;
    public void* Next;
    public uint Flags;
    public uint AttachmentCount;
    public VkAttachmentDescription* Attachments;
    public uint SubpassCount;
    public VkSubpassDescription* Subpasses;
    public uint DependencyCount;
    public VkSubpassDependency* Dependencies;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkFramebufferCreateInfo
{
    public uint SType;
    public void* Next;
    public uint Flags;
    public ulong RenderPass;
    public uint AttachmentCount;
    public ulong* Attachments;
    public uint Width;
    public uint Height;
    public uint Layers;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkShaderModuleCreateInfo
{
    public uint SType;
    public void* Next;
    public uint Flags;
    public nuint CodeSize;
    public uint* Code;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkPipelineShaderStageCreateInfo
{
    public uint SType;
    public void* Next;
    public uint Flags;
    public uint Stage;
    public ulong Module;
    public byte* Name;
    public void* SpecializationInfo;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkPipelineVertexInputStateCreateInfo
{
    public uint SType;
    public void* Next;
    public uint Flags;
    public uint VertexBindingDescriptionCount;
    public void* VertexBindingDescriptions;
    public uint VertexAttributeDescriptionCount;
    public void* VertexAttributeDescriptions;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkPipelineInputAssemblyStateCreateInfo
{
    public uint SType;
    public void* Next;
    public uint Flags;
    public uint Topology;
    public uint PrimitiveRestartEnable;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkPipelineViewportStateCreateInfo
{
    public uint SType;
    public void* Next;
    public uint Flags;
    public uint ViewportCount;
    public void* Viewports;
    public uint ScissorCount;
    public void* Scissors;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkPipelineRasterizationStateCreateInfo
{
    public uint SType;
    public void* Next;
    public uint Flags;
    public uint DepthClampEnable;
    public uint RasterizerDiscardEnable;
    public uint PolygonMode;
    public uint CullMode;
    public uint FrontFace;
    public uint DepthBiasEnable;
    public float DepthBiasConstantFactor;
    public float DepthBiasClamp;
    public float DepthBiasSlopeFactor;
    public float LineWidth;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkPipelineMultisampleStateCreateInfo
{
    public uint SType;
    public void* Next;
    public uint Flags;
    public uint RasterizationSamples;
    public uint SampleShadingEnable;
    public float MinSampleShading;
    public uint* SampleMask;
    public uint AlphaToCoverageEnable;
    public uint AlphaToOneEnable;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkPipelineColorBlendAttachmentState
{
    public uint BlendEnable, SrcColorBlendFactor, DstColorBlendFactor, ColorBlendOp, SrcAlphaBlendFactor,
        DstAlphaBlendFactor, AlphaBlendOp, ColorWriteMask;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkPipelineColorBlendStateCreateInfo
{
    public uint SType;
    public void* Next;
    public uint Flags;
    public uint LogicOpEnable;
    public uint LogicOp;
    public uint AttachmentCount;
    public VkPipelineColorBlendAttachmentState* Attachments;
    public float BlendConstant0, BlendConstant1, BlendConstant2, BlendConstant3;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkPipelineDynamicStateCreateInfo
{
    public uint SType;
    public void* Next;
    public uint Flags;
    public uint DynamicStateCount;
    public uint* DynamicStates;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkGraphicsPipelineCreateInfo
{
    public uint SType;
    public void* Next;
    public uint Flags;
    public uint StageCount;
    public VkPipelineShaderStageCreateInfo* Stages;
    public VkPipelineVertexInputStateCreateInfo* VertexInputState;
    public VkPipelineInputAssemblyStateCreateInfo* InputAssemblyState;
    public void* TessellationState;
    public VkPipelineViewportStateCreateInfo* ViewportState;
    public VkPipelineRasterizationStateCreateInfo* RasterizationState;
    public VkPipelineMultisampleStateCreateInfo* MultisampleState;
    public void* DepthStencilState;
    public VkPipelineColorBlendStateCreateInfo* ColorBlendState;
    public VkPipelineDynamicStateCreateInfo* DynamicState;
    public ulong Layout;
    public ulong RenderPass;
    public uint Subpass;
    public ulong BasePipelineHandle;
    public int BasePipelineIndex;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkRenderPassBeginInfo
{
    public uint SType;
    public void* Next;
    public ulong RenderPass;
    public ulong Framebuffer;
    public int X, Y;
    public uint Width, Height;
    public uint ClearValueCount;
    public void* ClearValues;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkViewport { public float X, Y, Width, Height, MinDepth, MaxDepth; }

[StructLayout(LayoutKind.Sequential)]
internal struct VkRect2D { public int X, Y; public uint Width, Height; }

#else
[StructLayout(LayoutKind.Sequential)]
internal struct VkSubresourceLayout { public ulong Offset, Size, RowPitch, ArrayPitch, DepthPitch; }

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkDrmFormatModifierExplicitCreateInfo
{
    public uint SType;
    public void* Next;
    public ulong Modifier;
    public uint PlaneCount;
    public VkSubresourceLayout* PlaneLayouts;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkDrmFormatModifierProperties
{
    public ulong Modifier;
    public uint PlaneCount;
    public uint TilingFeatures;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkDrmFormatModifierPropertiesList
{
    public uint SType;
    public void* Next;
    public uint Count;
    public VkDrmFormatModifierProperties* Properties;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkFormatProperties2
{
    public uint SType;
    public void* Next;
    public uint LinearTilingFeatures, OptimalTilingFeatures, BufferFeatures;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkImageFormatInfo
{
    public uint SType;
    public void* Next;
    public uint Format;
    public uint ImageType;
    public uint Tiling;
    public uint Usage;
    public uint Flags;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkImageDrmFormatModifierInfo
{
    public uint SType;
    public void* Next;
    public ulong Modifier;
    public uint SharingMode;
    public uint QueueFamilyIndexCount;
    public uint* QueueFamilyIndices;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkExternalImageFormatInfo
{
    public uint SType;
    public void* Next;
    public uint HandleType;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkImageFormatProperties2
{
    public uint SType;
    public void* Next;
    public VkExtent3D MaxExtent;
    public uint MaxMipLevels;
    public uint MaxArrayLayers;
    public uint SampleCounts;
    public ulong MaxResourceSize;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkExternalImageFormatProperties
{
    public uint SType;
    public void* Next;
    public uint ExternalMemoryFeatures;
    public uint ExportFromImportedHandleTypes;
    public uint CompatibleHandleTypes;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkMemoryRequirements
{
    public ulong Size, Alignment;
    public uint MemoryTypeBits;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkMemoryFdProperties
{
    public uint SType;
    public void* Next;
    public uint MemoryTypeBits;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct VkImportMemoryFdInfo
{
    public uint SType;
    public void* Next;
    public uint HandleType;
    public int FileDescriptor;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VkImageSubresourceLayers { public uint AspectMask, MipLevel, BaseArrayLayer, LayerCount; }

[StructLayout(LayoutKind.Sequential)]
internal struct VkOffset3D { public int X, Y, Z; }

[StructLayout(LayoutKind.Sequential)]
internal struct VkImageCopy
{
    public VkImageSubresourceLayers SrcSubresource;
    public VkOffset3D SrcOffset;
    public VkImageSubresourceLayers DstSubresource;
    public VkOffset3D DstOffset;
    public VkExtent3D Extent;
}
#endif

/// <summary>The device's Vulkan objects (<c>FujuVulkanDevice</c>, from Fuju's patch to wgpu-native).</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct FujuVulkanDevice
{
    public nint GetInstanceProcAddr;
    public nint Instance;
    public nint PhysicalDevice;
    public nint Device;
    public nint Queue;
    public uint QueueFamilyIndex;
    /// <summary>1 when the device was made with the extensions that import the system's buffers.</summary>
    public uint SystemBuffers;
}

/// <summary>The Vulkan functions the import uses, resolved once per device.</summary>
internal unsafe struct VkFunctions
{
    public delegate* unmanaged<nint, VkExternalSemaphoreInfo*, VkExternalSemaphoreProperties*, void> GetExternalSemaphoreProperties;
    public delegate* unmanaged<nint, VkImageCreateInfo*, void*, ulong*, int> CreateImage;
    public delegate* unmanaged<nint, ulong, void*, void> DestroyImage;
    public delegate* unmanaged<nint, VkMemoryAllocateInfo*, void*, ulong*, int> AllocateMemory;
    public delegate* unmanaged<nint, ulong, void*, void> FreeMemory;
    public delegate* unmanaged<nint, ulong, ulong, ulong, int> BindImageMemory;
    public delegate* unmanaged<nint, VkSemaphoreCreateInfo*, void*, ulong*, int> CreateSemaphore;
    public delegate* unmanaged<nint, ulong, void*, void> DestroySemaphore;
    public delegate* unmanaged<nint, VkSemaphoreGetFdInfo*, int*, int> GetSemaphoreFd;
    public delegate* unmanaged<nint, uint, uint, uint, uint, void*, uint, void*, uint, VkImageMemoryBarrier*, void> CmdPipelineBarrier;
#if ANDROID
    public delegate* unmanaged<nint, nint, VkHardwareBufferProperties*, int> GetHardwareBufferProperties;
    public delegate* unmanaged<nint, VkYcbcrConversionCreateInfo*, void*, ulong*, int> CreateYcbcrConversion;
    public delegate* unmanaged<nint, ulong, void*, void> DestroyYcbcrConversion;
    public delegate* unmanaged<nint, VkImageViewCreateInfo*, void*, ulong*, int> CreateImageView;
    public delegate* unmanaged<nint, ulong, void*, void> DestroyImageView;
    public delegate* unmanaged<nint, VkSamplerCreateInfo*, void*, ulong*, int> CreateSampler;
    public delegate* unmanaged<nint, ulong, void*, void> DestroySampler;
    public delegate* unmanaged<nint, VkDescriptorSetLayoutCreateInfo*, void*, ulong*, int> CreateDescriptorSetLayout;
    public delegate* unmanaged<nint, ulong, void*, void> DestroyDescriptorSetLayout;
    public delegate* unmanaged<nint, VkPipelineLayoutCreateInfo*, void*, ulong*, int> CreatePipelineLayout;
    public delegate* unmanaged<nint, ulong, void*, void> DestroyPipelineLayout;
    public delegate* unmanaged<nint, VkDescriptorPoolCreateInfo*, void*, ulong*, int> CreateDescriptorPool;
    public delegate* unmanaged<nint, ulong, void*, void> DestroyDescriptorPool;
    public delegate* unmanaged<nint, VkDescriptorSetAllocateInfo*, ulong*, int> AllocateDescriptorSets;
    public delegate* unmanaged<nint, uint, VkWriteDescriptorSet*, uint, void*, void> UpdateDescriptorSets;
    public delegate* unmanaged<nint, VkRenderPassCreateInfo*, void*, ulong*, int> CreateRenderPass;
    public delegate* unmanaged<nint, ulong, void*, void> DestroyRenderPass;
    public delegate* unmanaged<nint, VkFramebufferCreateInfo*, void*, ulong*, int> CreateFramebuffer;
    public delegate* unmanaged<nint, ulong, void*, void> DestroyFramebuffer;
    public delegate* unmanaged<nint, VkShaderModuleCreateInfo*, void*, ulong*, int> CreateShaderModule;
    public delegate* unmanaged<nint, ulong, void*, void> DestroyShaderModule;
    public delegate* unmanaged<nint, ulong, uint, VkGraphicsPipelineCreateInfo*, void*, ulong*, int> CreateGraphicsPipelines;
    public delegate* unmanaged<nint, ulong, void*, void> DestroyPipeline;
    public delegate* unmanaged<nint, VkRenderPassBeginInfo*, uint, void> CmdBeginRenderPass;
    public delegate* unmanaged<nint, void> CmdEndRenderPass;
    public delegate* unmanaged<nint, uint, ulong, void> CmdBindPipeline;
    public delegate* unmanaged<nint, uint, ulong, uint, uint, ulong*, uint, uint*, void> CmdBindDescriptorSets;
    public delegate* unmanaged<nint, ulong, uint, uint, uint, void*, void> CmdPushConstants;
    public delegate* unmanaged<nint, uint, uint, VkViewport*, void> CmdSetViewport;
    public delegate* unmanaged<nint, uint, uint, VkRect2D*, void> CmdSetScissor;
    public delegate* unmanaged<nint, uint, uint, uint, uint, void> CmdDraw;
#else
    public delegate* unmanaged<nint, uint, VkFormatProperties2*, void> GetFormatProperties;
    public delegate* unmanaged<nint, VkImageFormatInfo*, VkImageFormatProperties2*, int> GetImageFormatProperties;
    public delegate* unmanaged<nint, ulong, VkMemoryRequirements*, void> GetImageMemoryRequirements;
    public delegate* unmanaged<nint, uint, int, VkMemoryFdProperties*, int> GetMemoryFdProperties;
    public delegate* unmanaged<nint, ulong, uint, ulong, uint, uint, VkImageCopy*, void> CmdCopyImage;
#endif

    /// <summary>Resolves every function; false when one is missing.</summary>
    public bool Load(in FujuVulkanDevice device)
    {
        var getInstanceProcAddr = (delegate* unmanaged<nint, byte*, nint>)device.GetInstanceProcAddr;
        nint instance = device.Instance;
        var getDeviceProcAddr = (delegate* unmanaged<nint, byte*, nint>)Instance(getInstanceProcAddr, instance, "vkGetDeviceProcAddr\0"u8);
        if (getDeviceProcAddr == null)
            return false;
        nint d = device.Device;

        GetExternalSemaphoreProperties = (delegate* unmanaged<nint, VkExternalSemaphoreInfo*, VkExternalSemaphoreProperties*, void>)Instance(getInstanceProcAddr, instance, "vkGetPhysicalDeviceExternalSemaphoreProperties\0"u8);
        CreateImage = (delegate* unmanaged<nint, VkImageCreateInfo*, void*, ulong*, int>)Device(getDeviceProcAddr, d, "vkCreateImage\0"u8);
        DestroyImage = (delegate* unmanaged<nint, ulong, void*, void>)Device(getDeviceProcAddr, d, "vkDestroyImage\0"u8);
        AllocateMemory = (delegate* unmanaged<nint, VkMemoryAllocateInfo*, void*, ulong*, int>)Device(getDeviceProcAddr, d, "vkAllocateMemory\0"u8);
        FreeMemory = (delegate* unmanaged<nint, ulong, void*, void>)Device(getDeviceProcAddr, d, "vkFreeMemory\0"u8);
        BindImageMemory = (delegate* unmanaged<nint, ulong, ulong, ulong, int>)Device(getDeviceProcAddr, d, "vkBindImageMemory\0"u8);
        CreateSemaphore = (delegate* unmanaged<nint, VkSemaphoreCreateInfo*, void*, ulong*, int>)Device(getDeviceProcAddr, d, "vkCreateSemaphore\0"u8);
        DestroySemaphore = (delegate* unmanaged<nint, ulong, void*, void>)Device(getDeviceProcAddr, d, "vkDestroySemaphore\0"u8);
        GetSemaphoreFd = (delegate* unmanaged<nint, VkSemaphoreGetFdInfo*, int*, int>)Device(getDeviceProcAddr, d, "vkGetSemaphoreFdKHR\0"u8);
        CmdPipelineBarrier = (delegate* unmanaged<nint, uint, uint, uint, uint, void*, uint, void*, uint, VkImageMemoryBarrier*, void>)Device(getDeviceProcAddr, d, "vkCmdPipelineBarrier\0"u8);
#if ANDROID
        GetHardwareBufferProperties = (delegate* unmanaged<nint, nint, VkHardwareBufferProperties*, int>)Device(getDeviceProcAddr, d, "vkGetAndroidHardwareBufferPropertiesANDROID\0"u8);
        CreateYcbcrConversion = (delegate* unmanaged<nint, VkYcbcrConversionCreateInfo*, void*, ulong*, int>)Device(getDeviceProcAddr, d, "vkCreateSamplerYcbcrConversion\0"u8);
        DestroyYcbcrConversion = (delegate* unmanaged<nint, ulong, void*, void>)Device(getDeviceProcAddr, d, "vkDestroySamplerYcbcrConversion\0"u8);
        CreateImageView = (delegate* unmanaged<nint, VkImageViewCreateInfo*, void*, ulong*, int>)Device(getDeviceProcAddr, d, "vkCreateImageView\0"u8);
        DestroyImageView = (delegate* unmanaged<nint, ulong, void*, void>)Device(getDeviceProcAddr, d, "vkDestroyImageView\0"u8);
        CreateSampler = (delegate* unmanaged<nint, VkSamplerCreateInfo*, void*, ulong*, int>)Device(getDeviceProcAddr, d, "vkCreateSampler\0"u8);
        DestroySampler = (delegate* unmanaged<nint, ulong, void*, void>)Device(getDeviceProcAddr, d, "vkDestroySampler\0"u8);
        CreateDescriptorSetLayout = (delegate* unmanaged<nint, VkDescriptorSetLayoutCreateInfo*, void*, ulong*, int>)Device(getDeviceProcAddr, d, "vkCreateDescriptorSetLayout\0"u8);
        DestroyDescriptorSetLayout = (delegate* unmanaged<nint, ulong, void*, void>)Device(getDeviceProcAddr, d, "vkDestroyDescriptorSetLayout\0"u8);
        CreatePipelineLayout = (delegate* unmanaged<nint, VkPipelineLayoutCreateInfo*, void*, ulong*, int>)Device(getDeviceProcAddr, d, "vkCreatePipelineLayout\0"u8);
        DestroyPipelineLayout = (delegate* unmanaged<nint, ulong, void*, void>)Device(getDeviceProcAddr, d, "vkDestroyPipelineLayout\0"u8);
        CreateDescriptorPool = (delegate* unmanaged<nint, VkDescriptorPoolCreateInfo*, void*, ulong*, int>)Device(getDeviceProcAddr, d, "vkCreateDescriptorPool\0"u8);
        DestroyDescriptorPool = (delegate* unmanaged<nint, ulong, void*, void>)Device(getDeviceProcAddr, d, "vkDestroyDescriptorPool\0"u8);
        AllocateDescriptorSets = (delegate* unmanaged<nint, VkDescriptorSetAllocateInfo*, ulong*, int>)Device(getDeviceProcAddr, d, "vkAllocateDescriptorSets\0"u8);
        UpdateDescriptorSets = (delegate* unmanaged<nint, uint, VkWriteDescriptorSet*, uint, void*, void>)Device(getDeviceProcAddr, d, "vkUpdateDescriptorSets\0"u8);
        CreateRenderPass = (delegate* unmanaged<nint, VkRenderPassCreateInfo*, void*, ulong*, int>)Device(getDeviceProcAddr, d, "vkCreateRenderPass\0"u8);
        DestroyRenderPass = (delegate* unmanaged<nint, ulong, void*, void>)Device(getDeviceProcAddr, d, "vkDestroyRenderPass\0"u8);
        CreateFramebuffer = (delegate* unmanaged<nint, VkFramebufferCreateInfo*, void*, ulong*, int>)Device(getDeviceProcAddr, d, "vkCreateFramebuffer\0"u8);
        DestroyFramebuffer = (delegate* unmanaged<nint, ulong, void*, void>)Device(getDeviceProcAddr, d, "vkDestroyFramebuffer\0"u8);
        CreateShaderModule = (delegate* unmanaged<nint, VkShaderModuleCreateInfo*, void*, ulong*, int>)Device(getDeviceProcAddr, d, "vkCreateShaderModule\0"u8);
        DestroyShaderModule = (delegate* unmanaged<nint, ulong, void*, void>)Device(getDeviceProcAddr, d, "vkDestroyShaderModule\0"u8);
        CreateGraphicsPipelines = (delegate* unmanaged<nint, ulong, uint, VkGraphicsPipelineCreateInfo*, void*, ulong*, int>)Device(getDeviceProcAddr, d, "vkCreateGraphicsPipelines\0"u8);
        DestroyPipeline = (delegate* unmanaged<nint, ulong, void*, void>)Device(getDeviceProcAddr, d, "vkDestroyPipeline\0"u8);
        CmdBeginRenderPass = (delegate* unmanaged<nint, VkRenderPassBeginInfo*, uint, void>)Device(getDeviceProcAddr, d, "vkCmdBeginRenderPass\0"u8);
        CmdEndRenderPass = (delegate* unmanaged<nint, void>)Device(getDeviceProcAddr, d, "vkCmdEndRenderPass\0"u8);
        CmdBindPipeline = (delegate* unmanaged<nint, uint, ulong, void>)Device(getDeviceProcAddr, d, "vkCmdBindPipeline\0"u8);
        CmdBindDescriptorSets = (delegate* unmanaged<nint, uint, ulong, uint, uint, ulong*, uint, uint*, void>)Device(getDeviceProcAddr, d, "vkCmdBindDescriptorSets\0"u8);
        CmdPushConstants = (delegate* unmanaged<nint, ulong, uint, uint, uint, void*, void>)Device(getDeviceProcAddr, d, "vkCmdPushConstants\0"u8);
        CmdSetViewport = (delegate* unmanaged<nint, uint, uint, VkViewport*, void>)Device(getDeviceProcAddr, d, "vkCmdSetViewport\0"u8);
        CmdSetScissor = (delegate* unmanaged<nint, uint, uint, VkRect2D*, void>)Device(getDeviceProcAddr, d, "vkCmdSetScissor\0"u8);
        CmdDraw = (delegate* unmanaged<nint, uint, uint, uint, uint, void>)Device(getDeviceProcAddr, d, "vkCmdDraw\0"u8);
#else
        GetFormatProperties = (delegate* unmanaged<nint, uint, VkFormatProperties2*, void>)Instance(getInstanceProcAddr, instance, "vkGetPhysicalDeviceFormatProperties2\0"u8);
        GetImageFormatProperties = (delegate* unmanaged<nint, VkImageFormatInfo*, VkImageFormatProperties2*, int>)Instance(getInstanceProcAddr, instance, "vkGetPhysicalDeviceImageFormatProperties2\0"u8);
        GetImageMemoryRequirements = (delegate* unmanaged<nint, ulong, VkMemoryRequirements*, void>)Device(getDeviceProcAddr, d, "vkGetImageMemoryRequirements\0"u8);
        GetMemoryFdProperties = (delegate* unmanaged<nint, uint, int, VkMemoryFdProperties*, int>)Device(getDeviceProcAddr, d, "vkGetMemoryFdPropertiesKHR\0"u8);
        CmdCopyImage = (delegate* unmanaged<nint, ulong, uint, ulong, uint, uint, VkImageCopy*, void>)Device(getDeviceProcAddr, d, "vkCmdCopyImage\0"u8);
#endif
        return GetExternalSemaphoreProperties != null && CreateImage != null && DestroyImage != null
            && AllocateMemory != null && FreeMemory != null && BindImageMemory != null && CreateSemaphore != null
            && DestroySemaphore != null && GetSemaphoreFd != null && CmdPipelineBarrier != null
#if ANDROID
            && GetHardwareBufferProperties != null && CreateYcbcrConversion != null
            && DestroyYcbcrConversion != null && CreateImageView != null && DestroyImageView != null
            && CreateSampler != null && DestroySampler != null && CreateDescriptorSetLayout != null
            && DestroyDescriptorSetLayout != null && CreatePipelineLayout != null && DestroyPipelineLayout != null
            && CreateDescriptorPool != null && DestroyDescriptorPool != null && AllocateDescriptorSets != null
            && UpdateDescriptorSets != null && CreateRenderPass != null && DestroyRenderPass != null
            && CreateFramebuffer != null && DestroyFramebuffer != null && CreateShaderModule != null
            && DestroyShaderModule != null && CreateGraphicsPipelines != null && DestroyPipeline != null
            && CmdBeginRenderPass != null && CmdEndRenderPass != null && CmdBindPipeline != null
            && CmdBindDescriptorSets != null && CmdPushConstants != null && CmdSetViewport != null
            && CmdSetScissor != null && CmdDraw != null;
#else
            && GetFormatProperties != null && GetImageFormatProperties != null && GetImageMemoryRequirements != null
            && GetMemoryFdProperties != null && CmdCopyImage != null;
#endif
    }

    /// <summary>
    /// Makes a semaphore that a submission signals and <see cref="ExportSyncFile"/> then exports as a sync file, each time;
    /// 0 where the device exports none.
    /// </summary>
    public readonly ulong CreateSyncFileSemaphore(in FujuVulkanDevice device)
    {
        VkExternalSemaphoreInfo query = new() { SType = Vk.StructExternalSemaphoreInfo, HandleType = Vk.ExternalSemaphoreSyncFd };
        VkExternalSemaphoreProperties properties = new() { SType = Vk.StructExternalSemaphoreProperties };
        GetExternalSemaphoreProperties(device.PhysicalDevice, &query, &properties);
        if ((properties.ExternalSemaphoreFeatures & Vk.ExternalSemaphoreExportable) == 0)
            return 0;
        VkExportSemaphoreCreateInfo export = new() { SType = Vk.StructExportSemaphoreCreateInfo, HandleTypes = Vk.ExternalSemaphoreSyncFd };
        VkSemaphoreCreateInfo create = new() { SType = Vk.StructSemaphoreCreateInfo, Next = &export };
        ulong semaphore;
        return CreateSemaphore(device.Device, &create, null, &semaphore) == Vk.Success ? semaphore : 0;
    }

    /// <summary>
    /// Exports the signal of the submission just made as a sync file, which the caller owns; -1 in
    /// <paramref name="syncFile"/> when it has been signalled already. False when the export fails.
    /// </summary>
    public readonly bool ExportSyncFile(nint device, ulong semaphore, out int syncFile)
    {
        VkSemaphoreGetFdInfo info = new()
        {
            SType = Vk.StructSemaphoreGetFdInfo,
            Semaphore = semaphore,
            HandleType = Vk.ExternalSemaphoreSyncFd,
        };
        int fd = -1;
        bool exported = GetSemaphoreFd(device, &info, &fd) == Vk.Success;
        syncFile = exported ? fd : -1;
        return exported;
    }

    private static void* Instance(delegate* unmanaged<nint, byte*, nint> get, nint instance, ReadOnlySpan<byte> name)
    {
        fixed (byte* n = name)
            return (void*)get(instance, n);
    }

    private static void* Device(delegate* unmanaged<nint, byte*, nint> get, nint device, ReadOnlySpan<byte> name)
    {
        fixed (byte* n = name)
            return (void*)get(device, n);
    }
}
