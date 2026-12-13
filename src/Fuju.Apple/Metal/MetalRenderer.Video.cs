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
            if (!entry.IsVideo || !entry.VideoDirty || entry.VideoMatrix is null)
                continue;
            entry.VideoDirty = false;

            BlurUniforms uniforms = default;
            uniforms.SourceScaleX = 1;
            uniforms.SourceScaleY = 1;
            uniforms.InverseSourceWidth = 1f / entry.Width;
            uniforms.InverseSourceHeight = 1f / entry.Height;
            for (int k = 0; k < 12; k++)
                uniforms.Taps[k] = entry.VideoMatrix[k];
            uniforms.TapCount = (uint)entry.VideoFormat;

            nint encoder = BeginPass(commandBuffer, entry.Handle, MTL.LoadActionDontCare, default);
            Msg.Void(encoder, Sel.SetRenderPipelineState, pipeline);
            MetalMsg.Void(encoder, Sel.SetFragmentBytesLengthAtIndex, &uniforms, (nuint)sizeof(BlurUniforms), BufferIndexUniforms);
            MetalMsg.Void(encoder, Sel.SetFragmentTextureAtIndex, entry.Luma, TextureIndexMask);
            MetalMsg.Void(encoder, Sel.SetFragmentTextureAtIndex, entry.Chroma != 0 ? entry.Chroma : entry.Luma, TextureIndexBackdrop);
            MetalMsg.Void(encoder, Sel.DrawPrimitives, MTL.PrimitiveTypeTriangleStrip, 0, 4, (nuint)1);
            Msg.Void(encoder, Sel.EndEncoding);
        }

        _dirtyVideoCount = 0;
    }
}
