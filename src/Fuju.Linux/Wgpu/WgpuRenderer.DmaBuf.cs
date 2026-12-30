using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Fuju.Graphics;
using Fuju.Linux.Interop;
using Fuju.Wgpu.Interop;
using static Fuju.Wgpu.Interop.WebGpu;

namespace Fuju.Wgpu;

/// <summary>
/// Linux DMA-BUFs as external textures: the frames of a camera (PipeWire, V4L2), of a decoder (VA-API) or of another
/// graphics device, without a copy through the CPU. wgpu imports none, so each plane is imported with Vulkan on wgpu's own
/// device, as an image of its DRM format modifier, and copied into a wgpu texture by commands of the renderer's own,
/// recorded through Fuju's patch to wgpu-native (<c>fuju_vulkan.h</c>). An RGB surface is copied into the texture that is
/// drawn; a YUV one into the planes of a video texture, which the next frame turns into RGB as it does planes written from
/// the CPU (<c>WgpuRenderer.Video.cs</c>).
/// </summary>
/// <remarks>
/// <para>
/// wgpu tracks the layout of its textures but not what the Vulkan commands do. So each copy is preceded, in the same
/// submission, by a wgpu write of one texel to each destination, which leaves it a copy destination in wgpu's tracking and
/// in <c>TRANSFER_DST_OPTIMAL</c>; the Vulkan copy writes over it and leaves it in that layout. The buffer comes from its
/// producer's queue family (<c>VK_QUEUE_FAMILY_FOREIGN_EXT</c>) and goes back to it after the copy.
/// </para>
/// <para>
/// Vulkan does not follow the fences a DMA-BUF carries, so the renderer does: it waits for the producer's with
/// <c>poll</c>, and gives the buffer the submission's as a sync file, waiting for the GPU where the kernel takes none.
/// </para>
/// </remarks>
public sealed unsafe partial class WgpuRenderer
{
    /// <summary>How long to wait for a producer's GPU to finish writing a buffer.</summary>
    // Source: ExternalTextureSync.KeyedMutex's default timeout.
    private const int ProducerTimeoutMilliseconds = 100;

    private DmaBufDevice? _dmaBufs;
    private int _dmaBufGeneration = -1;

    /// <inheritdoc />
    public bool SupportsExternalTexture(ExternalTextureKind kind)
    {
        if (kind != ExternalTextureKind.DmaBuf || _disposed)
            return false;
        EnsureDevice();
        return DmaBufs() is not null;
    }

    /// <inheritdoc />
    public ulong[] GetDmaBufModifiers(ExternalTexturePixelFormat pixelFormat)
    {
        if (_disposed)
            return [];
        EnsureDevice();
        return DmaBufs()?.Modifiers(pixelFormat) ?? [];
    }

    /// <inheritdoc />
    /// <remarks>The copy is submitted before this returns; a YUV surface is converted at the start of the next frame.</remarks>
    public TextureId ImportExternalTexture(in ExternalTextureDescriptor descriptor)
    {
        DmaBufDevice device = PrepareImport(in descriptor);
        TextureEntry entry = CreateSurfaceEntry(in descriptor);
        var surfaces = new DmaBufSurfaces();
        bool shown;
        try
        {
            shown = CopySurface(device, surfaces, in entry, in descriptor);
        }
        catch
        {
            device.Release(surfaces);
            ReleaseTexture(ref entry);
            throw;
        }
        TextureId texture = AddTexture(in entry);
        device.Surfaces[(int)texture.Value] = surfaces;
        if (shown && descriptor.IsYuv)
            MarkSurfaceDirty(texture, descriptor.Colorimetry);
        return texture;
    }

    /// <inheritdoc />
    public void ReplaceExternalTexture(TextureId texture, in ExternalTextureDescriptor descriptor)
    {
        DmaBufDevice device = PrepareImport(in descriptor);
        ref TextureEntry entry = ref GetTexture(texture);
        if (!entry.IsExternal)
            throw new InvalidOperationException("Only external textures can be replaced via ReplaceExternalTexture.");

        int id = (int)texture.Value;
        if (device.Surfaces.TryGetValue(id, out DmaBufSurfaces? surfaces) && Fits(in entry, in descriptor))
        {
            if (CopySurface(device, surfaces, in entry, in descriptor) && descriptor.IsYuv)
                MarkSurfaceDirty(texture, descriptor.Colorimetry);
            return;
        }

        // Another size or format: other textures to copy to, and none of the buffers imported so far.
        TextureEntry next = CreateSurfaceEntry(in descriptor);
        var nextSurfaces = new DmaBufSurfaces();
        bool shown;
        try
        {
            shown = CopySurface(device, nextSurfaces, in next, in descriptor);
        }
        catch
        {
            device.Release(nextSurfaces);
            ReleaseTexture(ref next);
            throw;
        }
        ReleaseImportedBuffers(id);
        ReleaseTexture(ref entry);
        entry = next;
        device.Surfaces[id] = nextSurfaces;
        if (shown && descriptor.IsYuv)
            MarkSurfaceDirty(texture, descriptor.Colorimetry);
    }

    private DmaBufDevice PrepareImport(in ExternalTextureDescriptor descriptor)
    {
        ThrowIfDisposed();
        if (!descriptor.IsValid)
            throw new ArgumentException("External texture descriptor must specify a valid handle and positive dimensions.", nameof(descriptor));
        if (!SupportsExternalTexture(descriptor.Kind))
            throw new NotSupportedException("This renderer does not import external textures of this kind.");
        if (descriptor.Sync.Kind != ExternalTextureSyncKind.None)
            throw new NotSupportedException("Only Direct3D 11 honours an external texture's synchronisation; a DMA-BUF carries its own fences.");
        if (descriptor.Width > MaxTextureSize || descriptor.Height > MaxTextureSize)
            throw new ArgumentOutOfRangeException(nameof(descriptor), "Texture dimensions must be between 1 and MaxTextureSize.");
        return DmaBufs()!;
    }

    /// <summary>Makes the textures a surface is copied to: a video texture's for a YUV surface, else one of the surface's channel order.</summary>
    private TextureEntry CreateSurfaceEntry(in ExternalTextureDescriptor descriptor)
    {
        TextureEntry entry = new()
        {
            Width = descriptor.Width,
            Height = descriptor.Height,
            Format = TextureFormat.Rgba8Premultiplied, // What the alpha holds is the sprite's (PolySprite.Alpha).
            IsExternal = true,
        };
        if (descriptor.IsYuv)
        {
            entry.WgpuFormat = LayerFormat;
            entry.VideoMatrix = new float[12];
            entry.VideoFormat = descriptor.PixelFormat == ExternalTexturePixelFormat.Yuy2 ? VideoPixelFormat.Yuy2 : VideoPixelFormat.Nv12;
            CreateVideoObjects(ref entry);
        }
        else
        {
            entry.WgpuFormat = ExternalFormat(descriptor.PixelFormat);
            CreateTextureObjects(ref entry, mipmapped: false);
        }
        _context.ThrowIfFailed("creating an external texture");
        return entry;
    }

    private static WGPUTextureFormat ExternalFormat(ExternalTexturePixelFormat format) => format switch
    {
        ExternalTexturePixelFormat.Bgra8Unorm => WGPUTextureFormat.BGRA8Unorm,
        ExternalTexturePixelFormat.Rgba8Unorm => WGPUTextureFormat.RGBA8Unorm,
        _ => throw new ArgumentOutOfRangeException(nameof(format)),
    };

    /// <summary>Whether the textures made for one surface take another.</summary>
    private static bool Fits(in TextureEntry entry, in ExternalTextureDescriptor descriptor) =>
        entry.Width == descriptor.Width && entry.Height == descriptor.Height
        && (descriptor.IsYuv
            ? entry.VideoMatrix is not null && entry.VideoFormat == (descriptor.PixelFormat == ExternalTexturePixelFormat.Yuy2 ? VideoPixelFormat.Yuy2 : VideoPixelFormat.Nv12)
            : entry.VideoMatrix is null && entry.WgpuFormat == ExternalFormat(descriptor.PixelFormat));

    private void MarkSurfaceDirty(TextureId texture, VideoColorimetry colorimetry)
    {
        ref TextureEntry entry = ref _textures[(int)texture.Value];
        colorimetry.ToRgbMatrix(entry.VideoMatrix);
        MarkVideoDirty(ref entry, texture);
    }

    /// <summary>
    /// Copies a surface into an entry's textures, importing its buffers the first time they are seen. False when the
    /// producer did not finish writing in time: nothing is copied then.
    /// </summary>
    private bool CopySurface(DmaBufDevice device, DmaBufSurfaces surfaces, in TextureEntry entry, in ExternalTextureDescriptor descriptor)
    {
        DmaBufKey key = DmaBufKey.Of(descriptor.DmaBuf);
        int index = surfaces.IndexOf(in key);
        if (index < 0)
        {
            if (surfaces.Count == DmaBufSurfaces.Capacity)
            {
                // The producer brought new buffers: start again once the GPU is done with the ones imported so far.
                WaitForGpu();
                device.Release(surfaces);
            }
            index = device.Import(surfaces, in key, in descriptor);
        }
        if (!WaitForProducer(descriptor.DmaBuf))
            return false;

        // One texel each, so that wgpu holds the textures as copy destinations when the Vulkan commands run.
        ReadOnlySpan<byte> texel = [0, 0, 0, 0];
        DmaBufRecording recording = new() { QueueFamily = device.Vulkan.QueueFamilyIndex };
        ref DmaBufImport import = ref surfaces.Imports[index];
        if (descriptor.PixelFormat == ExternalTexturePixelFormat.Nv12)
        {
            WritePlane(entry.LumaTexture, texel, 4, 1, 1, bytesPerTexel: 1);
            WritePlane(entry.ChromaTexture, texel, 4, 1, 1, bytesPerTexel: 2);
            recording.Add(in import.First, fujuTextureGetVulkanImage(entry.LumaTexture));
            recording.Add(in import.Second, fujuTextureGetVulkanImage(entry.ChromaTexture));
        }
        else
        {
            WGPUTexture destination = descriptor.IsYuv ? entry.LumaTexture : entry.Texture;
            WritePlane(destination, texel, 4, 1, 1, bytesPerTexel: 4);
            recording.Add(in import.First, fujuTextureGetVulkanImage(destination));
        }

        WGPUCommandEncoder encoder = wgpuDeviceCreateCommandEncoder(_context.Device, null);
        bool recorded;
        fixed (VkFunctions* functions = &device.Functions)
        {
            recording.Functions = functions;
            recorded = fujuCommandEncoderRecordVulkan(encoder, &RecordDmaBufCopy, &recording) != 0;
        }
        WGPUCommandBuffer commands = wgpuCommandEncoderFinish(encoder, null);
        if (recorded)
        {
            if (device.Semaphore != 0)
                fujuQueueAddVulkanSignalSemaphore(_context.Queue, device.Semaphore);
            wgpuQueueSubmit(_context.Queue, 1, &commands);
        }
        wgpuCommandBufferRelease(commands);
        wgpuCommandEncoderRelease(encoder);
        _context.ThrowIfFailed("copying a DMA-BUF");
        if (!recorded)
            throw new InvalidOperationException("wgpu did not give a Vulkan command buffer to copy the DMA-BUF with.");

        if (!ShareReading(device, descriptor.DmaBuf))
            WaitForGpu();
        return true;
    }

    /// <summary>
    /// Waits for the work that writes a surface's buffers: a DMA-BUF is readable when the fences of its writers have
    /// signalled. False when it is not in time.
    /// </summary>
    private static bool WaitForProducer(in DmaBufLayout layout)
    {
        PollFd* polled = stackalloc PollFd[DmaBufLayout.MaxPlanes];
        int count = 0;
        for (int i = 0; i < layout.PlaneCount; i++)
        {
            int fd = layout[i].FileDescriptor;
            if (i == 0 || fd != layout[i - 1].FileDescriptor)
                polled[count++] = new PollFd { Fd = fd, Events = Libc.POLLIN };
        }

        // poll returns when any is ready, so each is waited for in turn, within one deadline.
        long deadline = Environment.TickCount64 + ProducerTimeoutMilliseconds;
        for (int i = 0; i < count;)
        {
            int result = Libc.poll(&polled[i], 1, (int)Math.Max(0, deadline - Environment.TickCount64));
            if (result == 0)
                return false;
            if (result < 0 && Marshal.GetLastPInvokeError() == Libc.EINTR)
                continue;
            i++; // Readable, or a buffer whose exporter has no fences to wait for.
        }
        return true;
    }

    /// <summary>
    /// Adds the submission just made to the readers of a surface's buffers, so that a producer that honours their fences
    /// writes them only after it. False when the device or the kernel cannot.
    /// </summary>
    private static bool ShareReading(DmaBufDevice device, in DmaBufLayout layout)
    {
        if (device.Semaphore == 0)
            return false;
        if (!device.Functions.ExportSyncFile(device.Vulkan.Device, device.Semaphore, out int syncFile))
        {
            device.ForgetSemaphore(); // Still signalled, so it cannot be used again: later copies wait for the GPU.
            return false;
        }
        if (syncFile < 0)
            return true; // Finished already.

        bool shared = true;
        int* import = stackalloc int[2]; // struct dma_buf_import_sync_file: flags, fd.
        import[0] = (int)Libc.DMA_BUF_SYNC_READ;
        import[1] = syncFile;
        for (int i = 0; i < layout.PlaneCount; i++)
        {
            int fd = layout[i].FileDescriptor;
            if (i > 0 && fd == layout[i - 1].FileDescriptor)
                continue;
            int result;
            do
                result = Libc.ioctl(fd, Libc.DMA_BUF_IOCTL_IMPORT_SYNC_FILE, import);
            while (result < 0 && Marshal.GetLastPInvokeError() is Libc.EINTR or Libc.EAGAIN);
            shared &= result == 0;
        }
        _ = Libc.close(syncFile);
        return shared;
    }

    /// <summary>The device's import objects, made once per device; null where DMA-BUFs cannot be imported.</summary>
    private DmaBufDevice? DmaBufs()
    {
        if (_dmaBufGeneration == _context.Generation)
            return _dmaBufs;
        ReleaseImportDevice(deviceLost: true);
        _dmaBufGeneration = _context.Generation;
        _dmaBufs = _context.Backend == WgpuBackend.Vulkan ? DmaBufDevice.Create(_context.Device) : null;
        return _dmaBufs;
    }

    partial void ReleaseImportedBuffers(int texture)
    {
        // On a device made since (another renderer of a shared context recovered it), the objects go with the rest.
        if (_dmaBufs is { } device && _dmaBufGeneration == _context.Generation && device.Surfaces.Remove(texture, out DmaBufSurfaces? surfaces))
        {
            WaitForGpu();
            device.Release(surfaces);
        }
    }

    partial void ReleaseImportDevice(bool deviceLost)
    {
        // The objects of a lost device are gone with it.
        if (_dmaBufs is { } device && !deviceLost && _dmaBufGeneration == _context.Generation)
        {
            WaitForGpu();
            device.Dispose();
        }
        _dmaBufs = null;
        _dmaBufGeneration = -1;
    }

    /// <summary>What the Vulkan copy needs, on the stack of <see cref="CopySurface"/>.</summary>
    private struct DmaBufRecording
    {
        public VkFunctions* Functions;
        public uint QueueFamily;
        public int Count;
        public DmaBufImage Source0, Source1;
        public ulong Destination0, Destination1;

        public void Add(in DmaBufImage source, ulong destination)
        {
            if (Count++ == 0)
                (Source0, Destination0) = (source, destination);
            else
                (Source1, Destination1) = (source, destination);
        }
    }

    [UnmanagedCallersOnly]
    private static void RecordDmaBufCopy(void* userdata, nint commands)
    {
        DmaBufRecording* r = (DmaBufRecording*)userdata;
        VkFunctions* vk = r->Functions;
        DmaBufImage* sources = &r->Source0;
        ulong* destinations = &r->Destination0;
        VkImageSubresourceRange range = new() { AspectMask = 1, LevelCount = 1, LayerCount = 1 };
        VkImageMemoryBarrier* barriers = stackalloc VkImageMemoryBarrier[4];
        for (int i = 0; i < r->Count; i++)
        {
            // From the producer, whose picture GENERAL keeps; after wgpu's write of a texel to the same texture.
            barriers[2 * i] = new VkImageMemoryBarrier
            {
                SType = Vk.StructImageMemoryBarrier,
                DstAccessMask = Vk.AccessTransferRead,
                OldLayout = Vk.LayoutGeneral,
                NewLayout = Vk.LayoutTransferSrc,
                SrcQueueFamilyIndex = Vk.QueueFamilyForeign,
                DstQueueFamilyIndex = r->QueueFamily,
                Image = sources[i].Image,
                SubresourceRange = range,
            };
            barriers[2 * i + 1] = new VkImageMemoryBarrier
            {
                SType = Vk.StructImageMemoryBarrier,
                SrcAccessMask = Vk.AccessTransferWrite,
                DstAccessMask = Vk.AccessTransferWrite,
                OldLayout = Vk.LayoutTransferDst,
                NewLayout = Vk.LayoutTransferDst,
                SrcQueueFamilyIndex = Vk.QueueFamilyIgnored,
                DstQueueFamilyIndex = Vk.QueueFamilyIgnored,
                Image = destinations[i],
                SubresourceRange = range,
            };
        }
        vk->CmdPipelineBarrier(commands, Vk.StageTransfer, Vk.StageTransfer, 0, 0, null, 0, null, (uint)(2 * r->Count), barriers);

        VkImageSubresourceLayers layers = new() { AspectMask = 1, LayerCount = 1 };
        for (int i = 0; i < r->Count; i++)
        {
            VkImageCopy copy = new()
            {
                SrcSubresource = layers,
                DstSubresource = layers,
                Extent = new VkExtent3D { Width = sources[i].Width, Height = sources[i].Height, Depth = 1 },
            };
            vk->CmdCopyImage(commands, sources[i].Image, Vk.LayoutTransferSrc, destinations[i], Vk.LayoutTransferDst, 1, &copy);
        }

        // Back to the producer.
        for (int i = 0; i < r->Count; i++)
        {
            barriers[i] = new VkImageMemoryBarrier
            {
                SType = Vk.StructImageMemoryBarrier,
                SrcAccessMask = Vk.AccessTransferRead,
                OldLayout = Vk.LayoutTransferSrc,
                NewLayout = Vk.LayoutGeneral,
                SrcQueueFamilyIndex = r->QueueFamily,
                DstQueueFamilyIndex = Vk.QueueFamilyForeign,
                Image = sources[i].Image,
                SubresourceRange = range,
            };
        }
        vk->CmdPipelineBarrier(commands, Vk.StageTransfer, Vk.StageBottomOfPipe, 0, 0, null, 0, null, (uint)r->Count, barriers);
    }

    /// <summary>
    /// Which buffers a surface lies in, and how. A file descriptor's number does not tell: it is closed and given to
    /// another buffer. The buffer's inode does, for as long as the import keeps the buffer alive.
    /// </summary>
    private struct DmaBufKey : IEquatable<DmaBufKey>
    {
        [InlineArray(DmaBufLayout.MaxPlanes)]
        private struct PlaneKeys
        {
            private (ulong Device, ulong Inode, int Offset, int Stride) _first;
        }

        private ulong _modifier;
        private int _count;
        private PlaneKeys _planes;

        public static DmaBufKey Of(in DmaBufLayout layout)
        {
            DmaBufKey key = new() { _modifier = layout.Modifier, _count = layout.PlaneCount };
            ulong* status = stackalloc ulong[Libc.StatSize / sizeof(ulong)];
            for (int i = 0; i < layout.PlaneCount; i++)
            {
                DmaBufPlane plane = layout[i];
                if ((i == 0 || plane.FileDescriptor != layout[i - 1].FileDescriptor) && Libc.fstat(plane.FileDescriptor, status) != 0)
                    throw new ArgumentException("A plane's file descriptor is not open.", nameof(layout));
                key._planes[i] = (status[0], status[1], plane.Offset, plane.Stride);
            }
            return key;
        }

        /// <summary>Whether every plane lies in the same buffer.</summary>
        public readonly bool IsOneBuffer
        {
            get
            {
                for (int i = 1; i < _count; i++)
                {
                    if (_planes[i].Device != _planes[0].Device || _planes[i].Inode != _planes[0].Inode)
                        return false;
                }
                return true;
            }
        }

        public readonly bool Equals(DmaBufKey other) =>
            _modifier == other._modifier && _count == other._count
            && ((ReadOnlySpan<(ulong, ulong, int, int)>)_planes).SequenceEqual(other._planes);

        public override readonly bool Equals(object? obj) => obj is DmaBufKey other && Equals(other);

        public override readonly int GetHashCode() => HashCode.Combine(_modifier, _planes[0]);
    }

    /// <summary>A plane imported as a Vulkan image, with the memory that keeps its buffer.</summary>
    private struct DmaBufImage
    {
        public ulong Image, Memory;
        public uint Width, Height;
    }

    /// <summary>A surface imported, kept while the producer cycles through its buffers: one image, or NV12's two.</summary>
    private struct DmaBufImport
    {
        public DmaBufKey Key;
        public DmaBufImage First, Second;
    }

    /// <summary>The surfaces imported for one external texture, all of its size and format.</summary>
    private sealed class DmaBufSurfaces
    {
        /// <summary>A producer cycles through a few buffers.</summary>
        public const int Capacity = 8;

        public readonly DmaBufImport[] Imports = new DmaBufImport[Capacity];
        public int Count;

        public int IndexOf(in DmaBufKey key)
        {
            for (int i = 0; i < Count; i++)
            {
                if (Imports[i].Key.Equals(key))
                    return i;
            }
            return -1;
        }
    }

    /// <summary>The import objects of one device, shared by every external texture of the renderer.</summary>
    private sealed class DmaBufDevice : IDisposable
    {
        public FujuVulkanDevice Vulkan;
        public VkFunctions Functions;

        /// <summary>Signalled by each copy and exported as a sync file; 0 where that is not possible.</summary>
        public ulong Semaphore { get; private set; }

        /// <summary>What is imported, by texture.</summary>
        public readonly Dictionary<int, DmaBufSurfaces> Surfaces = [];

        public static DmaBufDevice? Create(WGPUDevice wgpuDevice)
        {
            FujuVulkanDevice vulkan;
            if (fujuDeviceGetVulkan(wgpuDevice, &vulkan) == 0 || vulkan.SystemBuffers == 0)
                return null;
            DmaBufDevice device = new() { Vulkan = vulkan };
            if (!device.Functions.Load(vulkan))
                return null;
            device.Semaphore = device.Functions.CreateSyncFileSemaphore(in vulkan);
            return device;
        }

        /// <summary>The modifiers a surface of a format may have: those the device imports and copies from.</summary>
        /// <remarks>
        /// NV12's planes are images of their own, so a modifier that adds planes to them (a compressed one) is left out,
        /// and YUY2 is read a texel to a pair, which is the same bytes only when they are linear.
        /// </remarks>
        public ulong[] Modifiers(ExternalTexturePixelFormat format)
        {
            switch (format)
            {
                case ExternalTexturePixelFormat.Nv12:
                    List<ulong> both = Importable(Vk.FormatR8Unorm, 1);
                    List<ulong> chroma = Importable(Vk.FormatR8G8Unorm, 1);
                    both.RemoveAll(modifier => !chroma.Contains(modifier));
                    return [.. both];
                case ExternalTexturePixelFormat.Yuy2:
                    return Importable(Vk.FormatR8G8B8A8Unorm, 1).Contains(DmaBufLayout.LinearModifier) ? [DmaBufLayout.LinearModifier] : [];
                default:
                    return [.. Importable(PackedFormat(format), DmaBufLayout.MaxPlanes)];
            }
        }

        private static uint PackedFormat(ExternalTexturePixelFormat format) => format switch
        {
            ExternalTexturePixelFormat.Bgra8Unorm => Vk.FormatB8G8R8A8Unorm,
            ExternalTexturePixelFormat.Rgba8Unorm or ExternalTexturePixelFormat.Yuy2 => Vk.FormatR8G8B8A8Unorm,
            _ => throw new ArgumentOutOfRangeException(nameof(format)),
        };

        private List<ulong> Importable(uint format, int maxPlanes)
        {
            List<ulong> modifiers = [];
            foreach (VkDrmFormatModifierProperties candidate in Properties(format))
            {
                if (candidate.PlaneCount <= maxPlanes && Imports(format, in candidate, out _))
                    modifiers.Add(candidate.Modifier);
            }
            return modifiers;
        }

        private VkDrmFormatModifierProperties[] Properties(uint format)
        {
            VkDrmFormatModifierPropertiesList list = new() { SType = Vk.StructDrmFormatModifierPropertiesList };
            VkFormatProperties2 properties = new() { SType = Vk.StructFormatProperties2, Next = &list };
            Functions.GetFormatProperties(Vulkan.PhysicalDevice, format, &properties);
            var all = new VkDrmFormatModifierProperties[list.Count];
            fixed (VkDrmFormatModifierProperties* first = all)
            {
                list.Properties = first;
                if (list.Count > 0)
                    Functions.GetFormatProperties(Vulkan.PhysicalDevice, format, &properties);
            }
            return all;
        }

        /// <summary>Whether a DMA-BUF of a format and modifier can be imported to copy from, and the largest one.</summary>
        private bool Imports(uint format, in VkDrmFormatModifierProperties candidate, out VkExtent3D largest)
        {
            largest = default;
            if ((candidate.TilingFeatures & Vk.FormatFeatureTransferSrc) == 0)
                return false;
            VkExternalImageFormatInfo external = new() { SType = Vk.StructExternalImageFormatInfo, HandleType = Vk.ExternalMemoryDmaBuf };
            VkImageDrmFormatModifierInfo modifier = new() { SType = Vk.StructImageDrmFormatModifierInfo, Next = &external, Modifier = candidate.Modifier };
            VkImageFormatInfo info = new()
            {
                SType = Vk.StructImageFormatInfo,
                Next = &modifier,
                Format = format,
                ImageType = 1,
                Tiling = Vk.TilingDrmFormatModifier,
                Usage = Vk.UsageTransferSrc,
            };
            VkExternalImageFormatProperties importable = new() { SType = Vk.StructExternalImageFormatProperties };
            VkImageFormatProperties2 properties = new() { SType = Vk.StructImageFormatProperties2, Next = &importable };
            if (Functions.GetImageFormatProperties(Vulkan.PhysicalDevice, &info, &properties) != Vk.Success)
                return false;
            largest = properties.MaxExtent;
            return (importable.ExternalMemoryFeatures & Vk.ExternalMemoryImportable) != 0;
        }

        /// <summary>Imports a surface and keeps it; returns its index.</summary>
        public int Import(DmaBufSurfaces surfaces, in DmaBufKey key, in ExternalTextureDescriptor descriptor)
        {
            DmaBufLayout layout = descriptor.DmaBuf;
            uint width = (uint)descriptor.Width, height = (uint)descriptor.Height;
            DmaBufImport import = new() { Key = key };
            try
            {
                switch (descriptor.PixelFormat)
                {
                    case ExternalTexturePixelFormat.Nv12:
                        if (layout.PlaneCount != 2)
                            throw new ArgumentException("An NV12 surface has two planes.", nameof(descriptor));
                        ImportImage(in layout, 0, 1, Vk.FormatR8Unorm, 1, width, height, ref import.First);
                        ImportImage(in layout, 1, 1, Vk.FormatR8G8Unorm, 2, (width + 1) / 2, (height + 1) / 2, ref import.Second);
                        break;
                    case ExternalTexturePixelFormat.Yuy2:
                        if (layout.Modifier != DmaBufLayout.LinearModifier)
                            throw new NotSupportedException("A YUY2 surface is imported with the linear modifier only.");
                        ImportImage(in layout, 0, layout.PlaneCount, Vk.FormatR8G8B8A8Unorm, 4, (width + 1) / 2, height, ref import.First);
                        break;
                    default:
                        if (!key.IsOneBuffer)
                            throw new NotSupportedException("The planes of a packed surface must lie in one DMA-BUF.");
                        ImportImage(in layout, 0, layout.PlaneCount, PackedFormat(descriptor.PixelFormat), 4, width, height, ref import.First);
                        break;
                }
            }
            catch
            {
                Destroy(ref import.First);
                Destroy(ref import.Second);
                throw;
            }
            surfaces.Imports[surfaces.Count] = import;
            return surfaces.Count++;
        }

        /// <summary>Imports <paramref name="planeCount"/> planes of a layout, from <paramref name="plane"/> on, as one image.</summary>
        private void ImportImage(in DmaBufLayout layout, int plane, int planeCount, uint format, int bytesPerTexel, uint width, uint height, ref DmaBufImage result)
        {
            CheckModifier(layout.Modifier, planeCount, format, width, height);
            int fd = layout[plane].FileDescriptor;
            if (layout.Modifier == DmaBufLayout.LinearModifier)
                CheckRows(layout[plane], width * bytesPerTexel, height);

            VkSubresourceLayout* planes = stackalloc VkSubresourceLayout[DmaBufLayout.MaxPlanes];
            for (int i = 0; i < planeCount; i++)
                planes[i] = new VkSubresourceLayout { Offset = (ulong)layout[plane + i].Offset, RowPitch = (ulong)layout[plane + i].Stride };
            VkDrmFormatModifierExplicitCreateInfo modifier = new()
            {
                SType = Vk.StructDrmFormatModifierExplicitCreateInfo,
                Modifier = layout.Modifier,
                PlaneCount = (uint)planeCount,
                PlaneLayouts = planes,
            };
            VkExternalMemoryImageCreateInfo external = new() { SType = Vk.StructExternalMemoryImageCreateInfo, Next = &modifier, HandleTypes = Vk.ExternalMemoryDmaBuf };
            VkImageCreateInfo image = new()
            {
                SType = Vk.StructImageCreateInfo,
                Next = &external,
                ImageType = 1,
                Format = format,
                Extent = new VkExtent3D { Width = width, Height = height, Depth = 1 },
                MipLevels = 1,
                ArrayLayers = 1,
                Samples = 1,
                Tiling = Vk.TilingDrmFormatModifier,
                Usage = Vk.UsageTransferSrc,
                InitialLayout = Vk.LayoutUndefined,
            };
            ulong handle;
            Check(Functions.CreateImage(Vulkan.Device, &image, null, &handle), "an image of the DMA-BUF");
            result.Image = handle;
            result.Width = width;
            result.Height = height;

            VkMemoryRequirements requirements;
            Functions.GetImageMemoryRequirements(Vulkan.Device, result.Image, &requirements);
            VkMemoryFdProperties properties = new() { SType = Vk.StructMemoryFdProperties };
            Check(Functions.GetMemoryFdProperties(Vulkan.Device, Vk.ExternalMemoryDmaBuf, fd, &properties), "use of the DMA-BUF's memory");
            uint types = requirements.MemoryTypeBits & properties.MemoryTypeBits;
            if (types == 0)
                throw new NotSupportedException("The device cannot read an image from the DMA-BUF's memory.");

            // The import takes the descriptor it is given, so it is given one of its own.
            int own = Libc.fcntl(fd, Libc.F_DUPFD_CLOEXEC, 0);
            if (own < 0)
                throw new InvalidOperationException("The DMA-BUF's file descriptor could not be duplicated.");
            VkImportMemoryFdInfo importInfo = new() { SType = Vk.StructImportMemoryFdInfo, HandleType = Vk.ExternalMemoryDmaBuf, FileDescriptor = own };
            VkMemoryDedicatedAllocateInfo dedicated = new() { SType = Vk.StructMemoryDedicatedAllocateInfo, Next = &importInfo, Image = result.Image };
            VkMemoryAllocateInfo allocate = new()
            {
                SType = Vk.StructMemoryAllocateInfo,
                Next = &dedicated,
                AllocationSize = requirements.Size,
                MemoryTypeIndex = (uint)System.Numerics.BitOperations.TrailingZeroCount(types),
            };
            int allocated = Functions.AllocateMemory(Vulkan.Device, &allocate, null, &handle);
            if (allocated != Vk.Success)
                _ = Libc.close(own);
            Check(allocated, "memory of the DMA-BUF");
            result.Memory = handle;
            Check(Functions.BindImageMemory(Vulkan.Device, result.Image, result.Memory, 0), "the DMA-BUF's memory an image's");
        }

        private void CheckModifier(ulong modifier, int planeCount, uint format, uint width, uint height)
        {
            foreach (VkDrmFormatModifierProperties candidate in Properties(format))
            {
                if (candidate.Modifier != modifier || !Imports(format, in candidate, out VkExtent3D largest))
                    continue;
                if (candidate.PlaneCount != planeCount)
                    throw new ArgumentException($"A surface of DRM format modifier 0x{modifier:X} has {candidate.PlaneCount} planes of this format, not {planeCount}.", nameof(planeCount));
                if (width > largest.Width || height > largest.Height)
                    throw new NotSupportedException($"The device imports surfaces of at most {largest.Width} x {largest.Height} with DRM format modifier 0x{modifier:X}.");
                return;
            }
            throw new NotSupportedException($"The device does not import surfaces of this format with DRM format modifier 0x{modifier:X}; AppWindow.GetDmaBufModifiers lists those it does.");
        }

        /// <summary>Refuses a linear plane whose rows overlap or run past the end of its buffer, which no driver has to notice.</summary>
        private static void CheckRows(in DmaBufPlane plane, long rowBytes, uint height)
        {
            long size = Libc.lseek(plane.FileDescriptor, 0, Libc.SEEK_END);
            if (size >= 0)
                _ = Libc.lseek(plane.FileDescriptor, 0, Libc.SEEK_SET);
            if (plane.Stride < rowBytes || (size >= 0 && plane.Offset + (long)plane.Stride * (height - 1) + rowBytes > size))
                throw new ArgumentException("A plane is smaller than its rows and stride require.", nameof(plane));
        }

        /// <summary>Releases what was imported for a texture; the GPU must have finished with it.</summary>
        public void Release(DmaBufSurfaces surfaces)
        {
            for (int i = 0; i < surfaces.Count; i++)
            {
                Destroy(ref surfaces.Imports[i].First);
                Destroy(ref surfaces.Imports[i].Second);
            }
            surfaces.Count = 0;
        }

        private void Destroy(ref DmaBufImage image)
        {
            if (image.Image != 0)
                Functions.DestroyImage(Vulkan.Device, image.Image, null);
            if (image.Memory != 0)
                Functions.FreeMemory(Vulkan.Device, image.Memory, null);
            image = default;
        }

        /// <summary>Stops using the semaphore, which the last submission signals or has signalled.</summary>
        public void ForgetSemaphore()
        {
            _abandonedSemaphore = Semaphore;
            Semaphore = 0;
        }

        private ulong _abandonedSemaphore;

        /// <summary>Releases everything; the GPU must have finished with it.</summary>
        public void Dispose()
        {
            foreach (DmaBufSurfaces surfaces in Surfaces.Values)
                Release(surfaces);
            Surfaces.Clear();
            if (Semaphore != 0)
                Functions.DestroySemaphore(Vulkan.Device, Semaphore, null);
            if (_abandonedSemaphore != 0)
                Functions.DestroySemaphore(Vulkan.Device, _abandonedSemaphore, null);
            Semaphore = _abandonedSemaphore = 0;
        }

        private static void Check(int result, string what)
        {
            if (result != Vk.Success)
                throw new InvalidOperationException($"Vulkan could not make {what} (VkResult {result}).");
        }
    }
}
