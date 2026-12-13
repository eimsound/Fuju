using Fuju.Graphics;
using Fuju.Wgpu.Interop;
using static Fuju.Wgpu.Interop.WebGpu;

namespace Fuju.Wgpu;

/// <summary>
/// Video textures: an RGBA texture drawn like any other, written as NV12 planes (an R8 luma texture and an RG8 chroma
/// texture at half the size) or YUY2 pairs (an RGBA8 texture, one texel a pair), that one full-screen pass per frame
/// turns into RGB before the frame draws, the same way mipmaps are generated. Only wgpu's own API is used: the samples
/// are written with <c>wgpuQueueWriteTexture</c>, whose rows may be any number of bytes apart, and the conversion is
/// <c>yuv_fragment</c> in <c>Fuju.wgsl</c>.
/// </summary>
public sealed unsafe partial class WgpuRenderer
{
    private int[] _dirtyVideos = new int[4];
    private int _dirtyVideoCount;

    /// <inheritdoc />
    public bool SupportsVideoTextures => true;

    /// <inheritdoc />
    public TextureId CreateVideoTexture(PixelSize size, VideoPixelFormat format)
    {
        ThrowIfDisposed();
        EnsureDevice();
        if (size.Width <= 0 || size.Height <= 0 || size.Width > MaxTextureSize || size.Height > MaxTextureSize)
            throw new ArgumentOutOfRangeException(nameof(size), "Texture dimensions must be between 1 and MaxTextureSize.");

        TextureEntry entry = new()
        {
            Width = size.Width,
            Height = size.Height,
            Format = TextureFormat.Rgba8Premultiplied, // Opaque: straight and premultiplied are the same.
            WgpuFormat = LayerFormat,
            VideoMatrix = new float[12],
            VideoFormat = format,
        };
        CreateVideoObjects(ref entry);
        _context.ThrowIfFailed("creating a video texture");

        int id;
        if (_freeTextureIdCount > 0)
        {
            id = _freeTextureIds[--_freeTextureIdCount];
        }
        else
        {
            if (_textureCount == _textures.Length)
                Array.Resize(ref _textures, _textures.Length * 2);
            id = _textureCount++;
        }

        _textures[id] = entry;
        return new TextureId((uint)id);
    }

    /// <inheritdoc />
    /// <remarks>The planes are copied before this returns; the conversion runs at the start of the next frame.</remarks>
    public void UpdateVideoTexture(TextureId texture, ReadOnlySpan<byte> luma, int lumaStride, ReadOnlySpan<byte> chroma, int chromaStride, VideoColorimetry colorimetry)
    {
        ThrowIfDisposed();
        EnsureDevice();
        ref TextureEntry entry = ref GetTexture(texture);
        if (entry.VideoMatrix is null || entry.VideoFormat != VideoPixelFormat.Nv12)
            throw new ArgumentException("The texture is not an NV12 video texture.", nameof(texture));

        int chromaWidth = (entry.Width + 1) / 2, chromaHeight = (entry.Height + 1) / 2;
        WritePlane(entry.LumaTexture, luma, lumaStride, entry.Width, entry.Height, bytesPerTexel: 1);
        WritePlane(entry.ChromaTexture, chroma, chromaStride, chromaWidth, chromaHeight, bytesPerTexel: 2);
        _context.ThrowIfFailed("updating a video texture");

        colorimetry.ToRgbMatrix(entry.VideoMatrix);
        MarkVideoDirty(ref entry, texture);
    }

    /// <inheritdoc />
    /// <remarks>The samples are copied before this returns; the conversion runs at the start of the next frame.</remarks>
    public void UpdateVideoTexture(TextureId texture, ReadOnlySpan<byte> packed, int stride, VideoColorimetry colorimetry)
    {
        ThrowIfDisposed();
        EnsureDevice();
        ref TextureEntry entry = ref GetTexture(texture);
        if (entry.VideoMatrix is null || entry.VideoFormat != VideoPixelFormat.Yuy2)
            throw new ArgumentException("The texture is not a YUY2 video texture.", nameof(texture));

        WritePlane(entry.LumaTexture, packed, stride, (entry.Width + 1) / 2, entry.Height, bytesPerTexel: 4);
        _context.ThrowIfFailed("updating a video texture");
        colorimetry.ToRgbMatrix(entry.VideoMatrix);
        MarkVideoDirty(ref entry, texture);
    }

    private void MarkVideoDirty(ref TextureEntry entry, TextureId texture)
    {
        if (entry.VideoDirty)
            return;
        entry.VideoDirty = true;
        if (_dirtyVideoCount == _dirtyVideos.Length)
            Array.Resize(ref _dirtyVideos, _dirtyVideos.Length * 2);
        _dirtyVideos[_dirtyVideoCount++] = (int)texture.Value;
    }

    private void WritePlane(WGPUTexture plane, ReadOnlySpan<byte> data, int stride, int width, int height, int bytesPerTexel)
    {
        if (stride < width * bytesPerTexel || data.Length < (long)stride * (height - 1) + (long)width * bytesPerTexel)
            throw new ArgumentException("A plane is smaller than its rows and stride require.", nameof(data));

        WGPUTexelCopyTextureInfo destination = default;
        destination.Texture = plane;
        destination.Aspect = WGPUTextureAspect.All;
        WGPUTexelCopyBufferLayout layout = new() { BytesPerRow = (uint)stride, RowsPerImage = (uint)height };
        WGPUExtent3D extent = new() { Width = (uint)width, Height = (uint)height, DepthOrArrayLayers = 1 };
        fixed (byte* bytes = data)
            wgpuQueueWriteTexture(_context.Queue, &destination, bytes, (nuint)data.Length, &layout, &extent);
    }

    /// <summary>
    /// Makes a video texture's objects: the RGBA texture (also a render target) and the textures its frames are written
    /// to: two planes for NV12, one texture of pairs for YUY2, bound in both of the conversion's plane slots.
    /// </summary>
    private void CreateVideoObjects(ref TextureEntry entry)
    {
        WGPUTextureDescriptor descriptor = default;
        descriptor.Usage = WGPUTextureUsage.TextureBinding | WGPUTextureUsage.RenderAttachment;
        descriptor.Dimension = WGPUTextureDimension.D2;
        descriptor.Size = new WGPUExtent3D { Width = (uint)entry.Width, Height = (uint)entry.Height, DepthOrArrayLayers = 1 };
        descriptor.Format = entry.WgpuFormat;
        descriptor.MipLevelCount = 1;
        descriptor.SampleCount = 1;
        entry.Texture = wgpuDeviceCreateTexture(_context.Device, &descriptor);
        entry.View = wgpuTextureCreateView(entry.Texture, null);
        entry.Group = CreateTextureGroup(entry.View);

        descriptor.Usage = WGPUTextureUsage.TextureBinding | WGPUTextureUsage.CopyDst;
        if (entry.VideoFormat == VideoPixelFormat.Yuy2)
        {
            descriptor.Size = new WGPUExtent3D { Width = (uint)(entry.Width + 1) / 2, Height = (uint)entry.Height, DepthOrArrayLayers = 1 };
            descriptor.Format = WGPUTextureFormat.RGBA8Unorm;
            entry.LumaTexture = wgpuDeviceCreateTexture(_context.Device, &descriptor);
            entry.LumaView = wgpuTextureCreateView(entry.LumaTexture, null);
        }
        else
        {
            descriptor.Format = WGPUTextureFormat.R8Unorm;
            entry.LumaTexture = wgpuDeviceCreateTexture(_context.Device, &descriptor);
            entry.LumaView = wgpuTextureCreateView(entry.LumaTexture, null);

            descriptor.Size = new WGPUExtent3D { Width = (uint)(entry.Width + 1) / 2, Height = (uint)(entry.Height + 1) / 2, DepthOrArrayLayers = 1 };
            descriptor.Format = WGPUTextureFormat.RG8Unorm;
            entry.ChromaTexture = wgpuDeviceCreateTexture(_context.Device, &descriptor);
            entry.ChromaView = wgpuTextureCreateView(entry.ChromaTexture, null);
        }

        WGPUBindGroupEntry* entries = stackalloc WGPUBindGroupEntry[3];
        new Span<WGPUBindGroupEntry>(entries, 3).Clear();
        entries[0].Binding = 0;
        entries[0].TextureView = entry.LumaView;
        entries[1].Binding = 1;
        entries[1].Sampler = _context.LinearSampler;
        entries[2].Binding = 2;
        entries[2].TextureView = entry.ChromaView.IsNull ? entry.LumaView : entry.ChromaView;
        WGPUBindGroupDescriptor group = default;
        group.Layout = _context.VideoLayout;
        group.EntryCount = 3;
        group.Entries = entries;
        entry.VideoGroup = wgpuDeviceCreateBindGroup(_context.Device, &group);
        entry.VideoDirty = false;
    }

    private static void ReleaseVideoObjects(ref TextureEntry entry)
    {
        ReleaseGroup(ref entry.VideoGroup);
        if (!entry.LumaView.IsNull)
            wgpuTextureViewRelease(entry.LumaView);
        if (!entry.LumaTexture.IsNull)
            wgpuTextureRelease(entry.LumaTexture);
        if (!entry.ChromaView.IsNull)
            wgpuTextureViewRelease(entry.ChromaView);
        if (!entry.ChromaTexture.IsNull)
            wgpuTextureRelease(entry.ChromaTexture);
    }

    /// <summary>Turns the planes written since the last frame into each video texture's RGB, one pass per texture.</summary>
    private void EncodeVideoConversions(WGPUCommandEncoder encoder)
    {
        for (int i = 0; i < _dirtyVideoCount; i++)
        {
            ref TextureEntry entry = ref _textures[_dirtyVideos[i]];
            if (entry.Texture.IsNull || !entry.VideoDirty || entry.VideoMatrix is null)
                continue;
            entry.VideoDirty = false;

            BlurUniforms uniforms = default;
            uniforms.InverseSourceWidth = 1f / entry.Width;
            uniforms.InverseSourceHeight = 1f / entry.Height;
            for (int k = 0; k < 12; k++)
                uniforms.Taps[k] = entry.VideoMatrix[k];
            uniforms.TapCount = (uint)entry.VideoFormat;
            EncodeFullscreen(encoder, entry.View, entry.WgpuFormat, WgpuPipeline.Yuv, ref uniforms, entry.VideoGroup);
        }

        _dirtyVideoCount = 0;
    }
}
