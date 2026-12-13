using Fuju.Apple.Interop;
using Fuju.Graphics;

namespace Fuju.Apple.Metal;

/// <summary>
/// Video textures: a BGRA texture drawn like any other, written as NV12 planes (an R8 luma texture and an RG8 chroma
/// texture at half the size) or YUY2 pairs (an RGBA8 texture, one texel a pair), that one full-screen pass per frame
/// turns into RGB before the frame draws, after the frame's texture updates are copied in. The samples are staged and
/// copied as <see cref="UpdateTexture"/>'s are; the conversion is <c>yuv_fragment</c> in <c>Fuju.metal</c>.
/// </summary>
public sealed unsafe partial class MetalRenderer
{
    private int[] _dirtyVideos = new int[4];
    private int _dirtyVideoCount;

    /// <inheritdoc />
    public bool SupportsVideoTextures => true;

    /// <inheritdoc />
    public TextureId CreateVideoTexture(PixelSize size, VideoPixelFormat format)
    {
        ThrowIfDisposed();
        if (size.Width <= 0 || size.Height <= 0 || size.Width > MaxTextureDimension || size.Height > MaxTextureDimension)
            throw new ArgumentOutOfRangeException(nameof(size), "Texture dimensions must be between 1 and MaxTextureSize.");
        if (format is not (VideoPixelFormat.Nv12 or VideoPixelFormat.Yuy2))
            throw new ArgumentOutOfRangeException(nameof(format));

        TextureEntry entry = new()
        {
            Width = size.Width,
            Height = size.Height,
            Format = TextureFormat.Rgba8Premultiplied, // Opaque: straight and premultiplied are the same.
            Live = true,
            IsVideo = true,
            VideoFormat = format,
            VideoMatrix = new float[12],
        };
        CreateVideoObjects(ref entry);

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
        ref TextureEntry entry = ref GetTexture(texture);
        if (!entry.IsVideo || entry.VideoFormat != VideoPixelFormat.Nv12)
            throw new ArgumentException("The texture is not an NV12 video texture.", nameof(texture));

        int chromaWidth = (entry.Width + 1) / 2, chromaHeight = (entry.Height + 1) / 2;
        CheckPlane(luma, lumaStride, entry.Width, entry.Height, 1);
        CheckPlane(chroma, chromaStride, chromaWidth, chromaHeight, 2);
        Stage(entry.Luma, texture.Value, false, 0, 0, entry.Width, entry.Height, luma, entry.Width, lumaStride);
        Stage(entry.Chroma, texture.Value, false, 0, 0, chromaWidth, chromaHeight, chroma, chromaWidth * 2, chromaStride);
        MarkVideoDirty(texture, colorimetry);
    }

    /// <inheritdoc />
    /// <remarks>The samples are copied before this returns; the conversion runs at the start of the next frame.</remarks>
    public void UpdateVideoTexture(TextureId texture, ReadOnlySpan<byte> packed, int stride, VideoColorimetry colorimetry)
    {
        ThrowIfDisposed();
        ref TextureEntry entry = ref GetTexture(texture);
        if (!entry.IsVideo || entry.VideoFormat != VideoPixelFormat.Yuy2)
            throw new ArgumentException("The texture is not a YUY2 video texture.", nameof(texture));

        int pairs = (entry.Width + 1) / 2;
        CheckPlane(packed, stride, pairs, entry.Height, 4);
        Stage(entry.Luma, texture.Value, false, 0, 0, pairs, entry.Height, packed, pairs * 4, stride);
        MarkVideoDirty(texture, colorimetry);
    }

    private static void CheckPlane(ReadOnlySpan<byte> data, int stride, int width, int height, int bytesPerTexel)
    {
        if (stride < width * bytesPerTexel || data.Length < (long)stride * (height - 1) + (long)width * bytesPerTexel)
            throw new ArgumentException("A plane is smaller than its rows and stride require.", nameof(data));
    }

    private void MarkVideoDirty(TextureId texture, VideoColorimetry colorimetry)
    {
        ref TextureEntry entry = ref _textures[texture.Value];
        colorimetry.ToRgbMatrix(entry.VideoMatrix!);
        if (entry.VideoDirty)
            return;
        entry.VideoDirty = true;
        if (_dirtyVideoCount == _dirtyVideos.Length)
            Array.Resize(ref _dirtyVideos, _dirtyVideos.Length * 2);
        _dirtyVideos[_dirtyVideoCount++] = (int)texture.Value;
    }

    /// <summary>
    /// Makes a video texture's objects: the BGRA picture (also a render target) and the textures its frames are copied
    /// into: two planes for NV12, one texture of pairs for YUY2, bound in both of the conversion's plane slots.
    /// </summary>
    private void CreateVideoObjects(ref TextureEntry entry)
    {
        entry.Handle = NewTextureObject(MTL.PixelFormatBGRA8Unorm, entry.Width, entry.Height, mipmapped: false,
            MTL.TextureUsageShaderRead | MTL.TextureUsageRenderTarget);
        if (entry.VideoFormat == VideoPixelFormat.Yuy2)
        {
            entry.Luma = NewTextureObject(MTL.PixelFormatRGBA8Unorm, (entry.Width + 1) / 2, entry.Height, mipmapped: false);
            entry.Chroma = 0;
        }
        else
        {
            entry.Luma = NewTextureObject(MTL.PixelFormatR8Unorm, entry.Width, entry.Height, mipmapped: false);
            entry.Chroma = NewTextureObject(MTL.PixelFormatRG8Unorm, (entry.Width + 1) / 2, (entry.Height + 1) / 2, mipmapped: false);
        }
        entry.VideoDirty = false;
    }

    /// <summary>Turns the frames copied in since the last frame into each video texture's RGB, one pass per texture.</summary>
    private void EncodeVideoConversions(nint commandBuffer)
    {
        nint pipeline = _context.YuvPipeline;
        for (int i = 0; i < _dirtyVideoCount; i++)
        {
            ref TextureEntry entry = ref _textures[_dirtyVideos[i]];
            if (!(entry.IsVideo || entry.Yuv is not null) || !entry.VideoDirty || entry.VideoMatrix is null)
                continue;
            entry.VideoDirty = false;

            // A video texture's planes, or the planes of the NV12 surface an external texture shows now.
            nint luma = entry.Yuv is { } surfaces ? surfaces.CurrentLuma : entry.Luma;
            nint chroma = entry.Yuv is { } shown ? shown.CurrentChroma : entry.Chroma;
            if (luma == 0)
                continue;

            BlurUniforms uniforms = default;
            uniforms.SourceScaleX = 1;
            uniforms.SourceScaleY = 1;
            uniforms.InverseSourceWidth = 1f / entry.Width;
            uniforms.InverseSourceHeight = 1f / entry.Height;
            for (int k = 0; k < 12; k++)
                uniforms.Taps[k] = entry.VideoMatrix[k];
            uniforms.TapCount = (uint)(entry.Yuv is not null ? VideoPixelFormat.Nv12 : entry.VideoFormat);

            nint encoder = BeginPass(commandBuffer, entry.Handle, MTL.LoadActionDontCare, default);
            Msg.Void(encoder, Sel.SetRenderPipelineState, pipeline);
            MetalMsg.Void(encoder, Sel.SetFragmentBytesLengthAtIndex, &uniforms, (nuint)sizeof(BlurUniforms), BufferIndexUniforms);
            MetalMsg.Void(encoder, Sel.SetFragmentTextureAtIndex, luma, TextureIndexMask);
            MetalMsg.Void(encoder, Sel.SetFragmentTextureAtIndex, chroma != 0 ? chroma : luma, TextureIndexBackdrop);
            MetalMsg.Void(encoder, Sel.DrawPrimitives, MTL.PrimitiveTypeTriangleStrip, 0, 4, (nuint)1);
            Msg.Void(encoder, Sel.EndEncoding);
        }

        _dirtyVideoCount = 0;
    }

    // ---- Imported NV12 surfaces -----------------------------------------------------------------------

    /// <summary>
    /// The NV12 surfaces an external texture has opened, the last few: a camera cycles a pool of surfaces, and each is
    /// opened once (two textures on its planes) and found again by its handle and kind.
    /// </summary>
    private sealed class YuvSurfaces
    {
        public const int Capacity = 4;
        public readonly nint[] Handles = new nint[Capacity];
        public readonly byte[] Kinds = new byte[Capacity];
        public readonly int[] Widths = new int[Capacity];
        public readonly int[] Heights = new int[Capacity];
        public readonly nint[] Lumas = new nint[Capacity];
        public readonly nint[] Chromas = new nint[Capacity];
        public int Count;
        public int Next;
        public int Current = -1;

        public nint CurrentLuma => Current >= 0 ? Lumas[Current] : 0;
        public nint CurrentChroma => Current >= 0 ? Chromas[Current] : 0;
    }

    private static void CheckYuv(in ExternalTextureDescriptor descriptor)
    {
        if (descriptor.PixelFormat == ExternalTexturePixelFormat.Yuy2)
            throw new NotSupportedException("Metal imports NV12 surfaces only: a YUY2 IOSurface cannot be imported as planes.");
        if (descriptor.PixelFormat != ExternalTexturePixelFormat.Nv12)
            throw new ArgumentOutOfRangeException(nameof(descriptor));
    }

    /// <summary>Makes the surface a descriptor names the one shown: found among the opened ones, or opened (evicting the oldest).</summary>
    private void OpenYuvSurface(YuvSurfaces surfaces, in ExternalTextureDescriptor descriptor)
    {
        for (int i = 0; i < surfaces.Count; i++)
        {
            if (surfaces.Handles[i] == descriptor.Handle && surfaces.Kinds[i] == (byte)descriptor.Kind
                && surfaces.Widths[i] == descriptor.Width && surfaces.Heights[i] == descriptor.Height)
            {
                surfaces.Current = i;
                return;
            }
        }

        if (descriptor.Width > MaxTextureDimension || descriptor.Height > MaxTextureDimension)
            throw new ArgumentOutOfRangeException(nameof(descriptor), "Texture dimensions exceed Metal's maximum texture size.");

        nint luma = NewIOSurfaceTexture(MTL.PixelFormatR8Unorm, descriptor.Width, descriptor.Height, descriptor.Handle, 0);
        nint chroma;
        try
        {
            chroma = NewIOSurfaceTexture(MTL.PixelFormatRG8Unorm, (descriptor.Width + 1) / 2, (descriptor.Height + 1) / 2, descriptor.Handle, 1);
        }
        catch
        {
            ObjC.Release(luma);
            throw;
        }

        int slot;
        if (surfaces.Count < YuvSurfaces.Capacity)
        {
            slot = surfaces.Count++;
        }
        else
        {
            slot = surfaces.Next;
            surfaces.Next = (surfaces.Next + 1) % YuvSurfaces.Capacity;
            // Frames in flight keep what they use: a command buffer retains its textures.
            ObjC.Release(surfaces.Lumas[slot]);
            ObjC.Release(surfaces.Chromas[slot]);
        }

        surfaces.Handles[slot] = descriptor.Handle;
        surfaces.Kinds[slot] = (byte)descriptor.Kind;
        surfaces.Widths[slot] = descriptor.Width;
        surfaces.Heights[slot] = descriptor.Height;
        surfaces.Lumas[slot] = luma;
        surfaces.Chromas[slot] = chroma;
        surfaces.Current = slot;
    }

    private static void ReleaseYuv(YuvSurfaces surfaces)
    {
        for (int i = 0; i < surfaces.Count; i++)
        {
            ObjC.Release(surfaces.Lumas[i]);
            ObjC.Release(surfaces.Chromas[i]);
        }

        surfaces.Count = 0;
        surfaces.Current = -1;
    }

    private static void ReleaseYuv(ref TextureEntry entry)
    {
        if (entry.Yuv is { } surfaces)
            ReleaseYuv(surfaces);
        entry.Yuv = null;
        entry.VideoDirty = false;
    }

    /// <summary>A BGRA texture the conversion draws into, and the frame samples.</summary>
    private nint NewVideoPicture(int width, int height) =>
        NewTextureObject(MTL.PixelFormatBGRA8Unorm, width, height, mipmapped: false, MTL.TextureUsageShaderRead | MTL.TextureUsageRenderTarget);

    /// <summary>
    /// Replaces an external texture's surface by a YUV one: the same handle again says the surface was written, and is
    /// converted again without opening it; another handle is opened (or found among the last few) first.
    /// </summary>
    private void ReplaceYuv(TextureId texture, ref TextureEntry entry, in ExternalTextureDescriptor descriptor)
    {
        CheckYuv(in descriptor);
        YuvSurfaces surfaces = entry.Yuv ?? new YuvSurfaces();
        OpenYuvSurface(surfaces, in descriptor);
        if (entry.Yuv is null)
        {
            // It was an RGB surface: its texture is replaced by the picture.
            ObjC.Release(entry.Handle);
            entry.Handle = 0;
            entry.Yuv = surfaces;
            entry.VideoMatrix = new float[12];
        }

        if (entry.Handle == 0 || entry.Width != descriptor.Width || entry.Height != descriptor.Height)
        {
            nint picture = NewVideoPicture(descriptor.Width, descriptor.Height);
            ObjC.Release(entry.Handle);
            entry.Handle = picture;
        }

        entry.Width = descriptor.Width;
        entry.Height = descriptor.Height;
        entry.Format = TextureFormat.Rgba8Premultiplied;
        entry.Mipmapped = false;
        MarkVideoDirty(texture, descriptor.Colorimetry);
    }
}
