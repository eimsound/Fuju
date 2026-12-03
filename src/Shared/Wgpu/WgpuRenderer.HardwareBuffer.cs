#if ANDROID
using Fuju.Android.Interop;
using Fuju.Graphics;
using Fuju.Wgpu.Interop;
using static Fuju.Wgpu.Interop.WebGpu;

namespace Fuju.Wgpu;

/// <summary>
/// Android hardware buffers drawn into video textures on the GPU, without a copy through the CPU: the frames of
/// <c>MediaCodec</c> through an <c>AImageReader</c>. wgpu cannot sample such a buffer (its format is often one only
/// the driver knows, read through a Y'CbCr conversion), so the buffer is imported with Vulkan on wgpu's own device and
/// drawn into the video texture's RGBA texture by a render pass of the renderer's own, recorded through Fuju's patch to
/// wgpu-native (<c>fuju_vulkan.h</c>).
/// </summary>
/// <remarks>
/// wgpu tracks the layout of the texture but not what the Vulkan pass does. So each update is one submission of two
/// command buffers: a wgpu pass that clears the texture, which leaves it a render target in wgpu's tracking and in
/// <c>COLOR_ATTACHMENT_OPTIMAL</c>, and the Vulkan pass, which draws over it and leaves it in that layout. The next
/// frame that draws the texture then makes it a shader resource as wgpu expects. The buffer comes from the producer's
/// queue family (<c>VK_QUEUE_FAMILY_FOREIGN_EXT</c>) and goes back to it after the pass; the submission signals a
/// semaphore exported as a sync file, which the caller gives the producer with the buffer.
/// </remarks>
public sealed unsafe partial class WgpuRenderer
{
    private HardwareBufferDevice? _hardwareBuffers;
    private int _hardwareBufferGeneration = -1;

    /// <inheritdoc />
    public bool SupportsVideoHardwareBuffers
    {
        get
        {
            if (_disposed)
                return false;
            EnsureDevice();
            return HardwareBuffers() is not null;
        }
    }

    /// <inheritdoc />
    public int UpdateVideoTexture(TextureId texture, nint hardwareBuffer, PixelRect visible, VideoColorimetry colorimetry)
    {
        ThrowIfDisposed();
        EnsureDevice();
        ref TextureEntry entry = ref GetTexture(texture);
        if (entry.VideoMatrix is null)
            throw new ArgumentException("The texture is not a video texture.", nameof(texture));
        if (hardwareBuffer == 0)
            throw new ArgumentException("The hardware buffer is null.", nameof(hardwareBuffer));
        HardwareBufferDevice device = HardwareBuffers()
            ?? throw new NotSupportedException("This renderer does not draw hardware buffers.");

        HardwareBufferTarget target = device.TargetFor((int)texture.Value, entry.Texture, entry.Width, entry.Height);
        if (target.Holds(hardwareBuffer, colorimetry, out bool other) ? other : target.ImportCount == HardwareBufferDevice.MaxImports)
        {
            // A new producer (a new reader brings new buffers), or a buffer to read another way (the stream's
            // colorimetry changed): start again once the GPU is done with the imports made so far.
            WaitForGpu();
            device.ReleaseTarget((int)texture.Value);
            target = device.TargetFor((int)texture.Value, entry.Texture, entry.Width, entry.Height);
        }
        ref HardwareBufferImport import = ref device.ImportFor(target, hardwareBuffer, colorimetry);
        if (visible.IsEmpty || visible.X < 0 || visible.Y < 0 || visible.Right > import.Width || visible.Bottom > import.Height)
            throw new ArgumentOutOfRangeException(nameof(visible), "The visible part is empty or outside the buffer.");
        entry.VideoDirty = false; // Planes written before are older than this frame.

        WGPUCommandBuffer* commands = stackalloc WGPUCommandBuffer[2];
        WGPUCommandEncoder clear = wgpuDeviceCreateCommandEncoder(_context.Device, null);
        EndPass(BeginPass(clear, entry.View, WGPULoadOp.Clear, default));
        commands[0] = wgpuCommandEncoderFinish(clear, null);

        HardwareBufferRecording recording = new()
        {
            Import = import,
            Target = target.Framebuffer,
            RenderPass = device.RenderPass,
            Width = (uint)target.Width,
            Height = (uint)target.Height,
            QueueFamily = device.Vulkan.QueueFamilyIndex,
            Crop0 = (float)visible.Width / import.Width,
            Crop1 = (float)visible.Height / import.Height,
            Crop2 = (float)visible.X / import.Width,
            Crop3 = (float)visible.Y / import.Height,
        };
        WGPUCommandEncoder convert = wgpuDeviceCreateCommandEncoder(_context.Device, null);
        bool recorded;
        fixed (VkFunctions* functions = &device.Functions)
        {
            recording.Functions = functions;
            recorded = fujuCommandEncoderRecordVulkan(convert, &RecordHardwareBufferPass, &recording) != 0;
        }
        commands[1] = wgpuCommandEncoderFinish(convert, null);

        if (recorded && device.Semaphore != 0)
            fujuQueueAddVulkanSignalSemaphore(_context.Queue, device.Semaphore);
        if (recorded)
            wgpuQueueSubmit(_context.Queue, 2, commands);
        wgpuCommandBufferRelease(commands[0]);
        wgpuCommandBufferRelease(commands[1]);
        wgpuCommandEncoderRelease(clear);
        wgpuCommandEncoderRelease(convert);
        _context.ThrowIfFailed("drawing a hardware buffer into a video texture");
        if (!recorded)
            throw new InvalidOperationException("wgpu did not give a Vulkan command buffer to draw the hardware buffer with.");

        int fence = -1;
        if (device.Semaphore != 0)
        {
            VkSemaphoreGetFdInfo info = new()
            {
                SType = Vk.StructSemaphoreGetFdInfo,
                Semaphore = device.Semaphore,
                HandleType = Vk.ExternalSemaphoreSyncFd,
            };
            if (device.Functions.GetSemaphoreFd(device.Vulkan.Device, &info, &fence) == Vk.Success)
                return fence;
            fence = -1;
        }
        WaitForGpu();
        return fence;
    }

    /// <summary>Blocks until the GPU has finished everything submitted.</summary>
    private void WaitForGpu() => wgpuDevicePoll(_context.Device, 1, null);

    /// <summary>The device's hardware buffer objects, made once per device; null where buffers cannot be imported.</summary>
    private HardwareBufferDevice? HardwareBuffers()
    {
        if (_hardwareBufferGeneration == _context.Generation)
            return _hardwareBuffers;
        ReleaseHardwareBuffers(deviceLost: true);
        _hardwareBufferGeneration = _context.Generation;
        _hardwareBuffers = _context.Backend == WgpuBackend.Vulkan ? HardwareBufferDevice.Create(_context.Device) : null;
        return _hardwareBuffers;
    }

    partial void ReleaseHardwareBufferTarget(int texture)
    {
        // On a device made since (another renderer of a shared context recovered it), the objects go with the rest.
        if (_hardwareBuffers is { } device && _hardwareBufferGeneration == _context.Generation && device.HasTarget(texture))
        {
            WaitForGpu();
            device.ReleaseTarget(texture);
        }
    }

    partial void ReleaseHardwareBuffers(bool deviceLost)
    {
        if (_hardwareBuffers is not { } device)
            return;
        if (deviceLost || _hardwareBufferGeneration != _context.Generation)
        {
            device.Abandon(); // Its Vulkan device is gone with the old wgpu device.
        }
        else
        {
            WaitForGpu();
            device.Dispose();
        }
        _hardwareBuffers = null;
        _hardwareBufferGeneration = -1;
    }

    /// <summary>What the Vulkan pass needs, on the stack of <see cref="UpdateVideoTexture(TextureId, nint, PixelRect, VideoColorimetry)"/>.</summary>
    private struct HardwareBufferRecording
    {
        public VkFunctions* Functions;
        public HardwareBufferImport Import;
        public ulong Target;
        public ulong RenderPass;
        public uint Width, Height;
        public uint QueueFamily;
        public float Crop0, Crop1, Crop2, Crop3; // The vertex shader's scale and offset.
    }

    [System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void RecordHardwareBufferPass(void* userdata, nint commands)
    {
        HardwareBufferRecording* r = (HardwareBufferRecording*)userdata;
        VkFunctions* vk = r->Functions;

        VkImageMemoryBarrier barrier = new()
        {
            SType = Vk.StructImageMemoryBarrier,
            SrcAccessMask = 0,
            DstAccessMask = Vk.AccessShaderRead,
            OldLayout = Vk.LayoutUndefined,
            NewLayout = Vk.LayoutShaderReadOnly,
            SrcQueueFamilyIndex = Vk.QueueFamilyForeign,
            DstQueueFamilyIndex = r->QueueFamily,
            Image = r->Import.Image,
            SubresourceRange = new VkImageSubresourceRange { AspectMask = 1, LevelCount = 1, LayerCount = 1 },
        };
        vk->CmdPipelineBarrier(commands, Vk.StageTopOfPipe, Vk.StageFragmentShader, 0, 0, null, 0, null, 1, &barrier);

        VkRenderPassBeginInfo begin = new()
        {
            SType = Vk.StructRenderPassBeginInfo,
            RenderPass = r->RenderPass,
            Framebuffer = r->Target,
            Width = r->Width,
            Height = r->Height,
        };
        vk->CmdBeginRenderPass(commands, &begin, 0);
        vk->CmdBindPipeline(commands, 0, r->Import.Conversion->Pipeline);
        VkViewport viewport = new() { Width = r->Width, Height = r->Height, MaxDepth = 1 };
        vk->CmdSetViewport(commands, 0, 1, &viewport);
        VkRect2D scissor = new() { Width = r->Width, Height = r->Height };
        vk->CmdSetScissor(commands, 0, 1, &scissor);
        ulong set = r->Import.Set;
        vk->CmdBindDescriptorSets(commands, 0, r->Import.Conversion->PipelineLayout, 0, 1, &set, 0, null);
        vk->CmdPushConstants(commands, r->Import.Conversion->PipelineLayout, 0x1, 0, 16, &r->Crop0);
        vk->CmdDraw(commands, 3, 1, 0, 0);
        vk->CmdEndRenderPass(commands);

        // Back to the producer, which writes the buffer again once the sync file signals.
        barrier.SrcAccessMask = Vk.AccessShaderRead;
        barrier.DstAccessMask = 0;
        barrier.OldLayout = Vk.LayoutShaderReadOnly;
        barrier.NewLayout = Vk.LayoutGeneral;
        barrier.SrcQueueFamilyIndex = r->QueueFamily;
        barrier.DstQueueFamilyIndex = Vk.QueueFamilyForeign;
        vk->CmdPipelineBarrier(commands, Vk.StageFragmentShader, Vk.StageBottomOfPipe, 0, 0, null, 0, null, 1, &barrier);
    }

    /// <summary>The conversion of one kind of buffer: its Y'CbCr conversion, immutable sampler and pipeline.</summary>
    private struct HardwareBufferConversion
    {
        public uint Format;
        public ulong ExternalFormat;
        public uint Model, Range, XChromaOffset, YChromaOffset, ChromaFilter;
        public VkComponentMapping Components;
        public ulong YcbcrConversion, Sampler, SetLayout, PipelineLayout, Pipeline;
    }

    /// <summary>A buffer imported as a Vulkan image, kept while the producer cycles through its buffers.</summary>
    private struct HardwareBufferImport
    {
        public nint Buffer;
        public uint Width, Height;
        public ulong Image, Memory, View, Set;
        public HardwareBufferConversion* Conversion;
        public VideoColorimetry Colorimetry;
    }

    /// <summary>A video texture drawn into: a view and framebuffer of wgpu's image, and the buffers imported for it.</summary>
    private sealed class HardwareBufferTarget
    {
        public ulong Image, View, Framebuffer, DescriptorPool;
        public int Width, Height;
        public readonly HardwareBufferImport[] Imports = new HardwareBufferImport[HardwareBufferDevice.MaxImports];
        public int ImportCount;

        /// <summary>Whether the buffer has been imported, and if so whether with another colorimetry.</summary>
        public bool Holds(nint buffer, VideoColorimetry colorimetry, out bool other)
        {
            for (int i = 0; i < ImportCount; i++)
            {
                if (Imports[i].Buffer == buffer)
                {
                    other = Imports[i].Colorimetry != colorimetry;
                    return true;
                }
            }
            other = false;
            return false;
        }
    }

    /// <summary>The Vulkan objects of one device shared by every video texture.</summary>
    private sealed class HardwareBufferDevice : IDisposable
    {
        /// <summary>Buffers kept per texture; a producer cycles through a few (a new reader brings new ones).</summary>
        public const int MaxImports = 8;

        private const int MaxConversions = 16; // Kinds of buffer times colorimetries: a few in practice.

        public FujuVulkanDevice Vulkan;
        public VkFunctions Functions;
        public ulong RenderPass;
        public ulong Semaphore;
        private ulong _vertex, _fragment;
        private readonly HardwareBufferConversion* _conversions = (HardwareBufferConversion*)System.Runtime.InteropServices.NativeMemory.AllocZeroed((nuint)(MaxConversions * sizeof(HardwareBufferConversion)));
        private int _conversionCount;
        private readonly Dictionary<int, HardwareBufferTarget> _targets = [];

        private nint Device => Vulkan.Device;

        public static HardwareBufferDevice? Create(WGPUDevice wgpuDevice)
        {
            FujuVulkanDevice vulkan;
            if (fujuDeviceGetVulkan(wgpuDevice, &vulkan) == 0 || vulkan.AndroidHardwareBuffer == 0)
                return null;
            HardwareBufferDevice device = new() { Vulkan = vulkan };
            if (!device.Functions.Load(vulkan) || !device.CreateShared())
            {
                device.Dispose();
                return null;
            }
            return device;
        }

        private bool CreateShared()
        {
            VkAttachmentDescription attachment = new()
            {
                Format = Vk.FormatR8G8B8A8Unorm, // WgpuRenderer.LayerFormat.
                Samples = 1,
                LoadOp = 2, // DONT_CARE: the pass covers every pixel.
                StoreOp = 0,
                StencilLoadOp = 2,
                StencilStoreOp = 1,
                InitialLayout = Vk.LayoutColorAttachment,
                FinalLayout = Vk.LayoutColorAttachment,
            };
            VkAttachmentReference reference = new() { Attachment = 0, Layout = Vk.LayoutColorAttachment };
            VkSubpassDescription subpass = new() { ColorAttachmentCount = 1, ColorAttachments = &reference };
            VkSubpassDependency* dependencies = stackalloc VkSubpassDependency[2];
            // After wgpu's clear of the same texture; before the frame that samples it (wgpu's own barrier also waits).
            dependencies[0] = new VkSubpassDependency
            {
                SrcSubpass = Vk.SubpassExternal,
                DstSubpass = 0,
                SrcStageMask = Vk.StageColorAttachmentOutput,
                DstStageMask = Vk.StageColorAttachmentOutput,
                SrcAccessMask = Vk.AccessColorAttachmentWrite,
                DstAccessMask = Vk.AccessColorAttachmentWrite,
            };
            dependencies[1] = new VkSubpassDependency
            {
                SrcSubpass = 0,
                DstSubpass = Vk.SubpassExternal,
                SrcStageMask = Vk.StageColorAttachmentOutput,
                DstStageMask = Vk.StageFragmentShader,
                SrcAccessMask = Vk.AccessColorAttachmentWrite,
                DstAccessMask = Vk.AccessShaderRead,
            };
            VkRenderPassCreateInfo pass = new()
            {
                SType = Vk.StructRenderPassCreateInfo,
                AttachmentCount = 1,
                Attachments = &attachment,
                SubpassCount = 1,
                Subpasses = &subpass,
                DependencyCount = 2,
                Dependencies = dependencies,
            };
            ulong renderPass;
            if (Functions.CreateRenderPass(Device, &pass, null, &renderPass) != Vk.Success)
                return false;
            RenderPass = renderPass;

            _vertex = CreateShader(HardwareBufferShaders.Vertex);
            _fragment = CreateShader(HardwareBufferShaders.Fragment);
            if (_vertex == 0 || _fragment == 0)
                return false;

            // A semaphore the submission signals, exported as a sync file each time; without one, updates wait.
            VkExternalSemaphoreInfo query = new() { SType = Vk.StructExternalSemaphoreInfo, HandleType = Vk.ExternalSemaphoreSyncFd };
            VkExternalSemaphoreProperties properties = new() { SType = Vk.StructExternalSemaphoreProperties };
            Functions.GetExternalSemaphoreProperties(Vulkan.PhysicalDevice, &query, &properties);
            if ((properties.ExternalSemaphoreFeatures & Vk.ExternalSemaphoreExportable) != 0)
            {
                VkExportSemaphoreCreateInfo export = new() { SType = Vk.StructExportSemaphoreCreateInfo, HandleTypes = Vk.ExternalSemaphoreSyncFd };
                VkSemaphoreCreateInfo create = new() { SType = Vk.StructSemaphoreCreateInfo, Next = &export };
                ulong semaphore;
                if (Functions.CreateSemaphore(Device, &create, null, &semaphore) == Vk.Success)
                    Semaphore = semaphore;
            }
            return true;
        }

        private ulong CreateShader(ReadOnlySpan<uint> code)
        {
            fixed (uint* words = code)
            {
                VkShaderModuleCreateInfo info = new()
                {
                    SType = Vk.StructShaderModuleCreateInfo,
                    CodeSize = (nuint)(code.Length * sizeof(uint)),
                    Code = words,
                };
                ulong module;
                return Functions.CreateShaderModule(Device, &info, null, &module) == Vk.Success ? module : 0;
            }
        }

        public bool HasTarget(int texture) => _targets.ContainsKey(texture);

        /// <summary>The texture's target, made again when wgpu's image changed (a texture made again after a reset).</summary>
        public HardwareBufferTarget TargetFor(int texture, WGPUTexture wgpuTexture, int width, int height)
        {
            ulong image = fujuTextureGetVulkanImage(wgpuTexture);
            if (image == 0)
                throw new InvalidOperationException("The video texture has no Vulkan image.");
            if (_targets.TryGetValue(texture, out HardwareBufferTarget? target) && target.Image == image)
                return target;
            if (target is not null)
                ReleaseTarget(texture);

            target = new HardwareBufferTarget { Image = image, Width = width, Height = height };
            _targets[texture] = target;
            VkImageViewCreateInfo view = new()
            {
                SType = Vk.StructImageViewCreateInfo,
                Image = image,
                ViewType = 1,
                Format = Vk.FormatR8G8B8A8Unorm,
                SubresourceRange = new VkImageSubresourceRange { AspectMask = 1, LevelCount = 1, LayerCount = 1 },
            };
            ulong handle;
            Check(Functions.CreateImageView(Device, &view, null, &handle), "an image view of the video texture");
            target.View = handle;
            ulong attachment = handle;
            VkFramebufferCreateInfo framebuffer = new()
            {
                SType = Vk.StructFramebufferCreateInfo,
                RenderPass = RenderPass,
                AttachmentCount = 1,
                Attachments = &attachment,
                Width = (uint)width,
                Height = (uint)height,
                Layers = 1,
            };
            Check(Functions.CreateFramebuffer(Device, &framebuffer, null, &handle), "a framebuffer of the video texture");
            target.Framebuffer = handle;
            // A combined image sampler with a Y'CbCr conversion may take a few descriptors (three planes at most).
            VkDescriptorPoolSize size = new() { Type = 1, DescriptorCount = MaxImports * 3 };
            VkDescriptorPoolCreateInfo pool = new()
            {
                SType = Vk.StructDescriptorPoolCreateInfo,
                MaxSets = MaxImports,
                PoolSizeCount = 1,
                PoolSizes = &size,
            };
            Check(Functions.CreateDescriptorPool(Device, &pool, null, &handle), "a descriptor pool");
            target.DescriptorPool = handle;
            return target;
        }

        /// <summary>The buffer's import for the target, made the first time the buffer is seen.</summary>
        public ref HardwareBufferImport ImportFor(HardwareBufferTarget target, nint buffer, VideoColorimetry colorimetry)
        {
            for (int i = 0; i < target.ImportCount; i++)
            {
                if (target.Imports[i].Buffer == buffer && target.Imports[i].Colorimetry == colorimetry)
                    return ref target.Imports[i];
            }
            if (target.ImportCount == MaxImports)
                throw new InvalidOperationException("Too many hardware buffers for one video texture.");

            ref HardwareBufferImport import = ref target.Imports[target.ImportCount];
            import = default;
            try
            {
                Import(target, buffer, colorimetry, ref import);
            }
            catch
            {
                DestroyImport(ref import);
                throw;
            }
            target.ImportCount++;
            return ref import;
        }

        private void Import(HardwareBufferTarget target, nint buffer, VideoColorimetry colorimetry, ref HardwareBufferImport import)
        {
            AndroidNative.AHardwareBuffer_describe(buffer, out uint width, out uint height);
            if (width == 0 || height == 0)
                throw new InvalidOperationException("The hardware buffer has no size.");

            VkHardwareBufferFormatProperties format = new() { SType = Vk.StructHardwareBufferFormatProperties };
            VkHardwareBufferProperties properties = new() { SType = Vk.StructHardwareBufferProperties, Next = &format };
            Check(Functions.GetHardwareBufferProperties(Device, buffer, &properties), "the hardware buffer's properties");
            HardwareBufferConversion* conversion = ConversionFor(in format, colorimetry);

            VkExternalFormat external = new() { SType = Vk.StructExternalFormat, ExternalFormat = format.Format == Vk.FormatUndefined ? format.ExternalFormat : 0 };
            VkExternalMemoryImageCreateInfo memoryImage = new() { SType = Vk.StructExternalMemoryImageCreateInfo, Next = &external, HandleTypes = Vk.ExternalMemoryAndroidHardwareBuffer };
            VkImageCreateInfo image = new()
            {
                SType = Vk.StructImageCreateInfo,
                Next = &memoryImage,
                ImageType = 1,
                Format = format.Format,
                Extent = new VkExtent3D { Width = width, Height = height, Depth = 1 },
                MipLevels = 1,
                ArrayLayers = 1,
                Samples = 1,
                Tiling = 0,
                Usage = 0x4, // SAMPLED
                InitialLayout = Vk.LayoutUndefined,
            };
            ulong handle;
            Check(Functions.CreateImage(Device, &image, null, &handle), "an image of the hardware buffer");
            import.Image = handle;

            VkImportHardwareBufferInfo importInfo = new() { SType = Vk.StructImportHardwareBufferInfo, Buffer = buffer };
            VkMemoryDedicatedAllocateInfo dedicated = new() { SType = Vk.StructMemoryDedicatedAllocateInfo, Next = &importInfo, Image = import.Image };
            VkMemoryAllocateInfo allocate = new()
            {
                SType = Vk.StructMemoryAllocateInfo,
                Next = &dedicated,
                AllocationSize = properties.AllocationSize,
                MemoryTypeIndex = (uint)System.Numerics.BitOperations.TrailingZeroCount(properties.MemoryTypeBits),
            };
            Check(Functions.AllocateMemory(Device, &allocate, null, &handle), "memory of the hardware buffer");
            import.Memory = handle;
            Check(Functions.BindImageMemory(Device, import.Image, import.Memory, 0), "the hardware buffer's memory");

            VkYcbcrConversionInfo conversionInfo = new() { SType = Vk.StructYcbcrConversionInfo, Conversion = conversion->YcbcrConversion };
            VkImageViewCreateInfo view = new()
            {
                SType = Vk.StructImageViewCreateInfo,
                Next = &conversionInfo,
                Image = import.Image,
                ViewType = 1,
                Format = format.Format,
                SubresourceRange = new VkImageSubresourceRange { AspectMask = 1, LevelCount = 1, LayerCount = 1 },
            };
            Check(Functions.CreateImageView(Device, &view, null, &handle), "a view of the hardware buffer");
            import.View = handle;

            ulong layout = conversion->SetLayout;
            VkDescriptorSetAllocateInfo allocateSet = new()
            {
                SType = Vk.StructDescriptorSetAllocateInfo,
                DescriptorPool = target.DescriptorPool,
                DescriptorSetCount = 1,
                SetLayouts = &layout,
            };
            Check(Functions.AllocateDescriptorSets(Device, &allocateSet, &handle), "a descriptor set");
            import.Set = handle;
            VkDescriptorImageInfo imageInfo = new() { ImageView = import.View, ImageLayout = Vk.LayoutShaderReadOnly };
            VkWriteDescriptorSet write = new()
            {
                SType = Vk.StructWriteDescriptorSet,
                DstSet = import.Set,
                DescriptorCount = 1,
                DescriptorType = 1,
                ImageInfo = &imageInfo,
            };
            Functions.UpdateDescriptorSets(Device, 1, &write, 0, null);

            import.Buffer = buffer;
            import.Width = width;
            import.Height = height;
            import.Conversion = conversion;
            import.Colorimetry = colorimetry;
        }

        /// <summary>The conversion for a kind of buffer read with a colorimetry, made the first time it is needed.</summary>
        /// <remarks>
        /// The matrix and range are the caller's, as for planes, not the driver's suggestion, which is not always the
        /// stream's (the emulator suggests full range for limited-range video). A buffer of RGB pixels, which the
        /// driver suggests reading without a model, is read as it is.
        /// </remarks>
        private HardwareBufferConversion* ConversionFor(in VkHardwareBufferFormatProperties format, VideoColorimetry colorimetry)
        {
            uint filter = (format.FormatFeatures & Vk.FormatFeatureYcbcrLinearFilter) != 0 ? 1u : 0u;
            uint model = format.SuggestedYcbcrModel, range = format.SuggestedYcbcrRange;
            if (model != 0) // VK_SAMPLER_YCBCR_MODEL_CONVERSION_RGB_IDENTITY: RGB pixels.
            {
                model = colorimetry.Matrix switch
                {
                    VideoColorMatrix.Bt709 => 2u, // YCBCR_709
                    VideoColorMatrix.Bt2020 => 4u, // YCBCR_2020
                    _ => 3u, // YCBCR_601
                };
                range = colorimetry.Range == VideoColorRange.Full ? 0u : 1u; // ITU_FULL, ITU_NARROW
            }
            for (int i = 0; i < _conversionCount; i++)
            {
                HardwareBufferConversion* c = &_conversions[i];
                if (c->Format == format.Format && c->ExternalFormat == format.ExternalFormat && c->Model == model
                    && c->Range == range && c->XChromaOffset == format.SuggestedXChromaOffset
                    && c->YChromaOffset == format.SuggestedYChromaOffset && c->ChromaFilter == filter
                    && c->Components.R == format.Components.R && c->Components.G == format.Components.G
                    && c->Components.B == format.Components.B && c->Components.A == format.Components.A)
                    return c;
            }
            if (_conversionCount == MaxConversions)
                throw new InvalidOperationException("Too many kinds of hardware buffer.");

            HardwareBufferConversion* conversion = &_conversions[_conversionCount];
            *conversion = new HardwareBufferConversion
            {
                Format = format.Format,
                ExternalFormat = format.ExternalFormat,
                Model = model,
                Range = range,
                XChromaOffset = format.SuggestedXChromaOffset,
                YChromaOffset = format.SuggestedYChromaOffset,
                ChromaFilter = filter,
                Components = format.Components,
            };
            try
            {
                CreateConversion(conversion);
            }
            catch
            {
                DestroyConversion(conversion);
                throw;
            }
            _conversionCount++;
            return conversion;
        }

        private void CreateConversion(HardwareBufferConversion* c)
        {
            VkExternalFormat external = new() { SType = Vk.StructExternalFormat, ExternalFormat = c->Format == Vk.FormatUndefined ? c->ExternalFormat : 0 };
            VkYcbcrConversionCreateInfo create = new()
            {
                SType = Vk.StructYcbcrConversionCreateInfo,
                Next = &external,
                Format = c->Format,
                YcbcrModel = c->Model,
                YcbcrRange = c->Range,
                Components = c->Components,
                XChromaOffset = c->XChromaOffset,
                YChromaOffset = c->YChromaOffset,
                ChromaFilter = c->ChromaFilter,
            };
            Check(Functions.CreateYcbcrConversion(Device, &create, null, &c->YcbcrConversion), "a Y'CbCr conversion");

            VkYcbcrConversionInfo conversionInfo = new() { SType = Vk.StructYcbcrConversionInfo, Conversion = c->YcbcrConversion };
            VkSamplerCreateInfo sampler = new()
            {
                SType = Vk.StructSamplerCreateInfo,
                Next = &conversionInfo,
                MagFilter = c->ChromaFilter,
                MinFilter = c->ChromaFilter,
                AddressModeU = 2,
                AddressModeV = 2,
                AddressModeW = 2,
                MaxAnisotropy = 1,
            };
            Check(Functions.CreateSampler(Device, &sampler, null, &c->Sampler), "a sampler");

            ulong immutable = c->Sampler;
            VkDescriptorSetLayoutBinding binding = new() { DescriptorType = 1, DescriptorCount = 1, StageFlags = 0x10, ImmutableSamplers = &immutable };
            VkDescriptorSetLayoutCreateInfo setLayout = new() { SType = Vk.StructDescriptorSetLayoutCreateInfo, BindingCount = 1, Bindings = &binding };
            Check(Functions.CreateDescriptorSetLayout(Device, &setLayout, null, &c->SetLayout), "a descriptor set layout");

            ulong set = c->SetLayout;
            VkPushConstantRange crop = new() { StageFlags = 0x1, Size = 16 };
            VkPipelineLayoutCreateInfo pipelineLayout = new()
            {
                SType = Vk.StructPipelineLayoutCreateInfo,
                SetLayoutCount = 1,
                SetLayouts = &set,
                PushConstantRangeCount = 1,
                PushConstantRanges = &crop,
            };
            Check(Functions.CreatePipelineLayout(Device, &pipelineLayout, null, &c->PipelineLayout), "a pipeline layout");

            VkPipelineShaderStageCreateInfo* stages = stackalloc VkPipelineShaderStageCreateInfo[2];
            fixed (byte* main = "main\0"u8)
            {
                stages[0] = new VkPipelineShaderStageCreateInfo { SType = Vk.StructPipelineShaderStage, Stage = 0x1, Module = _vertex, Name = main };
                stages[1] = new VkPipelineShaderStageCreateInfo { SType = Vk.StructPipelineShaderStage, Stage = 0x10, Module = _fragment, Name = main };
                VkPipelineVertexInputStateCreateInfo vertexInput = new() { SType = Vk.StructPipelineVertexInput };
                VkPipelineInputAssemblyStateCreateInfo assembly = new() { SType = Vk.StructPipelineInputAssembly, Topology = 3 };
                VkPipelineViewportStateCreateInfo viewport = new() { SType = Vk.StructPipelineViewport, ViewportCount = 1, ScissorCount = 1 };
                VkPipelineRasterizationStateCreateInfo raster = new() { SType = Vk.StructPipelineRasterization, LineWidth = 1 };
                VkPipelineMultisampleStateCreateInfo multisample = new() { SType = Vk.StructPipelineMultisample, RasterizationSamples = 1 };
                VkPipelineColorBlendAttachmentState blendAttachment = new() { ColorWriteMask = 0xF };
                VkPipelineColorBlendStateCreateInfo blend = new() { SType = Vk.StructPipelineColorBlend, AttachmentCount = 1, Attachments = &blendAttachment };
                uint* dynamic = stackalloc uint[] { 0, 1 }; // VIEWPORT, SCISSOR
                VkPipelineDynamicStateCreateInfo dynamicState = new() { SType = Vk.StructPipelineDynamic, DynamicStateCount = 2, DynamicStates = dynamic };
                VkGraphicsPipelineCreateInfo pipeline = new()
                {
                    SType = Vk.StructGraphicsPipelineCreateInfo,
                    StageCount = 2,
                    Stages = stages,
                    VertexInputState = &vertexInput,
                    InputAssemblyState = &assembly,
                    ViewportState = &viewport,
                    RasterizationState = &raster,
                    MultisampleState = &multisample,
                    ColorBlendState = &blend,
                    DynamicState = &dynamicState,
                    Layout = c->PipelineLayout,
                    RenderPass = RenderPass,
                    BasePipelineIndex = -1,
                };
                Check(Functions.CreateGraphicsPipelines(Device, 0, 1, &pipeline, null, &c->Pipeline), "the conversion pipeline");
            }
        }

        /// <summary>Releases a texture's target and imports; the GPU must have finished with them.</summary>
        public void ReleaseTarget(int texture)
        {
            if (!_targets.Remove(texture, out HardwareBufferTarget? target))
                return;
            for (int i = 0; i < target.ImportCount; i++)
                DestroyImport(ref target.Imports[i]);
            target.ImportCount = 0;
            if (target.DescriptorPool != 0)
                Functions.DestroyDescriptorPool(Device, target.DescriptorPool, null);
            if (target.Framebuffer != 0)
                Functions.DestroyFramebuffer(Device, target.Framebuffer, null);
            if (target.View != 0)
                Functions.DestroyImageView(Device, target.View, null);
        }

        private void DestroyImport(ref HardwareBufferImport import)
        {
            // The descriptor set goes with the target's pool.
            if (import.View != 0)
                Functions.DestroyImageView(Device, import.View, null);
            if (import.Image != 0)
                Functions.DestroyImage(Device, import.Image, null);
            if (import.Memory != 0)
                Functions.FreeMemory(Device, import.Memory, null);
            import = default;
        }

        private void DestroyConversion(HardwareBufferConversion* c)
        {
            if (c->Pipeline != 0)
                Functions.DestroyPipeline(Device, c->Pipeline, null);
            if (c->PipelineLayout != 0)
                Functions.DestroyPipelineLayout(Device, c->PipelineLayout, null);
            if (c->SetLayout != 0)
                Functions.DestroyDescriptorSetLayout(Device, c->SetLayout, null);
            if (c->Sampler != 0)
                Functions.DestroySampler(Device, c->Sampler, null);
            if (c->YcbcrConversion != 0)
                Functions.DestroyYcbcrConversion(Device, c->YcbcrConversion, null);
            *c = default;
        }

        /// <summary>Releases everything; the GPU must have finished with it, or the device be lost.</summary>
        public void Dispose()
        {
            if (Functions.DestroyRenderPass == null)
            {
                System.Runtime.InteropServices.NativeMemory.Free(_conversions);
                return;
            }
            while (_targets.Count > 0)
            {
                using Dictionary<int, HardwareBufferTarget>.Enumerator first = _targets.GetEnumerator();
                first.MoveNext();
                ReleaseTarget(first.Current.Key);
            }
            for (int i = 0; i < _conversionCount; i++)
                DestroyConversion(&_conversions[i]);
            _conversionCount = 0;
            System.Runtime.InteropServices.NativeMemory.Free(_conversions);
            if (_vertex != 0)
                Functions.DestroyShaderModule(Device, _vertex, null);
            if (_fragment != 0)
                Functions.DestroyShaderModule(Device, _fragment, null);
            if (RenderPass != 0)
                Functions.DestroyRenderPass(Device, RenderPass, null);
            if (Semaphore != 0)
                Functions.DestroySemaphore(Device, Semaphore, null);
            RenderPass = Semaphore = _vertex = _fragment = 0;
        }

        /// <summary>Forgets the objects of a device that is gone, freeing only this side's memory.</summary>
        public void Abandon()
        {
            _targets.Clear();
            _conversionCount = 0;
            System.Runtime.InteropServices.NativeMemory.Free(_conversions);
            Functions = default;
        }

        private static void Check(int result, string what)
        {
            if (result != Vk.Success)
                throw new InvalidOperationException($"Vulkan could not make {what} (VkResult {result}).");
        }
    }
}
#endif
