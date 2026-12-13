using Fuju.Graphics;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Direct3D;

/// <summary>
/// Video textures: a BGRA texture drawn like any other, written as NV12 planes (an R8 luma texture and an R8G8 chroma
/// texture at half the size) or YUY2 pairs (an R8G8B8A8 texture, one texel a pair), that one full-screen pass per frame
/// turns into RGB before the frame draws, after the smaller levels of mipmapped textures are generated. The samples are
/// copied with <c>UpdateSubresource</c>, whose source rows may be any number of bytes apart; the conversion is
/// <c>yuv_fragment</c> in <c>Fuju.hlsl</c>.
/// </summary>
public sealed unsafe partial class D3D11Renderer
{
    private int[] _dirtyVideos = new int[4];
    private int _dirtyVideoCount;

    /// <inheritdoc />
    public bool SupportsVideoTextures => true;

    /// <inheritdoc />
    public TextureId CreateVideoTexture(PixelSize size, VideoPixelFormat format)
    {
        ThrowIfDisposed();
        if (size.Width <= 0 || size.Height <= 0 || size.Width > MaxTextureSize || size.Height > MaxTextureSize)
            throw new ArgumentOutOfRangeException(nameof(size), "Texture dimensions must be between 1 and MaxTextureSize.");
        if (format is not (VideoPixelFormat.Nv12 or VideoPixelFormat.Yuy2))
            throw new ArgumentOutOfRangeException(nameof(format));

        EnsureCurrentDevice();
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
        try
        {
            CreateVideoObjects(ref entry);
        }
        catch (DeviceLostException)
        {
            ReleaseVideoTexture(ref entry);
            RecoverDevice();
            try
            {
                CreateVideoObjects(ref entry);
            }
            catch (DeviceLostException again)
            {
                ReleaseVideoTexture(ref entry);
                throw _context.DeviceRemoved(again.HResult, again.What);
            }
        }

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
        TextureBytes += (long)size.Width * size.Height * 4;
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

        int width = entry.Width, height = entry.Height;
        int chromaWidth = (width + 1) / 2, chromaHeight = (height + 1) / 2;
        CheckPlane(luma, lumaStride, width, height, 1);
        CheckPlane(chroma, chromaStride, chromaWidth, chromaHeight, 2);
        if (_context.IsReplaced)
            Move(_context.Latest); // Recreates the planes, empty; this frame is their first.
        entry = ref GetTexture(texture);

        WritePlane(entry.Luma, luma, lumaStride, width, height);
        WritePlane(entry.Chroma, chroma, chromaStride, chromaWidth, chromaHeight);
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

        int pairs = (entry.Width + 1) / 2, height = entry.Height;
        CheckPlane(packed, stride, pairs, height, 4);
        if (_context.IsReplaced)
            Move(_context.Latest);
        entry = ref GetTexture(texture);

        WritePlane(entry.Luma, packed, stride, pairs, height);
        MarkVideoDirty(texture, colorimetry);
    }

    private static void CheckPlane(ReadOnlySpan<byte> data, int stride, int width, int height, int bytesPerTexel)
    {
        if (stride < width * bytesPerTexel || data.Length < (long)stride * (height - 1) + (long)width * bytesPerTexel)
            throw new ArgumentException("A plane is smaller than its rows and stride require.", nameof(data));
    }

    private void WritePlane(void* plane, ReadOnlySpan<byte> data, int stride, int width, int height)
    {
        D3D11_BOX box = new() { Left = 0, Top = 0, Front = 0, Right = (uint)width, Bottom = (uint)height, Back = 1 };
        fixed (byte* bytes = data)
            _context.Context->UpdateSubresource(plane, 0, &box, bytes, (uint)stride, 0);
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
    /// Makes a video texture's objects: the BGRA picture (also a render target) and the textures its frames are written
    /// to: two planes for NV12, one texture of pairs for YUY2, bound in both of the conversion's plane slots.
    /// </summary>
    private void CreateVideoObjects(ref TextureEntry entry)
    {
        entry.VideoDirty = false;
        D3D11_TEXTURE2D_DESC desc = new()
        {
            Width = (uint)entry.Width,
            Height = (uint)entry.Height,
            MipLevels = 1,
            ArraySize = 1,
            Format = D3D.DXGI_FORMAT_B8G8R8A8_UNORM,
            SampleDesc = new DXGI_SAMPLE_DESC { Count = 1 },
            Usage = D3D.D3D11_USAGE_DEFAULT,
            BindFlags = D3D.D3D11_BIND_RENDER_TARGET | D3D.D3D11_BIND_SHADER_RESOURCE,
        };
        void* texture = null, view = null;
        CheckDevice(_context.Device->CreateTexture2D(&desc, null, &texture), "CreateTexture2D(video)");
        entry.Texture = texture;
        CheckDevice(_context.Device->CreateRenderTargetView(texture, null, &view), "CreateRenderTargetView(video)");
        entry.TargetView = view;
        view = null;
        CheckDevice(_context.Device->CreateShaderResourceView(texture, null, &view), "CreateShaderResourceView(video)");
        entry.View = view;

        desc.BindFlags = D3D.D3D11_BIND_SHADER_RESOURCE;
        if (entry.VideoFormat == VideoPixelFormat.Yuy2)
        {
            desc.Width = (uint)(entry.Width + 1) / 2;
            desc.Format = D3D.DXGI_FORMAT_R8G8B8A8_UNORM;
            CreatePlane(&desc, out entry.Luma, out entry.LumaView);
        }
        else
        {
            desc.Format = D3D.DXGI_FORMAT_R8_UNORM;
            CreatePlane(&desc, out entry.Luma, out entry.LumaView);
            desc.Width = (uint)(entry.Width + 1) / 2;
            desc.Height = (uint)(entry.Height + 1) / 2;
            desc.Format = D3D.DXGI_FORMAT_R8G8_UNORM;
            CreatePlane(&desc, out entry.Chroma, out entry.ChromaView);
        }
    }

    private void CreatePlane(D3D11_TEXTURE2D_DESC* desc, out void* plane, out void* view)
    {
        void* texture = null, shaderView = null;
        int hr = _context.Device->CreateTexture2D(desc, null, &texture);
        plane = texture;
        view = null;
        CheckDevice(hr, "CreateTexture2D(video plane)");
        hr = _context.Device->CreateShaderResourceView(texture, null, &shaderView);
        view = shaderView;
        CheckDevice(hr, "CreateShaderResourceView(video plane)");
    }

    /// <summary>Releases what <see cref="CreateVideoObjects"/> made, but not the picture itself (<c>Texture</c> and <c>View</c>).</summary>
    private static void ReleaseVideoObjects(ref TextureEntry entry)
    {
        Com.Release(ref entry.TargetView);
        Com.Release(ref entry.LumaView);
        Com.Release(ref entry.Luma);
        Com.Release(ref entry.ChromaView);
        Com.Release(ref entry.Chroma);
    }

    private static void ReleaseVideoTexture(ref TextureEntry entry)
    {
        Com.Release(ref entry.View);
        Com.Release(ref entry.Texture);
        ReleaseVideoObjects(ref entry);
    }

    /// <summary>Turns the frames written since the last frame into each video texture's RGB, one pass per texture.</summary>
    private void ConvertVideos()
    {
        ID3D11DeviceContext* context = _context.Context;
        void** none = stackalloc void*[2] { null, null };
        void** planes = stackalloc void*[2];
        context->PSSetShaderResources(SlotImage, 2, none);
        context->IASetInputLayout(null);
        context->IASetPrimitiveTopology(D3D.D3D11_PRIMITIVE_TOPOLOGY_TRIANGLESTRIP);
        context->VSSetShader(_context.FullscreenVertexShader, null, 0);
        context->PSSetShader(_context.YuvPixelShader, null, 0);
        void* sampler = _context.LinearSampler;
        context->PSSetSamplers(0, 1, &sampler);
        void* buffer = _context.BlurUniformBuffer;
        context->PSSetConstantBuffers(RegisterBlurUniforms, 1, &buffer);
        context->OMSetBlendState(null, null, 0xFFFFFFFF);
        context->RSSetState(_context.RasterizerState);

        for (int i = 0; i < _dirtyVideoCount; i++)
        {
            ref TextureEntry entry = ref _textures[_dirtyVideos[i]];
            if (!entry.IsVideo || !entry.VideoDirty || entry.TargetView == null)
                continue; // Destroyed, or its identifier reused since.
            entry.VideoDirty = false;

            BlurUniforms uniforms = default;
            uniforms.SourceScaleX = 1;
            uniforms.SourceScaleY = 1;
            uniforms.InverseSourceWidth = 1f / entry.Width;
            uniforms.InverseSourceHeight = 1f / entry.Height;
            for (int k = 0; k < 12; k++)
                uniforms.Taps[k] = entry.VideoMatrix![k];
            uniforms.TapCount = (uint)entry.VideoFormat;
            D3D11_MAPPED_SUBRESOURCE mapped;
            CheckDevice(context->Map(_context.BlurUniformBuffer, 0, D3D.D3D11_MAP_WRITE_DISCARD, 0, &mapped), "Map(video uniforms)");
            *(BlurUniforms*)mapped.Data = uniforms;
            context->Unmap(_context.BlurUniformBuffer, 0);

            void* target = entry.TargetView;
            context->OMSetRenderTargets(1, &target, null);
            D3D11_VIEWPORT viewport = new() { Width = entry.Width, Height = entry.Height, MaxDepth = 1 };
            context->RSSetViewports(1, &viewport);
            planes[0] = entry.LumaView;
            planes[1] = entry.ChromaView != null ? entry.ChromaView : entry.LumaView;
            context->PSSetShaderResources(SlotImage, 2, planes);
            context->Draw(4, 0);
        }

        // Unbound, so that the pictures can be read by the frame.
        context->PSSetShaderResources(SlotImage, 2, none);
        context->OMSetRenderTargets(0, null, null);
        _dirtyVideoCount = 0;
    }
}
