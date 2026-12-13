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
        CreateVideoPicture(entry.Width, entry.Height, D3D.DXGI_FORMAT_B8G8R8A8_UNORM, out entry.Texture, out entry.TargetView, out entry.View);

        D3D11_TEXTURE2D_DESC desc = new()
        {
            Width = (uint)entry.Width,
            Height = (uint)entry.Height,
            MipLevels = 1,
            ArraySize = 1,
            SampleDesc = new DXGI_SAMPLE_DESC { Count = 1 },
            Usage = D3D.D3D11_USAGE_DEFAULT,
        };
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

    /// <summary>
    /// Makes a video's picture (BGRA, or the order of a synchronised RGB surface it is copied from), which is also a render target. Whatever it made is released if it fails, so that
    /// nothing leaks when the device is lost.
    /// </summary>
    private void CreateVideoPicture(int width, int height, uint format, out void* picture, out void* targetView, out void* shaderView)
    {
        D3D11_TEXTURE2D_DESC desc = new()
        {
            Width = (uint)width,
            Height = (uint)height,
            MipLevels = 1,
            ArraySize = 1,
            Format = format,
            SampleDesc = new DXGI_SAMPLE_DESC { Count = 1 },
            Usage = D3D.D3D11_USAGE_DEFAULT,
            BindFlags = D3D.D3D11_BIND_RENDER_TARGET | D3D.D3D11_BIND_SHADER_RESOURCE,
        };
        void* texture = null, view = null;
        picture = null;
        targetView = null;
        shaderView = null;
        CheckDevice(_context.Device->CreateTexture2D(&desc, null, &texture), "CreateTexture2D(video)");
        picture = texture;
        CheckDevice(_context.Device->CreateRenderTargetView(texture, null, &view), "CreateRenderTargetView(video)");
        targetView = view;
        view = null;
        CheckDevice(_context.Device->CreateShaderResourceView(texture, null, &view), "CreateShaderResourceView(video)");
        shaderView = view;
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
            if (!(entry.IsVideo || entry.Surfaces is { IsYuv: true }) || !entry.VideoDirty || entry.TargetView == null)
                continue; // Destroyed, or its identifier reused since.
            entry.VideoDirty = false;

            // A video texture's planes, or the planes of the surface an external texture shows now.
            void* lumaView = entry.Surfaces is { IsYuv: true } surfaces ? surfaces.CurrentLumaView : entry.LumaView;
            void* chromaView = entry.Surfaces is { IsYuv: true } shown ? shown.CurrentChromaView : entry.ChromaView;
            if (lumaView == null)
                continue;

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
            planes[0] = lumaView;
            planes[1] = chromaView != null ? chromaView : lumaView;
            context->PSSetShaderResources(SlotImage, 2, planes);
            context->Draw(4, 0);
        }

        // Unbound, so that the pictures can be read by the frame.
        context->PSSetShaderResources(SlotImage, 2, none);
        context->OMSetRenderTargets(0, null, null);
        _dirtyVideoCount = 0;
    }

    // ---- Imported NV12 and YUY2 surfaces, and synchronised ones -----------------------------------------

    /// <summary>
    /// A keyed mutex that was not released in time, or was abandoned, left a synchronised surface unread: the update was
    /// skipped and the last picture stayed.
    /// </summary>
    internal int SyncTimeouts { get; private set; }

    // Source: winerror.h; AcquireSync returns them as success codes.
    private const int WaitAbandoned = 0x80;
    private const int WaitTimedOut = 0x102;

    /// <summary>
    /// The surfaces an external texture has opened, the last few: a camera cycles a pool of surfaces, and each is opened
    /// once (the shared texture, its views on the planes of a YUV one, and the keyed mutex or fence of a synchronised
    /// one) and found again by its handle and kind.
    /// </summary>
    private sealed class OpenedSurfaces(bool isYuv)
    {
        public const int Capacity = 4;
        public readonly nint[] Handles = new nint[Capacity];
        public readonly byte[] Kinds = new byte[Capacity];
        public readonly int[] Widths = new int[Capacity];
        public readonly int[] Heights = new int[Capacity];
        public readonly byte[] Formats = new byte[Capacity];
        public readonly byte[] SyncKinds = new byte[Capacity];
        public readonly nint[] FenceHandles = new nint[Capacity];
        public readonly nint[] Resources = new nint[Capacity];
        public readonly nint[] LumaViews = new nint[Capacity];
        public readonly nint[] ChromaViews = new nint[Capacity];
        public readonly nint[] KeyedMutexes = new nint[Capacity];
        public readonly nint[] Fences = new nint[Capacity];
        public int Count;
        public int Next;
        public int Current = -1;

        /// <summary>Whether the surfaces are NV12 or YUY2 (converted into the picture), not RGB (copied into it).</summary>
        public readonly bool IsYuv = isYuv;

        /// <summary>The <c>ID3D11DeviceContext4</c> that waits on and signals fences, once a fence is opened.</summary>
        public nint FenceContext;

        /// <summary>The DXGI format of the picture the surfaces are turned into.</summary>
        public uint PictureFormat;

        public void* CurrentLumaView => Current >= 0 ? (void*)LumaViews[Current] : null;
        public void* CurrentChromaView => Current >= 0 ? (void*)ChromaViews[Current] : null;
    }

    /// <summary>
    /// Makes the surface a descriptor names the one shown: found among the opened ones, or opened (evicting the oldest).
    /// An NV12 surface gets two views on its one texture, <c>R8_UNORM</c> on the luma plane and <c>R8G8_UNORM</c> on the
    /// chroma plane; a YUY2 surface gets one, <c>R8G8B8A8_UNORM</c>, a texel to a pair of pixels. A synchronised surface
    /// also gets its keyed mutex, or the fence it names.
    /// </summary>
    private void OpenSurface(OpenedSurfaces surfaces, in ExternalTextureDescriptor descriptor)
    {
        ExternalTextureSync sync = descriptor.Sync;
        for (int i = 0; i < surfaces.Count; i++)
        {
            if (surfaces.Handles[i] == descriptor.Handle && surfaces.Kinds[i] == (byte)descriptor.Kind
                && surfaces.Widths[i] == descriptor.Width && surfaces.Heights[i] == descriptor.Height
                && surfaces.Formats[i] == (byte)descriptor.PixelFormat
                && surfaces.SyncKinds[i] == (byte)sync.Kind && surfaces.FenceHandles[i] == sync.FenceHandle)
            {
                surfaces.Current = i;
                return;
            }
        }

        if (descriptor.Width > MaxTextureSize || descriptor.Height > MaxTextureSize)
            throw new ArgumentOutOfRangeException(nameof(descriptor), "Texture dimensions exceed Direct3D 11's maximum texture size.");

        void* resource = OpenSharedTexture(in descriptor);
        void* luma = null, chroma = null, mutex = null, fence = null;
        try
        {
            if (descriptor.IsYuv)
            {
                bool nv12 = descriptor.PixelFormat == ExternalTexturePixelFormat.Nv12;
                luma = CreatePlaneView(resource, nv12 ? D3D.DXGI_FORMAT_R8_UNORM : D3D.DXGI_FORMAT_R8G8B8A8_UNORM);
                if (nv12)
                    chroma = CreatePlaneView(resource, D3D.DXGI_FORMAT_R8G8_UNORM);
            }

            if (sync.Kind == ExternalTextureSyncKind.KeyedMutex)
            {
                Guid mutexIid = Iids.IDXGIKeyedMutex;
                if (Com.QueryInterface(resource, &mutexIid, &mutex) < 0)
                    throw new ArgumentException("The shared texture has no keyed mutex: create it with D3D11_RESOURCE_MISC_SHARED_KEYEDMUTEX.", nameof(descriptor));
            }
            else if (sync.Kind == ExternalTextureSyncKind.Fence)
            {
                fence = OpenFence(surfaces, sync.FenceHandle);
            }
        }
        catch
        {
            Com.Release(ref fence);
            Com.Release(ref mutex);
            Com.Release(ref chroma);
            Com.Release(ref luma);
            Com.Release(ref resource);
            throw;
        }

        int slot;
        if (surfaces.Count < OpenedSurfaces.Capacity)
        {
            slot = surfaces.Count++;
        }
        else
        {
            slot = surfaces.Next;
            surfaces.Next = (surfaces.Next + 1) % OpenedSurfaces.Capacity;
            // Direct3D keeps what the GPU still uses alive.
            ReleaseSlot(surfaces, slot);
        }

        surfaces.Handles[slot] = descriptor.Handle;
        surfaces.Kinds[slot] = (byte)descriptor.Kind;
        surfaces.Widths[slot] = descriptor.Width;
        surfaces.Heights[slot] = descriptor.Height;
        surfaces.Formats[slot] = (byte)descriptor.PixelFormat;
        surfaces.SyncKinds[slot] = (byte)sync.Kind;
        surfaces.FenceHandles[slot] = sync.FenceHandle;
        surfaces.Resources[slot] = (nint)resource;
        surfaces.LumaViews[slot] = (nint)luma;
        surfaces.ChromaViews[slot] = (nint)chroma;
        surfaces.KeyedMutexes[slot] = (nint)mutex;
        surfaces.Fences[slot] = (nint)fence;
        surfaces.Current = slot;
    }

    /// <summary>
    /// Opens a shared fence on this device, and finds the context that waits on and signals it. A device or context
    /// without Direct3D 11.4 (<c>ID3D11Device5</c> and <c>ID3D11DeviceContext4</c>) cannot.
    /// </summary>
    private void* OpenFence(OpenedSurfaces surfaces, nint sharedHandle)
    {
        const string Missing = "Synchronising a shared surface with a fence needs Direct3D 11.4 (ID3D11Device5 and ID3D11DeviceContext4), which this device does not have.";
        if (surfaces.FenceContext == 0)
        {
            Guid contextIid = Iids.ID3D11DeviceContext4;
            void* fenceContext = null;
            if (Com.QueryInterface(_context.Context, &contextIid, &fenceContext) < 0)
                throw new NotSupportedException(Missing);
            surfaces.FenceContext = (nint)fenceContext;
        }

        Guid deviceIid = Iids.ID3D11Device5;
        void* device5 = null;
        if (Com.QueryInterface(_context.Device, &deviceIid, &device5) < 0)
            throw new NotSupportedException(Missing);
        try
        {
            Guid fenceIid = Iids.ID3D11Fence;
            void* fence = null;
            int hr = ((ID3D11Device5*)device5)->OpenSharedFence(sharedHandle, &fenceIid, &fence);
            if (hr < 0)
            {
                Com.Release(fence);
                CheckDevice(hr, "OpenSharedFence");
            }

            return fence;
        }
        finally
        {
            Com.Release(device5);
        }
    }

    /// <summary>A shader view of a planar video texture as one plane's format: the first (luma) plane, or the chroma plane.</summary>
    private void* CreatePlaneView(void* resource, uint format)
    {
        D3D11_SHADER_RESOURCE_VIEW_DESC viewDesc = new()
        {
            Format = format,
            ViewDimension = D3D.D3D11_SRV_DIMENSION_TEXTURE2D,
            Texture2DMostDetailedMip = 0,
            Texture2DMipLevels = 1,
        };
        void* view = null;
        int hr = _context.Device->CreateShaderResourceView(resource, &viewDesc, &view);
        if (hr < 0 || _context.SimulatesRemoval)
        {
            Com.Release(view);
            CheckDevice(hr, "CreateShaderResourceView(video surface)");
        }

        return view;
    }

    private static void ReleaseSlot(OpenedSurfaces surfaces, int slot)
    {
        Com.Release((void*)surfaces.LumaViews[slot]);
        Com.Release((void*)surfaces.ChromaViews[slot]);
        Com.Release((void*)surfaces.KeyedMutexes[slot]);
        Com.Release((void*)surfaces.Fences[slot]);
        Com.Release((void*)surfaces.Resources[slot]);
    }

    private static void ReleaseSurfaces(OpenedSurfaces surfaces)
    {
        for (int i = 0; i < surfaces.Count; i++)
            ReleaseSlot(surfaces, i);
        Com.Release((void*)surfaces.FenceContext);
        surfaces.FenceContext = 0;
        surfaces.Count = 0;
        surfaces.Next = 0;
        surfaces.Current = -1;
    }

    /// <summary>Releases the surfaces an external texture opened; its picture is released with the texture's own objects.</summary>
    private static void ReleaseSurfaces(ref TextureEntry entry)
    {
        if (entry.Surfaces is { } surfaces)
            ReleaseSurfaces(surfaces);
        entry.Surfaces = null;
        entry.VideoDirty = false;
    }

    /// <summary>
    /// Opens a YUV or synchronised surface and makes the picture it is converted or copied into, again on a new device if
    /// this one is lost. What was made is released on failure.
    /// </summary>
    private void ImportSurfacesRecovering(in ExternalTextureDescriptor descriptor, out OpenedSurfaces surfaces, out void* picture, out void* shaderView, out void* targetView)
    {
        uint format = PictureFormatOf(in descriptor);
        for (int attempt = 0; ; attempt++)
        {
            surfaces = new OpenedSurfaces(descriptor.IsYuv);
            picture = null;
            shaderView = null;
            targetView = null;
            try
            {
                OpenSurface(surfaces, in descriptor);
                CreateVideoPicture(descriptor.Width, descriptor.Height, format, out picture, out targetView, out shaderView);
                surfaces.PictureFormat = format;
                return;
            }
            catch (DeviceLostException lost)
            {
                ReleaseSurfaces(surfaces);
                Com.Release(ref shaderView);
                Com.Release(ref targetView);
                Com.Release(ref picture);
                if (attempt > 0)
                    throw _context.DeviceRemoved(lost.HResult, lost.What);
                RecoverDevice();
            }
            catch
            {
                ReleaseSurfaces(surfaces);
                Com.Release(ref shaderView);
                Com.Release(ref targetView);
                Com.Release(ref picture);
                throw;
            }
        }
    }

    /// <summary>The format of the picture a surface is turned into: BGRA for a YUV one, the surface's own order for an RGB one.</summary>
    private static uint PictureFormatOf(in ExternalTextureDescriptor descriptor) =>
        descriptor.PixelFormat == ExternalTexturePixelFormat.Rgba8Unorm ? D3D.DXGI_FORMAT_R8G8B8A8_UNORM : D3D.DXGI_FORMAT_B8G8R8A8_UNORM;

    /// <summary>
    /// Replaces an external texture's surface by a YUV or synchronised one: the same handle again says the surface was
    /// written, and is converted or copied again without opening it; another handle is opened (or found among the last
    /// few) first.
    /// </summary>
    private void ReplaceSurfaces(TextureId texture, in ExternalTextureDescriptor descriptor)
    {
        uint format = PictureFormatOf(in descriptor);
        for (int attempt = 0; ; attempt++)
        {
            ref TextureEntry entry = ref GetTexture(texture);
            void* picture = null, shaderView = null, targetView = null;
            OpenedSurfaces? previous = entry.Surfaces;
            bool reuse = previous is not null && previous.IsYuv == descriptor.IsYuv;
            OpenedSurfaces surfaces = reuse ? previous! : new OpenedSurfaces(descriptor.IsYuv);
            try
            {
                OpenSurface(surfaces, in descriptor);
                if (!reuse || entry.Texture == null || entry.TargetView == null
                    || entry.Width != descriptor.Width || entry.Height != descriptor.Height || surfaces.PictureFormat != format)
                {
                    CreateVideoPicture(descriptor.Width, descriptor.Height, format, out picture, out targetView, out shaderView);
                    Com.Release(ref entry.View);
                    Com.Release(ref entry.Texture);
                    Com.Release(ref entry.TargetView);
                    entry.Texture = picture;
                    entry.View = shaderView;
                    entry.TargetView = targetView;
                    surfaces.PictureFormat = format;
                }

                if (!reuse)
                {
                    if (previous is not null)
                        ReleaseSurfaces(previous);
                    entry.Surfaces = surfaces;
                    entry.VideoMatrix = new float[12];
                }

                entry.Width = descriptor.Width;
                entry.Height = descriptor.Height;
                entry.Format = TextureFormat.Rgba8Premultiplied;
                entry.Mipmapped = false;
                entry.MipmapsStale = false;
                entry.VideoFormat = descriptor.PixelFormat == ExternalTexturePixelFormat.Yuy2 ? VideoPixelFormat.Yuy2 : VideoPixelFormat.Nv12;
                if (descriptor.Sync.Kind != ExternalTextureSyncKind.None)
                {
                    entry.VideoDirty = false; // What was waiting for the next frame would read the surface unsynchronised.
                    UpdateSynchronised(texture, in descriptor);
                }
                else
                {
                    MarkVideoDirty(texture, descriptor.Colorimetry);
                }

                return;
            }
            catch (Exception e)
            {
                if (!ReferenceEquals(entry.Surfaces, surfaces))
                    ReleaseSurfaces(surfaces);
                if (entry.Texture != picture)
                {
                    Com.Release(ref shaderView);
                    Com.Release(ref targetView);
                    Com.Release(ref picture);
                }

                if (e is not DeviceLostException lost)
                    throw;
                if (attempt > 0)
                    throw _context.DeviceRemoved(lost.HResult, lost.What);
                RecoverDevice();
                if (!_textures[texture.Value].Live)
                    return; // The window destroyed it when told the contents were lost, and imports the surface again.
            }
        }
    }

    /// <summary>
    /// Brings a synchronised surface's current contents into the texture's picture: waits for the producer (a keyed mutex
    /// acquired, or the GPU told to wait for a fence), copies the surface or converts its planes, lets go of it (the mutex
    /// released, the fence signalled) and flushes so that the producer sees it promptly. A mutex not acquired in time leaves
    /// the picture as it was and is counted in <see cref="SyncTimeouts"/>.
    /// </summary>
    private void UpdateSynchronised(TextureId texture, in ExternalTextureDescriptor descriptor)
    {
        ExternalTextureSync sync = descriptor.Sync;
        ref TextureEntry entry = ref _textures[texture.Value];
        OpenedSurfaces surfaces = entry.Surfaces!;
        int slot = surfaces.Current;
        ID3D11DeviceContext* context = _context.Context;
        bool keyed = sync.Kind == ExternalTextureSyncKind.KeyedMutex;
        ID3D11DeviceContext4* fenceContext = (ID3D11DeviceContext4*)surfaces.FenceContext;
        if (keyed)
        {
            int hr = ((IDXGIKeyedMutex*)surfaces.KeyedMutexes[slot])->AcquireSync(sync.AcquireKey, (uint)sync.TimeoutMilliseconds);
            if (hr == WaitTimedOut || hr == WaitAbandoned)
            {
                SyncTimeouts++;
                return;
            }

            CheckDevice(hr, "AcquireSync");
        }
        else
        {
            CheckDevice(fenceContext->Wait((void*)surfaces.Fences[slot], sync.WaitValue), "ID3D11DeviceContext4.Wait");
        }

        try
        {
            if (surfaces.IsYuv)
            {
                MarkVideoDirty(texture, descriptor.Colorimetry);
                ConvertVideos();
            }
            else
            {
                context->CopyResource(entry.Texture, (void*)surfaces.Resources[slot]);
            }

            if (!keyed && sync.SignalValue != 0)
                CheckDevice(fenceContext->Signal((void*)surfaces.Fences[slot], sync.SignalValue), "ID3D11DeviceContext4.Signal");
            context->Flush();
        }
        finally
        {
            if (keyed)
                ((IDXGIKeyedMutex*)surfaces.KeyedMutexes[slot])->ReleaseSync(sync.ReleaseKey);
        }
    }
}
