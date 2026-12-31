using System.Numerics;
using System.Runtime.InteropServices;
using Fuju.Graphics;
using Fuju.Interop.WebGpu;
using Fuju.Web.Interop;
using static Fuju.Interop.WebGpu.WebGpuApi;

namespace Fuju.Web.Graphics.WebGpu;

/// <summary>
/// The WebGPU implementation of <see cref="IRenderer"/>, on the browser's WebGPU through emdawnwebgpu.
/// </summary>
/// <remarks>
/// <para>
/// It produces the pixels of the Metal and Direct3D 11 renderers: the shaders (<c>shaders/wgsl/web</c>) are a
/// port of theirs. A renderer draws into its window's canvas, or, when created with <see cref="CreateOffscreen"/>,
/// only into offscreen targets through <see cref="RenderToPixels"/>.
/// </para>
/// <para>
/// Each frame writes the scene's eight arrays into storage buffers with <c>wgpuQueueWriteBuffer</c> (of a patched frame,
/// only what changed; <see cref="Scene.GetChanges"/>) and issues one
/// instanced draw per batch. The buffers grow to the next power of two when a scene needs more and are reused
/// otherwise, and every descriptor lives on the stack, so after warm-up a frame allocates no managed memory. The
/// browser presents the canvas when the animation frame callback returns; nothing calls <c>wgpuSurfacePresent</c>.
/// </para>
/// <para>
/// <b>Layers</b> follow <c>shaders/metal/PORTING.md</c>: each layer is drawn, from the last to the first, into a
/// pooled texture covering its rectangle, and composited by its <see cref="PrimitiveKind.Layer"/> batch; a backdrop
/// blur ends the pass, blurs what the pass has drawn under the composite, and continues the pass. The canvas's
/// texture cannot be sampled, so layer zero goes through a pooled texture when it has a backdrop blur. Every pass,
/// composite and blur pass has its own slot in a uniform buffer (dynamic offsets): the queue applies buffer writes
/// before the command buffer runs, so one buffer rewritten between passes would give every pass the last values.
/// </para>
/// <para>
/// <b>Read-back.</b> <see cref="RenderToPixels"/> must return synchronously, and a browser cannot wait for a
/// buffer mapping on its main thread. The renderer therefore draws into a texture, copies it with
/// <c>readback.wgsl</c> into a hidden opaque canvas twice as wide (premultiplied colour, then alpha), and reads
/// that canvas through a 2D context in the same task. An opaque canvas is read without un-premultiplying, so
/// the bytes are exact.
/// </para>
/// <para>
/// <b>Paths</b> follow <c>shaders/metal/PORTING.md</c>: before the frame's other passes, a coverage pass per layer of
/// an R8 array texture fills each path's pieces with four samples per pixel through the stencil, a blur pass per layer
/// blurs the silhouettes of shadows, and a colour pass per layer of an RGBA8 array texture paints the pictures of colour
/// paths through the same stencil (<c>WebGpuRenderer.Paths.cs</c>); the path batches then read those textures in the
/// scene's order.
/// </para>
/// <para>
/// <b>Mipmaps.</b> WebGPU has no mipmap generation: after each update of a mipmapped texture, each level is drawn
/// from the one above with <c>downsample_fragment</c> (a 2 x 2 box).
/// </para>
/// <para>
/// <b>Device loss.</b> After <see cref="WebGpuDevice"/> has acquired a new device, <see cref="Recreate"/> rebuilds
/// every object on it. Textures keep their ids and sizes; their contents are lost, and the window notifies the core
/// via <see cref="Fuju.Platform.IWindowEvents.OnRendererReset"/> so atlases are uploaded again.
/// </para>
/// </remarks>
internal sealed unsafe partial class WebGpuRenderer : IRenderer
{
    private const int MinimumElements = 256;

    /// <summary>Uniform slots are this far apart: WebGPU's default minUniformBufferOffsetAlignment.</summary>
    private const int SlotAlignment = 256;
    private const int PassSlot = SlotAlignment;
    private const int CompositeSlot = SlotAlignment;
    private const int BlurSlot = (560 + SlotAlignment - 1) / SlotAlignment * SlotAlignment;
    private const int EffectSlot = (1232 + SlotAlignment - 1) / SlotAlignment * SlotAlignment;

    /// <summary>Offscreen targets are rounded up to a multiple of this, so that sizes repeat from frame to frame.</summary>
    private const int TargetGranularity = 64;

    /// <summary>Frames an unused pooled target is kept for.</summary>
    private const uint TargetIdleFrames = 120;

    private static int s_nextReadbackCanvas;

    private readonly WebGpuDevice _gpu;
    private readonly TextureTable _textures = new();
    private readonly LayerPlan _plan = new();
    private TextureObjects[] _objects = new TextureObjects[16];
    private string? _canvasSelector; // "#id" of the window's canvas, NUL-terminated as emdawnwebgpu reads it
    private readonly bool _opaque;
    private WGPUSurface _surface;
    private PixelSize _size;
    private bool _configured;

    private InstanceBuffer _quads;
    private InstanceBuffer _sprites;
    private InstanceBuffer _clips;
    private InstanceBuffer _shadows;
    private InstanceBuffer _underlines;
    private InstanceBuffer _polySprites;
    private InstanceBuffer _composites;
    private UniformRing _passUniforms;
    private UniformRing _compositeUniforms;
    private UniformRing _blurUniforms;
    private UniformRing _mipUniforms;
    private UniformRing _effectUniforms;
    private int[] _dirtyVideos = new int[4];
    private int _dirtyVideoCount;
    private WGPUBindGroup _sceneGroup;
    private WGPUBindGroup _effectGroup;
    private WGPUTexture _transparent;
    private WGPUTextureView _transparentView;

    private PooledTarget[] _targets = new PooledTarget[8];
    private int _targetCount;
    private uint _frameNumber;
    private int[] _layerTargets = new int[4];
    private WGPUBindGroup[] _transient = new WGPUBindGroup[16];
    private int _transientCount;
    private WGPUTextureView[] _transientViews = new WGPUTextureView[16];
    private int _transientViewCount;

    private WGPUTexture _offscreen;
    private WGPUTextureView _offscreenView;
    private WGPUBindGroup _offscreenGroup;
    private PixelSize _offscreenSize;
    private string? _readbackCanvasId;
    private WGPUSurface _readbackSurface;
    private bool _disposed;

    private struct InstanceBuffer
    {
        public WGPUBuffer Buffer;
        public int Capacity;
        public long Version; // The Scene.Version whose array it holds; zero for none.
    }

    /// <summary>A uniform buffer of fixed-size slots, filled in memory during a frame and written once before it is submitted.</summary>
    private struct UniformRing
    {
        public WGPUBuffer Buffer;
        public int Slots;
        public int Used;
        public byte[] Staging;
    }

    private struct TextureObjects
    {
        public WGPUTexture Texture;
        public WGPUTextureView View;
        public WGPUBindGroup MaskGroup;
        public WGPUBindGroup ImageGroup;
        public WGPUTexture LumaTexture;
        public WGPUTextureView LumaView;
        public WGPUTexture ChromaTexture;
        public WGPUTextureView ChromaView;
        public float[]? VideoMatrix;
        public bool VideoDirty;

        /// <summary>A video texture's conversion uniforms and the bind group of its conversion pass, made once.</summary>
        public WGPUBuffer VideoUniforms;
        public WGPUBindGroup VideoGroup;
    }

    private struct PooledTarget
    {
        public WGPUTexture Texture;
        public WGPUTextureView View;
        public int Width;
        public int Height;
        public uint LastUsed;
        public bool InUse;
    }

    /// <summary>Where a pass draws: the view it renders to, the view it can be sampled through (null for the canvas), and its size.</summary>
    private readonly struct Target(WGPUTextureView view, WGPUTextureView sampled, int width, int height)
    {
        public WGPUTextureView View { get; } = view;

        public WGPUTextureView Sampled { get; } = sampled;

        public int Width { get; } = width;

        public int Height { get; } = height;
    }

    private WebGpuRenderer(WebGpuDevice gpu, string? canvasId, PixelSize size, bool opaque = true)
    {
        _gpu = gpu;
        _size = size;
        _opaque = opaque;
        if (canvasId is not null)
            _canvasSelector = "#" + canvasId + "\0";
        CreateObjects();
    }

    /// <summary>Creates a renderer for the canvas with the given element id, sized in device pixels.</summary>
    internal static WebGpuRenderer ForCanvas(WebGpuDevice gpu, string canvasId, PixelSize size, bool opaque = true) =>
        new(gpu, canvasId, size, opaque);

    /// <summary>Creates a renderer without a surface: only <see cref="RenderToPixels"/> draws anything.</summary>
    internal static WebGpuRenderer CreateOffscreen(WebGpuDevice gpu) => new(gpu, null, default);

    /// <inheritdoc />
    /// <remarks>The limit every WebGPU device has without asking for more: 8192.</remarks>
    public int MaxTextureSize => WebGpuDevice.MaxTextureDimension2D;

    /// <inheritdoc />
    /// <remarks>The levels are drawn from each other after every update (see the class remarks).</remarks>
    public bool SupportsMipmaps => true;

    /// <inheritdoc />
    public bool SupportsEffect(EffectShader shader) => !_disposed && !_gpu.Lost && _gpu.TryPrepareEffect(shader);

    /// <inheritdoc />
    public bool SupportsVideoTextures => true;

    /// <inheritdoc />
    public bool SupportsExternalTexture(ExternalTextureKind kind) => kind == ExternalTextureKind.BrowserExternalImage;

    /// <inheritdoc />
    public NativeGraphicsDevice NativeDevice =>
        _disposed || _gpu.Lost ? default : new NativeGraphicsDevice(NativeGraphicsApi.WebGpu, _gpu.Device.Handle, 0);

    /// <summary>The device this renderer draws with.</summary>
    internal WebGpuDevice Gpu => _gpu;

    /// <summary>The surface size, in device pixels.</summary>
    internal PixelSize Size => _size;

    /// <summary>Whether the renderer has a canvas surface (false when the browser refused a WebGPU context on the canvas).</summary>
    internal bool HasSurface => !_surface.IsNull;

    /// <summary>The capacity, in elements, of the quad buffer, for tests of growth and reuse.</summary>
    internal int QuadCapacity => _quads.Capacity;

    /// <summary>The number of pooled offscreen targets, for tests.</summary>
    internal int PooledTargetCount => _targetCount;

    /// <inheritdoc />
    /// <remarks>Reconfigures the canvas's surface. A size with no area is remembered; nothing is drawn while it lasts.</remarks>
    public void Resize(PixelSize size)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (size.Width < 0 || size.Height < 0)
            throw new ArgumentOutOfRangeException(nameof(size));
        if (size == _size)
            return;
        _size = size;
        _configured = false;
    }

    /// <inheritdoc />
    /// <remarks>Does nothing while the surface has no area or the device is lost.</remarks>
    public void Render(Scene scene, Color clear)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_canvasSelector is null)
            throw new InvalidOperationException("This renderer has no surface; use RenderToPixels.");
        if (_gpu.Lost || _surface.IsNull || _size.Width <= 0 || _size.Height <= 0)
            return;

        if (!_configured)
            Configure(_surface, _size);

        WGPUSurfaceTexture current = default;
        wgpuSurfaceGetCurrentTexture(_surface, &current);
        if (current.Status != WGPUSurfaceGetCurrentTextureStatus.SuccessOptimal &&
            current.Status != WGPUSurfaceGetCurrentTextureStatus.SuccessSuboptimal)
        {
            if (!current.Texture.IsNull)
                wgpuTextureRelease(current.Texture);
            _configured = false; // Outdated or lost: configure again for the next frame.
            return;
        }

        WGPUTextureView view = wgpuTextureCreateView(current.Texture, null);
        WGPUCommandEncoder encoder = wgpuDeviceCreateCommandEncoder(_gpu.Device, null);
        EncodeScene(encoder, new Target(view, default, _size.Width, _size.Height), _size, scene, clear);
        Submit(encoder);
        wgpuTextureViewRelease(view);
        wgpuTextureRelease(current.Texture);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Draws with the same pipelines as <see cref="Render"/> into a texture of the canvas format and reads it back
    /// through a hidden canvas (see the class remarks). The values are the target's contents, so alpha is
    /// premultiplied.
    /// </remarks>
    public void RenderToPixels(Scene scene, PixelSize size, Color clear, Span<byte> rgba)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ObjectDisposedException.ThrowIf(_disposed, this);
        TextureTable.CheckReadback(size, MaxTextureSize / 2, rgba.Length);
        if (_gpu.Lost)
            throw new InvalidOperationException("The WebGPU device is lost.");

        EnsureOffscreen(size);
        WGPUCommandEncoder encoder = wgpuDeviceCreateCommandEncoder(_gpu.Device, null);
        EncodeScene(encoder, new Target(_offscreenView, _offscreenView, size.Width, size.Height), size, scene, clear);

        WGPUSurfaceTexture current = default;
        wgpuSurfaceGetCurrentTexture(_readbackSurface, &current);
        if (current.Texture.IsNull)
        {
            wgpuCommandEncoderRelease(encoder);
            ReleaseTransient();
            throw new InvalidOperationException("The read-back canvas has no texture (status " + ((uint)current.Status).ToString() + ").");
        }
        WGPUTextureView target = wgpuTextureCreateView(current.Texture, null);
        WGPURenderPassEncoder pass = BeginPass(encoder, target, WGPULoadOp.Clear, default);
        wgpuRenderPassEncoderSetPipeline(pass, _gpu.ReadbackPipeline);
        wgpuRenderPassEncoderSetBindGroup(pass, 0, _offscreenGroup, 0, null);
        wgpuRenderPassEncoderDraw(pass, 3, 1, 0, 0);
        EndPass(pass);
        Submit(encoder);
        wgpuTextureViewRelease(target);
        wgpuTextureRelease(current.Texture);

        string id = _readbackCanvasId!;
        int ok;
        fixed (char* canvas = id)
        fixed (byte* output = rgba)
            ok = Browser.fuju_web_readback_read(canvas, id.Length, size.Width, size.Height, output);
        if (ok == 0)
            throw new InvalidOperationException("The read-back canvas is missing.");
    }

    /// <inheritdoc />
    public TextureId CreateTexture(PixelSize size, TextureFormat format) => CreateTexture(size, format, mipmapped: false);

    /// <inheritdoc />
    /// <remarks>
    /// <see cref="TextureFormat.Alpha8"/> is <c>r8unorm</c>; <see cref="TextureFormat.Rgba8"/> and
    /// <see cref="TextureFormat.Rgba8Premultiplied"/> are <c>rgba8unorm</c>. Contents are written only through
    /// <see cref="UpdateTexture"/>.
    /// </remarks>
    public TextureId CreateTexture(PixelSize size, TextureFormat format, bool mipmapped)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        int id = _textures.Add(size, format, MaxTextureSize, mipmapped);
        if (_objects.Length < _textures.Capacity)
            Array.Resize(ref _objects, _textures.Capacity);
        _objects[id] = _gpu.Lost ? default : CreateTextureObjects(_textures.At(id));
        return new TextureId((uint)id);
    }

    /// <inheritdoc />
    /// <remarks>
    /// The pixels are copied before this method returns (<c>wgpuQueueWriteTexture</c>). The queue orders the copy
    /// after every frame already submitted and before every later one; a mipmapped texture's smaller levels are
    /// drawn again after it. Updates while the device is lost are dropped.
    /// </remarks>
    public void UpdateTexture(TextureId texture, int x, int y, int width, int height, ReadOnlySpan<byte> pixels)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ref TextureInfo entry = ref _textures.Get(texture);
        int rowBytes = TextureTable.CheckUpdate(entry, x, y, width, height, pixels.Length);
        if (rowBytes == 0 || _gpu.Lost)
            return;

        WGPUTexelCopyTextureInfo destination = default;
        destination.Texture = _objects[texture.Value].Texture;
        destination.Origin.X = (uint)x;
        destination.Origin.Y = (uint)y;
        destination.Aspect = WGPUTextureAspect.All;
        WGPUTexelCopyBufferLayout layout = default;
        layout.BytesPerRow = (uint)rowBytes;
        layout.RowsPerImage = (uint)height;
        WGPUExtent3D extent = new() { Width = (uint)width, Height = (uint)height, DepthOrArrayLayers = 1 };
        fixed (byte* data = pixels)
            wgpuQueueWriteTexture(_gpu.Queue, &destination, data, (nuint)(rowBytes * height), &layout, &extent);

        if (entry.Mipmapped)
            GenerateMipmaps(_objects[texture.Value].Texture, entry);
    }

    /// <inheritdoc />
    public void DestroyTexture(TextureId texture)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _textures.Get(texture);
        ReleaseTextureObjects(ref _objects[texture.Value]);
        _textures.Remove(texture);
    }

    /// <inheritdoc />
    public TextureId CreateVideoTexture(PixelSize size, VideoPixelFormat format)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        int id = _textures.Add(size, TextureFormat.Rgba8Premultiplied, MaxTextureSize, mipmapped: false, isExternal: false, isVideo: true);
        _textures.At(id).VideoFormat = format;
        if (_objects.Length < _textures.Capacity)
            Array.Resize(ref _objects, _textures.Capacity);
        _objects[id] = _gpu.Lost ? new TextureObjects { VideoMatrix = new float[12] } : CreateVideoObjects(_textures.At(id));
        return new TextureId((uint)id);
    }

    /// <inheritdoc />
    public void UpdateVideoTexture(TextureId texture, ReadOnlySpan<byte> luma, int lumaStride, ReadOnlySpan<byte> chroma, int chromaStride, VideoColorimetry colorimetry)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ref TextureInfo entry = ref _textures.Get(texture);
        if (!entry.IsVideo || entry.VideoFormat != VideoPixelFormat.Nv12)
            throw new ArgumentException("The texture is not an NV12 video texture.", nameof(texture));

        int chromaWidth = (entry.Width + 1) / 2, chromaHeight = (entry.Height + 1) / 2;
        if (lumaStride < entry.Width || luma.Length < (long)lumaStride * (entry.Height - 1) + entry.Width)
            throw new ArgumentException("The luma plane is smaller than its rows and stride require.", nameof(luma));
        if (chromaStride < chromaWidth * 2 || chroma.Length < (long)chromaStride * (chromaHeight - 1) + chromaWidth * 2)
            throw new ArgumentException("The chroma plane is smaller than its rows and stride require.", nameof(chroma));

        ref TextureObjects objects = ref _objects[texture.Value];
        objects.VideoMatrix ??= new float[12];
        colorimetry.ToRgbMatrix(objects.VideoMatrix);
        if (_gpu.Lost || objects.LumaTexture.IsNull || objects.ChromaTexture.IsNull)
            return;

        WriteVideoPlane(objects.LumaTexture, luma, lumaStride, entry.Width, entry.Height);
        WriteVideoPlane(objects.ChromaTexture, chroma, chromaStride, chromaWidth, chromaHeight);
        MarkVideoDirty(ref objects, texture);
    }

    /// <inheritdoc />
    public void UpdateVideoTexture(TextureId texture, ReadOnlySpan<byte> packed, int stride, VideoColorimetry colorimetry)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ref TextureInfo entry = ref _textures.Get(texture);
        if (!entry.IsVideo || entry.VideoFormat != VideoPixelFormat.Yuy2)
            throw new ArgumentException("The texture is not a YUY2 video texture.", nameof(texture));

        int pairs = (entry.Width + 1) / 2;
        if (stride < pairs * 4 || packed.Length < (long)stride * (entry.Height - 1) + pairs * 4)
            throw new ArgumentException("The samples are fewer than their rows and stride require.", nameof(packed));

        ref TextureObjects objects = ref _objects[texture.Value];
        objects.VideoMatrix ??= new float[12];
        colorimetry.ToRgbMatrix(objects.VideoMatrix);
        if (_gpu.Lost || objects.LumaTexture.IsNull)
            return;

        WriteVideoPlane(objects.LumaTexture, packed, stride, pairs, entry.Height);
        MarkVideoDirty(ref objects, texture);
    }

    private void MarkVideoDirty(ref TextureObjects objects, TextureId texture)
    {
        if (!objects.VideoDirty)
        {
            objects.VideoDirty = true;
            if (_dirtyVideoCount == _dirtyVideos.Length)
                Array.Resize(ref _dirtyVideos, _dirtyVideos.Length * 2);
            _dirtyVideos[_dirtyVideoCount++] = (int)texture.Value;
        }
    }

    /// <inheritdoc />
    public TextureId ImportExternalTexture(in ExternalTextureDescriptor descriptor)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!descriptor.IsValid)
            throw new ArgumentException("External texture descriptor must specify a valid handle and positive dimensions.", nameof(descriptor));
        if (!SupportsExternalTexture(descriptor.Kind))
            throw new NotSupportedException("Unsupported external texture kind for WebGPU.");
        if (descriptor.Sync.Kind != ExternalTextureSyncKind.None)
            throw new NotSupportedException("WebGPU cannot synchronise a surface with a keyed mutex or a fence; only Direct3D 11 can.");

        TextureFormat format = TextureFormat.Rgba8Premultiplied;
        int id = _textures.Add(new PixelSize(descriptor.Width, descriptor.Height), format, MaxTextureSize, mipmapped: false, isExternal: true);
        if (_objects.Length < _textures.Capacity)
            Array.Resize(ref _objects, _textures.Capacity);
        if (_gpu.Lost)
        {
            _objects[id] = default;
            return new TextureId((uint)id);
        }

        TextureObjects objects = CreateTextureObjects(_textures.At(id));
        int status = Browser.fuju_web_external_image_copy_webgpu(_gpu.Queue.Handle, objects.Texture.Handle, (int)descriptor.Handle, descriptor.Width, descriptor.Height);
        if (status == 0)
        {
            ReleaseTextureObjects(ref objects);
            _textures.Remove(new TextureId((uint)id));
            throw new ArgumentException("The external browser visual handle was not found.", nameof(descriptor));
        }

        _objects[id] = objects;
        return new TextureId((uint)id);
    }

    /// <inheritdoc />
    public void ReplaceExternalTexture(TextureId texture, in ExternalTextureDescriptor descriptor)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!descriptor.IsValid)
            throw new ArgumentException("External texture descriptor must specify a valid handle and positive dimensions.", nameof(descriptor));
        if (!SupportsExternalTexture(descriptor.Kind))
            throw new NotSupportedException("Unsupported external texture kind for WebGPU.");
        if (descriptor.Sync.Kind != ExternalTextureSyncKind.None)
            throw new NotSupportedException("WebGPU cannot synchronise a surface with a keyed mutex or a fence; only Direct3D 11 can.");

        ref TextureInfo entry = ref _textures.Get(texture);
        if (!entry.IsExternal)
            throw new InvalidOperationException("Only external textures can be replaced via ReplaceExternalTexture.");
        if (descriptor.Width > MaxTextureSize || descriptor.Height > MaxTextureSize)
            throw new ArgumentOutOfRangeException(nameof(descriptor), "Texture dimensions must be between 1 and MaxTextureSize.");

        entry.Format = TextureFormat.Rgba8Premultiplied;
        if (_gpu.Lost)
        {
            entry.Width = descriptor.Width;
            entry.Height = descriptor.Height;
            return;
        }

        ref TextureObjects objects = ref _objects[texture.Value];
        if (objects.Texture.IsNull || entry.Width != descriptor.Width || entry.Height != descriptor.Height)
        {
            ReleaseTextureObjects(ref objects);
            entry.Width = descriptor.Width;
            entry.Height = descriptor.Height;
            objects = CreateTextureObjects(entry);
        }

        int status = Browser.fuju_web_external_image_copy_webgpu(_gpu.Queue.Handle, objects.Texture.Handle, (int)descriptor.Handle, descriptor.Width, descriptor.Height);
        if (status == 0)
            throw new ArgumentException("The external browser visual handle was not found.", nameof(descriptor));
    }

    /// <summary>Rebuilds every object on the device after it has been replaced. Texture contents are lost.</summary>
    internal void Recreate()
    {
        if (_disposed)
            return;
        ReleaseObjects(keepTextureEntries: true);
        CreateObjects();
        for (int i = 1; i < _textures.Count; i++)
        {
            if (_textures.At(i).Live)
            {
                ref TextureInfo info = ref _textures.At(i);
                _objects[i] = info.IsVideo ? CreateVideoObjects(info) : CreateTextureObjects(info);
            }
        }
    }

    /// <summary>Releases the canvas surface ahead of its window; afterwards <see cref="Render"/> does nothing.</summary>
    internal void ReleaseSurface()
    {
        if (!_surface.IsNull)
        {
            wgpuSurfaceUnconfigure(_surface);
            wgpuSurfaceRelease(_surface);
        }
        _surface = default;
        _configured = false;
    }

    /// <summary>Releases every WebGPU object this renderer owns, including its surface.</summary>
    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        ReleaseObjects(keepTextureEntries: false);
        _textures.Clear();
    }

    private void CreateObjects()
    {
        if (_gpu.Lost)
            return;
        _quads = CreateInstanceBuffer(MinimumElements, Shaders.QuadStride);
        _sprites = CreateInstanceBuffer(MinimumElements, Shaders.MonoSpriteStride);
        _clips = CreateInstanceBuffer(MinimumElements, Shaders.ClipStride);
        _shadows = CreateInstanceBuffer(MinimumElements, Shaders.ShadowStride);
        _underlines = CreateInstanceBuffer(MinimumElements, Shaders.UnderlineStride);
        _polySprites = CreateInstanceBuffer(MinimumElements, Shaders.PolySpriteStride);
        _composites = CreateInstanceBuffer(MinimumElements, Shaders.CompositeStride);
        _paths = CreateInstanceBuffer(MinimumElements, Shaders.PathStride);
        EnsureRing(ref _passUniforms, 8, PassSlot);
        EnsureRing(ref _compositeUniforms, 4, CompositeSlot);
        EnsureRing(ref _blurUniforms, 8, BlurSlot);
        EnsureRing(ref _mipUniforms, 16, BlurSlot);
        EnsureRing(ref _effectUniforms, 8, EffectSlot);
        CreateSceneGroup();
        CreateEffectGroup();

        WGPUTextureDescriptor transparent = default;
        transparent.Usage = WGPUTextureUsage.TextureBinding | WGPUTextureUsage.CopyDst;
        transparent.Dimension = WGPUTextureDimension.D2;
        transparent.Size = new WGPUExtent3D { Width = 1, Height = 1, DepthOrArrayLayers = 1 };
        transparent.Format = WGPUTextureFormat.RGBA8Unorm;
        transparent.MipLevelCount = 1;
        transparent.SampleCount = 1;
        _transparent = wgpuDeviceCreateTexture(_gpu.Device, &transparent);
        _transparentView = wgpuTextureCreateView(_transparent, null);
        WGPUTexelCopyTextureInfo destination = default;
        destination.Texture = _transparent;
        destination.Aspect = WGPUTextureAspect.All;
        WGPUTexelCopyBufferLayout layout = default;
        layout.BytesPerRow = 4;
        layout.RowsPerImage = 1;
        WGPUExtent3D extent = new() { Width = 1, Height = 1, DepthOrArrayLayers = 1 };
        uint zero = 0;
        wgpuQueueWriteTexture(_gpu.Queue, &destination, &zero, 4, &layout, &extent);

        if (_canvasSelector is not null)
        {
            WGPUEmscriptenSurfaceSourceCanvasHTMLSelector source = default;
            source.Chain.SType = WGPUSType.EmscriptenSurfaceSourceCanvasHTMLSelector;
            fixed (char* selector = _canvasSelector)
            {
                // emdawnwebgpu reads the selector as a NUL-terminated UTF-8 string.
                int length = _canvasSelector.Length;
                byte* utf8 = stackalloc byte[length * 3];
                int bytes = System.Text.Encoding.UTF8.GetBytes(selector, length, utf8, length * 3);
                source.Selector.Data = utf8;
                source.Selector.Length = (nuint)(bytes - 1);
                WGPUSurfaceDescriptor descriptor = default;
                descriptor.NextInChain = &source.Chain;
                _surface = wgpuInstanceCreateSurface(_gpu.Instance, &descriptor);
            }
            _configured = false;
        }
    }

    private void Configure(WGPUSurface surface, PixelSize size)
    {
        WGPUSurfaceConfiguration configuration = default;
        configuration.Device = _gpu.Device;
        configuration.Format = _gpu.Format;
        configuration.Usage = WGPUTextureUsage.RenderAttachment;
        configuration.Width = (uint)size.Width;
        configuration.Height = (uint)size.Height;
        configuration.AlphaMode = _opaque ? WGPUCompositeAlphaMode.Opaque : WGPUCompositeAlphaMode.Premultiplied;
        configuration.PresentMode = WGPUPresentMode.Fifo;
        wgpuSurfaceConfigure(surface, &configuration);
        if (surface.Handle == _surface.Handle)
            _configured = true;
    }

    private InstanceBuffer CreateInstanceBuffer(int count, int stride)
    {
        int capacity = (int)Math.Max(MinimumElements, BitOperations.RoundUpToPowerOf2((uint)count));
        WGPUBufferDescriptor descriptor = default;
        descriptor.Usage = WGPUBufferUsage.Storage | WGPUBufferUsage.CopyDst;
        descriptor.Size = (ulong)capacity * (ulong)stride;
        return new InstanceBuffer { Buffer = wgpuDeviceCreateBuffer(_gpu.Device, &descriptor), Capacity = capacity };
    }

    /// <summary>Gives a ring at least <paramref name="slots"/> slots; returns whether its buffer was replaced.</summary>
    private bool EnsureRing(ref UniformRing ring, int slots, int stride)
    {
        if (!ring.Buffer.IsNull && ring.Slots >= slots)
            return false;
        int capacity = (int)BitOperations.RoundUpToPowerOf2((uint)Math.Max(slots, Math.Max(4, ring.Slots)));
        ReleaseBuffer(ref ring.Buffer);
        WGPUBufferDescriptor descriptor = default;
        descriptor.Usage = WGPUBufferUsage.Uniform | WGPUBufferUsage.CopyDst;
        descriptor.Size = (ulong)capacity * (ulong)stride;
        ring.Buffer = wgpuDeviceCreateBuffer(_gpu.Device, &descriptor);
        ring.Slots = capacity;
        if (ring.Staging is null || ring.Staging.Length < capacity * stride)
            ring.Staging = new byte[capacity * stride];
        return true;
    }

    /// <summary>Puts one slot's values in a ring's staging memory; returns the slot's offset.</summary>
    private static uint Push<T>(ref UniformRing ring, int stride, in T values) where T : unmanaged
    {
        if (ring.Used >= ring.Slots)
            throw new InvalidOperationException("A uniform ring is full."); // EncodeScene sizes the rings first.
        int offset = ring.Used * stride;
        MemoryMarshal.Write(ring.Staging.AsSpan(offset), in values);
        ring.Used++;
        return (uint)offset;
    }

    /// <summary>Writes what a frame put in a ring to its buffer, ahead of the command buffer that reads it.</summary>
    private void Flush(ref UniformRing ring, int stride)
    {
        if (ring.Used > 0)
        {
            fixed (byte* data = ring.Staging)
                wgpuQueueWriteBuffer(_gpu.Queue, ring.Buffer, 0, data, (nuint)(ring.Used * stride));
        }
        ring.Used = 0;
    }

    private void CreateSceneGroup()
    {
        if (!_sceneGroup.IsNull)
            wgpuBindGroupRelease(_sceneGroup);
        WGPUBindGroupEntry* entries = stackalloc WGPUBindGroupEntry[9];
        for (int i = 0; i < 9; i++)
        {
            entries[i] = default;
            entries[i].Binding = (uint)i;
            entries[i].Size = WholeSize;
        }
        entries[0].Buffer = _passUniforms.Buffer;
        entries[0].Size = (ulong)sizeof(Shaders.Uniforms);
        entries[1].Buffer = _quads.Buffer;
        entries[2].Buffer = _sprites.Buffer;
        entries[3].Buffer = _clips.Buffer;
        entries[4].Buffer = _shadows.Buffer;
        entries[5].Buffer = _underlines.Buffer;
        entries[6].Buffer = _polySprites.Buffer;
        entries[7].Buffer = _composites.Buffer;
        entries[8].Buffer = _paths.Buffer;
        WGPUBindGroupDescriptor descriptor = default;
        descriptor.Layout = _gpu.SceneLayout;
        descriptor.EntryCount = 9;
        descriptor.Entries = entries;
        _sceneGroup = wgpuDeviceCreateBindGroup(_gpu.Device, &descriptor);
    }

    private void CreateEffectGroup()
    {
        if (!_effectGroup.IsNull)
            wgpuBindGroupRelease(_effectGroup);
        WGPUBindGroupEntry* entries = stackalloc WGPUBindGroupEntry[2];
        entries[0] = default;
        entries[0].Binding = 0;
        entries[0].Buffer = _effectUniforms.Buffer;
        entries[0].Size = (ulong)sizeof(EffectUniforms);
        entries[1] = default;
        entries[1].Binding = 1;
        entries[1].Buffer = _clips.Buffer;
        entries[1].Size = WholeSize;
        WGPUBindGroupDescriptor descriptor = default;
        descriptor.Layout = _gpu.EffectLayout;
        descriptor.EntryCount = 2;
        descriptor.Entries = entries;
        _effectGroup = wgpuDeviceCreateBindGroup(_gpu.Device, &descriptor);
    }

    private TextureObjects CreateTextureObjects(in TextureInfo info)
    {
        WGPUTextureDescriptor descriptor = default;
        descriptor.Usage = WGPUTextureUsage.TextureBinding | WGPUTextureUsage.CopyDst;
        if (info.Mipmapped || info.IsExternal)
            descriptor.Usage |= WGPUTextureUsage.RenderAttachment;
        descriptor.Dimension = WGPUTextureDimension.D2;
        descriptor.Size = new WGPUExtent3D { Width = (uint)info.Width, Height = (uint)info.Height, DepthOrArrayLayers = 1 };
        descriptor.Format = info.Format == TextureFormat.Alpha8 ? WGPUTextureFormat.R8Unorm : WGPUTextureFormat.RGBA8Unorm;
        descriptor.MipLevelCount = (uint)info.Levels;
        descriptor.SampleCount = 1;
        TextureObjects objects = default;
        BindColorTexture(descriptor, ref objects);
        return objects;
    }

    private void BindColorTexture(WGPUTextureDescriptor descriptor, ref TextureObjects objects)
    {
        objects.Texture = wgpuDeviceCreateTexture(_gpu.Device, &descriptor);
        objects.View = wgpuTextureCreateView(objects.Texture, null);

        WGPUBindGroupEntry mask = default;
        mask.Binding = 0;
        mask.TextureView = objects.View;
        objects.MaskGroup = CreateGroup(_gpu.MaskLayout, &mask, 1);

        WGPUBindGroupEntry* image = stackalloc WGPUBindGroupEntry[2];
        image[0] = default;
        image[0].Binding = 1;
        image[0].TextureView = objects.View;
        image[1] = default;
        image[1].Binding = 2;
        image[1].Sampler = _gpu.LinearSampler.Handle;
        objects.ImageGroup = CreateGroup(_gpu.ImageLayout, image, 2);
    }

    private TextureObjects CreateVideoObjects(in TextureInfo info)
    {
        TextureObjects objects = new() { VideoMatrix = new float[12] };
        WGPUTextureDescriptor descriptor = default;
        descriptor.Usage = WGPUTextureUsage.TextureBinding | WGPUTextureUsage.RenderAttachment;
        descriptor.Dimension = WGPUTextureDimension.D2;
        descriptor.Size = new WGPUExtent3D { Width = (uint)info.Width, Height = (uint)info.Height, DepthOrArrayLayers = 1 };
        descriptor.Format = WGPUTextureFormat.RGBA8Unorm;
        descriptor.MipLevelCount = 1;
        descriptor.SampleCount = 1;
        BindColorTexture(descriptor, ref objects);

        descriptor.Usage = WGPUTextureUsage.TextureBinding | WGPUTextureUsage.CopyDst;
        if (info.VideoFormat == VideoPixelFormat.Yuy2)
        {
            // One RGBA texel a pair of pixels, bound in both plane slots of the conversion.
            descriptor.Size = new WGPUExtent3D { Width = (uint)(info.Width + 1) / 2, Height = (uint)info.Height, DepthOrArrayLayers = 1 };
            descriptor.Format = WGPUTextureFormat.RGBA8Unorm;
            objects.LumaTexture = wgpuDeviceCreateTexture(_gpu.Device, &descriptor);
            objects.LumaView = wgpuTextureCreateView(objects.LumaTexture, null);
        }
        else
        {
            descriptor.Format = WGPUTextureFormat.R8Unorm;
            objects.LumaTexture = wgpuDeviceCreateTexture(_gpu.Device, &descriptor);
            objects.LumaView = wgpuTextureCreateView(objects.LumaTexture, null);

            descriptor.Size = new WGPUExtent3D { Width = (uint)(info.Width + 1) / 2, Height = (uint)(info.Height + 1) / 2, DepthOrArrayLayers = 1 };
            descriptor.Format = WGPUTextureFormat.RG8Unorm;
            objects.ChromaTexture = wgpuDeviceCreateTexture(_gpu.Device, &descriptor);
            objects.ChromaView = wgpuTextureCreateView(objects.ChromaTexture, null);
        }

        // The conversion's uniforms and bind group, made once: each frame writes the uniforms and reuses the group.
        WGPUBufferDescriptor buffer = default;
        buffer.Usage = WGPUBufferUsage.Uniform | WGPUBufferUsage.CopyDst;
        buffer.Size = (ulong)sizeof(Shaders.YuvUniforms);
        objects.VideoUniforms = wgpuDeviceCreateBuffer(_gpu.Device, &buffer);
        WGPUBindGroupEntry* entries = stackalloc WGPUBindGroupEntry[4];
        for (int e = 0; e < 4; e++)
            entries[e] = default;
        entries[0].Binding = 0;
        entries[0].Buffer = objects.VideoUniforms;
        entries[0].Size = (ulong)sizeof(Shaders.YuvUniforms);
        entries[1].Binding = 1;
        entries[1].TextureView = objects.LumaView;
        entries[2].Binding = 2;
        entries[2].TextureView = objects.ChromaView.IsNull ? objects.LumaView : objects.ChromaView;
        entries[3].Binding = 3;
        entries[3].Sampler = _gpu.LinearSampler.Handle;
        objects.VideoGroup = CreateGroup(_gpu.YuvLayout, entries, 4);
        return objects;
    }

    private void WriteVideoPlane(WGPUTexture plane, ReadOnlySpan<byte> data, int stride, int width, int height)
    {
        WGPUTexelCopyTextureInfo destination = default;
        destination.Texture = plane;
        destination.Aspect = WGPUTextureAspect.All;
        WGPUTexelCopyBufferLayout layout = new() { BytesPerRow = (uint)stride, RowsPerImage = (uint)height };
        WGPUExtent3D extent = new() { Width = (uint)width, Height = (uint)height, DepthOrArrayLayers = 1 };
        fixed (byte* bytes = data)
            wgpuQueueWriteTexture(_gpu.Queue, &destination, bytes, (nuint)data.Length, &layout, &extent);
    }

    private void EncodeVideoConversions(WGPUCommandEncoder encoder)
    {
        if (_dirtyVideoCount == 0)
            return;
        for (int i = 0; i < _dirtyVideoCount; i++)
        {
            int id = _dirtyVideos[i];
            if (!_textures.IsLive((uint)id))
                continue;
            ref TextureInfo info = ref _textures.At(id);
            ref TextureObjects objects = ref _objects[id];
            if (!objects.VideoDirty || objects.Texture.IsNull || objects.VideoGroup.IsNull || objects.VideoMatrix is null)
                continue;
            objects.VideoDirty = false;

            Shaders.YuvUniforms uniforms = new()
            {
                InverseWidth = 1f / info.Width,
                InverseHeight = 1f / info.Height,
                Format = (uint)info.VideoFormat,
            };
            for (int k = 0; k < 12; k++)
                uniforms.Matrix[k] = objects.VideoMatrix[k];
            wgpuQueueWriteBuffer(_gpu.Queue, objects.VideoUniforms, 0, &uniforms, (nuint)sizeof(Shaders.YuvUniforms));

            uint offset = 0;
            WGPURenderPassEncoder pass = BeginPass(encoder, objects.View, WGPULoadOp.Clear, default);
            wgpuRenderPassEncoderSetPipeline(pass, _gpu.YuvPipeline);
            wgpuRenderPassEncoderSetBindGroup(pass, 0, objects.VideoGroup, 1, &offset);
            wgpuRenderPassEncoderDraw(pass, 4, 1, 0, 0);
            EndPass(pass);
        }
        _dirtyVideoCount = 0;
    }

    private WGPUBindGroup CreateGroup(WGPUBindGroupLayout layout, WGPUBindGroupEntry* entries, int count)
    {
        WGPUBindGroupDescriptor descriptor = default;
        descriptor.Layout = layout;
        descriptor.EntryCount = (nuint)count;
        descriptor.Entries = entries;
        return wgpuDeviceCreateBindGroup(_gpu.Device, &descriptor);
    }

    private static void ReleaseTextureObjects(ref TextureObjects objects)
    {
        if (!objects.MaskGroup.IsNull) wgpuBindGroupRelease(objects.MaskGroup);
        if (!objects.ImageGroup.IsNull) wgpuBindGroupRelease(objects.ImageGroup);
        if (!objects.View.IsNull) wgpuTextureViewRelease(objects.View);
        if (!objects.Texture.IsNull)
        {
            wgpuTextureDestroy(objects.Texture);
            wgpuTextureRelease(objects.Texture);
        }
        if (!objects.LumaView.IsNull) wgpuTextureViewRelease(objects.LumaView);
        if (!objects.LumaTexture.IsNull)
        {
            wgpuTextureDestroy(objects.LumaTexture);
            wgpuTextureRelease(objects.LumaTexture);
        }
        if (!objects.ChromaView.IsNull) wgpuTextureViewRelease(objects.ChromaView);
        if (!objects.ChromaTexture.IsNull)
        {
            wgpuTextureDestroy(objects.ChromaTexture);
            wgpuTextureRelease(objects.ChromaTexture);
        }
        if (!objects.VideoGroup.IsNull) wgpuBindGroupRelease(objects.VideoGroup);
        ReleaseBuffer(ref objects.VideoUniforms);
        objects = default;
    }

    /// <summary>Draws every level of a mipmapped texture after the first from the level above it.</summary>
    private void GenerateMipmaps(WGPUTexture texture, in TextureInfo info)
    {
        int levels = info.Levels;
        WGPURenderPipeline pipeline = info.Format == TextureFormat.Alpha8 ? _gpu.MipmapAlphaPipeline : _gpu.MipmapRgbaPipeline;
        WGPUCommandEncoder encoder = wgpuDeviceCreateCommandEncoder(_gpu.Device, null);
        WGPUTextureViewDescriptor descriptor = default;
        descriptor.Dimension = WGPUTextureViewDimension.D2;
        descriptor.MipLevelCount = 1;
        descriptor.ArrayLayerCount = 1;
        descriptor.Aspect = WGPUTextureAspect.All;
        descriptor.BaseMipLevel = 0;
        WGPUTextureView previous = wgpuTextureCreateView(texture, &descriptor);
        Track(previous);
        int width = info.Width, height = info.Height;
        for (int level = 1; level < levels; level++)
        {
            descriptor.BaseMipLevel = (uint)level;
            WGPUTextureView view = wgpuTextureCreateView(texture, &descriptor);
            Track(view);
            Shaders.BlurUniforms uniforms = default;
            uniforms.SourceScaleX = uniforms.SourceScaleY = 2;
            uniforms.InverseSourceWidth = 1f / width;
            uniforms.InverseSourceHeight = 1f / height;
            uniforms.TapCount = 1;
            uint offset = Push(ref _mipUniforms, BlurSlot, uniforms);
            WGPUBindGroup group = BlurGroup(_mipUniforms.Buffer, previous);
            WGPURenderPassEncoder pass = BeginPass(encoder, view, WGPULoadOp.Clear, default);
            wgpuRenderPassEncoderSetPipeline(pass, pipeline);
            wgpuRenderPassEncoderSetBindGroup(pass, 0, group, 1, &offset);
            wgpuRenderPassEncoderDraw(pass, 4, 1, 0, 0);
            EndPass(pass);
            previous = view;
            width = Math.Max(1, width / 2);
            height = Math.Max(1, height / 2);
        }
        Flush(ref _mipUniforms, BlurSlot);
        Submit(encoder);
    }

    private void EnsureOffscreen(PixelSize size)
    {
        if (!_offscreen.IsNull && _offscreenSize == size)
            return;
        ReleaseOffscreen();

        WGPUTextureDescriptor descriptor = default;
        descriptor.Usage = WGPUTextureUsage.RenderAttachment | WGPUTextureUsage.TextureBinding;
        descriptor.Dimension = WGPUTextureDimension.D2;
        descriptor.Size = new WGPUExtent3D { Width = (uint)size.Width, Height = (uint)size.Height, DepthOrArrayLayers = 1 };
        descriptor.Format = _gpu.Format;
        descriptor.MipLevelCount = 1;
        descriptor.SampleCount = 1;
        _offscreen = wgpuDeviceCreateTexture(_gpu.Device, &descriptor);
        _offscreenView = wgpuTextureCreateView(_offscreen, null);
        WGPUBindGroupEntry entry = default;
        entry.Binding = 0;
        entry.TextureView = _offscreenView;
        _offscreenGroup = CreateGroup(_gpu.ReadbackLayout, &entry, 1);
        _offscreenSize = size;

        // The read-back canvas: created once per renderer, resized to twice the width.
        if (_readbackCanvasId is null)
            _readbackCanvasId = "fuju-readback-" + Interlocked.Increment(ref s_nextReadbackCanvas).ToString();
        string id = _readbackCanvasId;
        fixed (char* canvas = id)
            Browser.fuju_web_readback_canvas(canvas, id.Length, size.Width * 2, size.Height);
        if (_readbackSurface.IsNull)
        {
            string selector = "#" + id;
            int length = selector.Length;
            byte* utf8 = stackalloc byte[length + 1];
            for (int i = 0; i < length; i++)
                utf8[i] = (byte)selector[i];
            utf8[length] = 0;
            WGPUEmscriptenSurfaceSourceCanvasHTMLSelector source = default;
            source.Chain.SType = WGPUSType.EmscriptenSurfaceSourceCanvasHTMLSelector;
            source.Selector.Data = utf8;
            source.Selector.Length = (nuint)length;
            WGPUSurfaceDescriptor surface = default;
            surface.NextInChain = &source.Chain;
            _readbackSurface = wgpuInstanceCreateSurface(_gpu.Instance, &surface);
        }
        Configure(_readbackSurface, new PixelSize(size.Width * 2, size.Height));
    }

    private void ReleaseOffscreen()
    {
        if (!_offscreenGroup.IsNull) wgpuBindGroupRelease(_offscreenGroup);
        if (!_offscreenView.IsNull) wgpuTextureViewRelease(_offscreenView);
        if (!_offscreen.IsNull)
        {
            wgpuTextureDestroy(_offscreen);
            wgpuTextureRelease(_offscreen);
        }
        _offscreenGroup = default;
        _offscreenView = default;
        _offscreen = default;
        _offscreenSize = default;
    }

    private void ReleaseObjects(bool keepTextureEntries)
    {
        ReleaseSurface();
        ReleaseOffscreen();
        ReleaseTransient();
        if (!_readbackSurface.IsNull)
        {
            wgpuSurfaceUnconfigure(_readbackSurface);
            wgpuSurfaceRelease(_readbackSurface);
        }
        _readbackSurface = default;
        if (!_sceneGroup.IsNull) wgpuBindGroupRelease(_sceneGroup);
        _sceneGroup = default;
        if (!_effectGroup.IsNull) wgpuBindGroupRelease(_effectGroup);
        _effectGroup = default;
        ReleaseBuffer(ref _quads.Buffer);
        ReleaseBuffer(ref _sprites.Buffer);
        ReleaseBuffer(ref _clips.Buffer);
        ReleaseBuffer(ref _shadows.Buffer);
        ReleaseBuffer(ref _underlines.Buffer);
        ReleaseBuffer(ref _polySprites.Buffer);
        ReleaseBuffer(ref _composites.Buffer);
        _quads = _sprites = _clips = _shadows = _underlines = _polySprites = _composites = default;
        ReleasePathObjects();
        ReleaseBuffer(ref _passUniforms.Buffer);
        ReleaseBuffer(ref _compositeUniforms.Buffer);
        ReleaseBuffer(ref _blurUniforms.Buffer);
        ReleaseBuffer(ref _mipUniforms.Buffer);
        ReleaseBuffer(ref _effectUniforms.Buffer);
        _passUniforms.Slots = _compositeUniforms.Slots = _blurUniforms.Slots = _mipUniforms.Slots = _effectUniforms.Slots = 0;
        _dirtyVideoCount = 0;
        if (!_transparentView.IsNull) wgpuTextureViewRelease(_transparentView);
        if (!_transparent.IsNull)
        {
            wgpuTextureDestroy(_transparent);
            wgpuTextureRelease(_transparent);
        }
        _transparentView = default;
        _transparent = default;
        for (int i = 0; i < _targetCount; i++)
            ReleaseTarget(ref _targets[i]);
        _targetCount = 0;
        for (int i = 1; i < _textures.Count; i++)
            ReleaseTextureObjects(ref _objects[i]);
        if (!keepTextureEntries)
            _objects = [];
    }

    private static void ReleaseBuffer(ref WGPUBuffer buffer)
    {
        if (!buffer.IsNull)
        {
            wgpuBufferDestroy(buffer);
            wgpuBufferRelease(buffer);
        }
        buffer = default;
    }

    private static void ReleaseTarget(ref PooledTarget target)
    {
        if (!target.View.IsNull) wgpuTextureViewRelease(target.View);
        if (!target.Texture.IsNull)
        {
            wgpuTextureDestroy(target.Texture);
            wgpuTextureRelease(target.Texture);
        }
        target = default;
    }

    /// <summary>
    /// Uploads the scene and encodes it into <paramref name="target"/>: one pass, or with its layers each drawn into
    /// a pooled texture first. The uniform rings are written before this returns, ahead of the caller's submission.
    /// </summary>
    private void EncodeScene(WGPUCommandEncoder encoder, Target target, PixelSize size, Scene scene, Color clear)
    {
        EncodeVideoConversions(encoder);
        ReadOnlySpan<Batch> batches = scene.Batches;
        ReadOnlySpan<LayerInfo> layers = scene.Layers;
        int compositeCount = scene.LayerComposites.Length;

        // Every pass, composite and blur pass of this frame has its own uniform slot; the passes of paths share one.
        ReadOnlySpan<SceneEffectPass> effectPasses = scene.EffectPasses;
        int effectSlots = 1;
        int blurSlots = compositeCount * 3 + 2;
        for (int i = 0; i < effectPasses.Length; i++)
        {
            switch (effectPasses[i].Kind)
            {
                case SceneEffectPass.ShaderKind: effectSlots++; blurSlots += 2; break;
                case SceneEffectPass.BlurKind: blurSlots += 4; break;
            }
        }
        bool grown = EnsureRing(ref _passUniforms, layers.Length + 3, PassSlot);
        EnsureRing(ref _compositeUniforms, compositeCount + 1, CompositeSlot);
        EnsureRing(ref _blurUniforms, blurSlots, BlurSlot);
        if (EnsureRing(ref _effectUniforms, effectSlots, EffectSlot))
            CreateEffectGroup();
        if (batches.Length > 0)
        {
            grown |= Upload(ref _quads, MemoryMarshal.AsBytes(scene.Quads), scene.Quads.Length, Shaders.QuadStride, scene.GetChanges(_quads.Version, PrimitiveKind.Quad), scene.Version);
            grown |= Upload(ref _sprites, MemoryMarshal.AsBytes(scene.MonoSprites), scene.MonoSprites.Length, Shaders.MonoSpriteStride, scene.GetChanges(_sprites.Version, PrimitiveKind.MonoSprite), scene.Version);
            grown |= Upload(ref _clips, MemoryMarshal.AsBytes(scene.Clips), scene.Clips.Length, Shaders.ClipStride, scene.GetClipChanges(_clips.Version), scene.Version);
            grown |= Upload(ref _shadows, MemoryMarshal.AsBytes(scene.Shadows), scene.Shadows.Length, Shaders.ShadowStride, scene.GetChanges(_shadows.Version, PrimitiveKind.Shadow), scene.Version);
            grown |= Upload(ref _underlines, MemoryMarshal.AsBytes(scene.Underlines), scene.Underlines.Length, Shaders.UnderlineStride, scene.GetChanges(_underlines.Version, PrimitiveKind.Underline), scene.Version);
            grown |= Upload(ref _polySprites, MemoryMarshal.AsBytes(scene.PolySprites), scene.PolySprites.Length, Shaders.PolySpriteStride, scene.GetChanges(_polySprites.Version, PrimitiveKind.PolySprite), scene.Version);
            grown |= Upload(ref _composites, MemoryMarshal.AsBytes(scene.LayerComposites), compositeCount, Shaders.CompositeStride, scene.GetChanges(_composites.Version, PrimitiveKind.Layer), scene.Version);
            grown |= UploadPaths(scene, size);
        }
        if (grown)
        {
            CreateSceneGroup();
            CreateEffectGroup();
        }
        if (batches.Length > 0 && (!scene.PathFills.IsEmpty || !scene.LayerMasks.IsEmpty))
            EncodePaths(encoder, scene);

        var surface = new PixelRect(0, 0, size.Width, size.Height);
        if (layers.Length <= 1)
        {
            EncodePass(encoder, target, surface, 0, batches.Length, clear, scene);
        }
        else
        {
            _frameNumber++;
            _plan.Plan(scene, size);
            ReadOnlySpan<PixelRect> rects = _plan.Rects;
            if (_layerTargets.Length < layers.Length)
                _layerTargets = new int[Math.Max(layers.Length, _layerTargets.Length * 2)];
            _layerTargets[0] = -1;
            for (int l = layers.Length - 1; l >= 1; l--)
            {
                _layerTargets[l] = -1;
                PixelRect rect = rects[l];
                if (rect.IsEmpty)
                    continue;
                int index = AcquireTarget(rect.Width, rect.Height);
                _layerTargets[l] = index;
                PooledTarget pooled = _targets[index];
                EncodePass(encoder, new Target(pooled.View, pooled.View, pooled.Width, pooled.Height), rect,
                    layers[l].BatchStart, layers[l].BatchCount, default, scene);
            }

            if (layers[0].HasBackdrop && target.Sampled.IsNull)
            {
                // The canvas cannot be sampled: layer zero goes through a texture that can, then is copied.
                int index = AcquireTarget(size.Width, size.Height);
                PooledTarget root = _targets[index];
                EncodePass(encoder, new Target(root.View, root.View, root.Width, root.Height), surface,
                    layers[0].BatchStart, layers[0].BatchCount, clear, scene);
                Shaders.BlurUniforms copy = default;
                copy.SourceScaleX = copy.SourceScaleY = 1;
                copy.InverseSourceWidth = 1f / root.Width;
                copy.InverseSourceHeight = 1f / root.Height;
                copy.TapCount = 1;
                EncodeFullscreen(encoder, target.View, _gpu.DownsamplePipeline, ref copy, root.View);
            }
            else
            {
                EncodePass(encoder, target, surface, layers[0].BatchStart, layers[0].BatchCount, clear, scene);
            }

            ReleaseTargets();
        }

        Flush(ref _passUniforms, PassSlot);
        Flush(ref _compositeUniforms, CompositeSlot);
        Flush(ref _blurUniforms, BlurSlot);
        Flush(ref _effectUniforms, EffectSlot);
    }

    private static WGPURenderPassEncoder BeginPass(WGPUCommandEncoder encoder, WGPUTextureView view, WGPULoadOp load, Color clear)
    {
        WGPURenderPassColorAttachment attachment = default;
        attachment.View = view;
        attachment.DepthSlice = DepthSliceUndefined;
        attachment.LoadOp = load;
        attachment.StoreOp = WGPUStoreOp.Store;
        attachment.ClearValue = new WGPUColor { R = clear.R * clear.A, G = clear.G * clear.A, B = clear.B * clear.A, A = clear.A };
        WGPURenderPassDescriptor descriptor = default;
        descriptor.ColorAttachmentCount = 1;
        descriptor.ColorAttachments = &attachment;
        return wgpuCommandEncoderBeginRenderPass(encoder, &descriptor);
    }

    private static void EndPass(WGPURenderPassEncoder pass)
    {
        wgpuRenderPassEncoderEnd(pass);
        wgpuRenderPassEncoderRelease(pass);
    }

    /// <summary>Clears a target and draws the batches of one layer into it; the target covers <paramref name="rect"/> of the window.</summary>
    private void EncodePass(WGPUCommandEncoder encoder, Target target, PixelRect rect, int batchStart, int batchCount, Color clear, Scene scene)
    {
        WGPURenderPassEncoder pass = BeginPass(encoder, target.View, WGPULoadOp.Clear, clear);
        if (batchCount <= 0)
        {
            EndPass(pass);
            return;
        }

        Shaders.Uniforms uniforms = new()
        {
            ViewportWidth = target.Width,
            ViewportHeight = target.Height,
            ClipCount = (uint)scene.Clips.Length,
            TextContrast = scene.GlyphCorrection.Contrast,
            TextGamma = scene.GlyphCorrection.GammaRatios,
            OriginX = rect.X,
            OriginY = rect.Y,
        };
        uint offset = Push(ref _passUniforms, PassSlot, uniforms);
        wgpuRenderPassEncoderSetBindGroup(pass, 0, _sceneGroup, 1, &offset);

        ReadOnlySpan<Batch> batches = scene.Batches;
        WGPURenderPipeline pipeline = default;
        WGPUBindGroup boundGroup = default;
        for (int i = batchStart; i < batchStart + batchCount; i++)
        {
            Batch batch = batches[i];
            if (batch.Count <= 0)
                continue;

            WGPURenderPipeline next;
            switch (batch.Kind)
            {
                case PrimitiveKind.Quad:
                    TextureTable.CheckRange(batch, scene.Quads.Length);
                    next = _gpu.QuadPipeline;
                    break;

                case PrimitiveKind.MonoSprite:
                case PrimitiveKind.PolySprite:
                {
                    bool mono = batch.Kind == PrimitiveKind.MonoSprite;
                    TextureTable.CheckRange(batch, mono ? scene.MonoSprites.Length : scene.PolySprites.Length);
                    uint texture = batch.Texture.Value;
                    if (!_textures.IsLive(texture) || _objects[texture].Texture.IsNull)
                        continue; // The texture was destroyed; nothing sensible can be drawn.
                    WGPUBindGroup group = mono ? _objects[texture].MaskGroup : _objects[texture].ImageGroup;
                    if (group.Handle != boundGroup.Handle)
                    {
                        wgpuRenderPassEncoderSetBindGroup(pass, 1, group, 0, null);
                        boundGroup = group;
                    }
                    next = mono ? _gpu.MonoSpritePipeline : _gpu.PolySpritePipeline;
                    break;
                }

                case PrimitiveKind.Shadow:
                    TextureTable.CheckRange(batch, scene.Shadows.Length);
                    next = _gpu.ShadowPipeline;
                    break;

                case PrimitiveKind.Underline:
                    TextureTable.CheckRange(batch, scene.Underlines.Length);
                    next = _gpu.UnderlinePipeline;
                    break;

                case PrimitiveKind.Path:
                    TextureTable.CheckRange(batch, scene.PathFills.Length);
                    if (_pathGroup.IsNull)
                        continue;
                    if (_pathGroup.Handle != boundGroup.Handle)
                    {
                        wgpuRenderPassEncoderSetBindGroup(pass, 1, _pathGroup, 0, null);
                        boundGroup = _pathGroup;
                    }
                    next = _gpu.PathPipeline;
                    break;

                case PrimitiveKind.Layer:
                    TextureTable.CheckRange(batch, scene.LayerComposites.Length);
                    for (int c = 0; c < batch.Count; c++)
                        pass = EncodeComposite(encoder, pass, target, rect, offset, batch.Start + c, scene);
                    pipeline = default;
                    boundGroup = default; // The composite binds its own group 1, and may have begun a new pass.
                    continue;

                default:
                    continue;
            }

            if (next.Handle != pipeline.Handle)
            {
                wgpuRenderPassEncoderSetPipeline(pass, next);
                pipeline = next;
            }
            wgpuRenderPassEncoderDraw(pass, 4, (uint)batch.Count, 0, (uint)batch.Start);
        }

        EndPass(pass);
    }

    /// <summary>
    /// Draws one layer composite into the pass's target. A backdrop blur ends the pass, blurs the region of the
    /// target the composite reads into a pooled texture, and begins the pass again over what was drawn; the pass to
    /// continue with is returned.
    /// </summary>
    private WGPURenderPassEncoder EncodeComposite(WGPUCommandEncoder encoder, WGPURenderPassEncoder pass, Target target, PixelRect rect,
        uint passOffset, int index, Scene scene)
    {
        ref readonly LayerComposite composite = ref scene.LayerComposites[index];
        int source = (int)composite.Source;
        int layerTarget = source > 0 && source < scene.Layers.Length ? _layerTargets[source] : -1;
        PixelRect content = layerTarget >= 0 ? _plan.Rects[source] : default;
        bool hasEffect = composite.Effect != 0 && composite.Effect <= (uint)scene.LayerEffects.Length;
        if (!hasEffect)
        {
            if (content.IsEmpty)
                return pass;
            Shaders.CompositeUniforms simple = new()
            {
                ContentX = content.X,
                ContentY = content.Y,
                ContentWidth = content.Width,
                ContentHeight = content.Height,
                BackdropScale = 1,
                BackdropWidth = 1,
                BackdropHeight = 1,
            };
            DrawComposite(pass, passOffset, index, layerTarget, -1, ref simple, scene);
            return pass;
        }

        ref readonly LayerEffectData effect = ref scene.LayerEffects[(int)composite.Effect - 1];
        ReadOnlySpan<SceneEffectPass> passes = scene.EffectPasses.Slice(effect.PassStart, effect.PassCount);
        ReadOnlySpan<ClipRect> clips = scene.Clips;
        uint clipIndex = composite.Clip < (uint)clips.Length ? composite.Clip : 0;
        ref readonly ClipRect clip = ref clips[(int)clipIndex];

        for (int i = 0; i < passes.Length; i++)
        {
            if (passes[i].Kind == SceneEffectPass.ShaderKind &&
                (passes[i].Shader is not { } shader || !_gpu.TryPrepareEffect(shader)))
            {
                return EncodeCompositeFallback(encoder, pass, target, rect, passOffset, index, composite, clip.Bounds, layerTarget, content, scene);
            }
        }

        PixelRect region = IntersectRect(InflateRect(CoverRect(composite.Bounds), 1), IntersectRect(rect, CoverRect(clip.Bounds)));
        if (region.IsEmpty)
            return pass;

        int lastIdx = passes.Length - 1;
        bool hasDirectBackdropRead = false;
        for (int i = 0; i < passes.Length; i++)
        {
            ref readonly SceneEffectPass ep = ref passes[i];
            if (ep.Kind != SceneEffectPass.BlurKind && (ep.Input0.IsBackdrop || ep.Input1.IsBackdrop))
            {
                hasDirectBackdropRead = true;
                break;
            }
        }

        bool needsOffscreen = passes.Length > 1 ||
            passes[0].Kind == SceneEffectPass.BlurKind ||
            hasDirectBackdropRead;

        int backdropCopy = -1;
        PixelRect backdropCopyRect = default;
        if (needsOffscreen)
        {
            EndPass(pass);
            if (hasDirectBackdropRead && !target.Sampled.IsNull)
            {
                int copyMargin = (int)MathF.Ceiling(effect.BackdropReach) + 2;
                backdropCopyRect = IntersectRect(InflateRect(region, copyMargin), rect);
                if (!backdropCopyRect.IsEmpty)
                {
                    backdropCopy = AcquireTarget(backdropCopyRect.Width, backdropCopyRect.Height);
                    Shaders.BlurUniforms copy = new()
                    {
                        SourceOffsetX = backdropCopyRect.X - rect.X,
                        SourceOffsetY = backdropCopyRect.Y - rect.Y,
                        SourceScaleX = 1,
                        SourceScaleY = 1,
                        InverseSourceWidth = 1f / target.Width,
                        InverseSourceHeight = 1f / target.Height,
                        TapCount = 1,
                    };
                    EncodeFullscreen(encoder, _targets[backdropCopy].View, _gpu.DownsamplePipeline, ref copy, target.Sampled);
                }
            }
        }

        Span<int> passTargets = stackalloc int[EffectPass.MaxPasses + 1];
        Span<int> passOriginX = stackalloc int[EffectPass.MaxPasses + 1];
        Span<int> passOriginY = stackalloc int[EffectPass.MaxPasses + 1];
        Span<int> passScales = stackalloc int[EffectPass.MaxPasses + 1];
        Span<int> passValidW = stackalloc int[EffectPass.MaxPasses + 1];
        Span<int> passValidH = stackalloc int[EffectPass.MaxPasses + 1];
        Span<float> passMode = stackalloc float[EffectPass.MaxPasses + 1];
        passTargets.Fill(-1);

        int intermediateEnd = passes[lastIdx].Kind is SceneEffectPass.CompositeKind or SceneEffectPass.ShaderKind
            ? lastIdx
            : passes.Length;

        for (int pi = 0; pi < intermediateEnd; pi++)
        {
            ref readonly SceneEffectPass p = ref passes[pi];
            if (p.Kind == SceneEffectPass.BlurKind)
            {
                EncodeEffectBlurPass(encoder, target, rect, region, composite.Bounds,
                    layerTarget, content, in p, pi, passTargets, passOriginX, passOriginY, passScales,
                    passValidW, passValidH, passMode);
            }
            else if (p.Kind == SceneEffectPass.ShaderKind)
            {
                int divisor = Math.Max((int)p.ScaleDivisor, 1);
                PixelRect extent = InflateRect(region, (int)MathF.Ceiling(p.OutputMargin) + 1);
                int vw = Math.Max(1, (extent.Width + divisor - 1) / divisor);
                int vh = Math.Max(1, (extent.Height + divisor - 1) / divisor);
                int outTarget = AcquireTarget(vw, vh);
                if (!_gpu.TryGetEffectPipeline(p.Shader!, blend: false, out WGPURenderPipeline interPipe))
                    continue;

                var quadRect = new Rect(extent.X, extent.Y, vw * divisor, vh * divisor);
                PooledTarget dst = _targets[outTarget];
                EffectUniforms uniforms = BuildEffectUniforms(
                    in p, in effect, in composite, 0, clips.Length,
                    extent.X, extent.Y, dst.Width, dst.Height, divisor, isFinal: false,
                    quadRect, layerTarget, content, backdropCopy, backdropCopyRect,
                    passTargets, passOriginX, passOriginY, passScales, passValidW, passValidH, passMode, scene,
                    out WGPUBindGroup tex0Group, out WGPUBindGroup tex1Group);
                uint effectOffset = Push(ref _effectUniforms, EffectSlot, uniforms);

                WGPURenderPassEncoder subPass = BeginPass(encoder, dst.View, WGPULoadOp.Clear, default);
                wgpuRenderPassEncoderSetPipeline(subPass, interPipe);
                wgpuRenderPassEncoderSetBindGroup(subPass, 0, _effectGroup, 1, &effectOffset);
                wgpuRenderPassEncoderSetBindGroup(subPass, 1, tex0Group, 0, null);
                wgpuRenderPassEncoderSetBindGroup(subPass, 2, tex1Group, 0, null);
                wgpuRenderPassEncoderDraw(subPass, 4, 1, 0, 0);
                EndPass(subPass);

                passTargets[pi] = outTarget;
                passOriginX[pi] = extent.X;
                passOriginY[pi] = extent.Y;
                passScales[pi] = divisor;
                passValidW[pi] = vw;
                passValidH[pi] = vh;
                passMode[pi] = (!p.Input0.IsBackdrop && !p.Input1.IsBackdrop &&
                                 ((p.Input0.IsContent && !p.Input1.IsBackdrop) ||
                                  (p.Input0.TryGetPass(out int pk) && passMode[pk] > 1.5f && p.Input1.IsNone)))
                    ? EffectUniforms.SourceZeroOutside
                    : EffectUniforms.SourceClamp;
            }
        }

        ref readonly SceneEffectPass finalPass = ref passes[lastIdx];
        if (finalPass.Kind == SceneEffectPass.CompositeKind)
        {
            ResolveCompositeFinal(encoder, finalPass, layerTarget, content, backdropCopy, backdropCopyRect, region,
                passTargets, passOriginX, passOriginY, passScales, passValidW, passValidH,
                out int frontTarget, out int backTarget, out Shaders.CompositeUniforms values);

            if (needsOffscreen)
            {
                pass = BeginPass(encoder, target.View, WGPULoadOp.Load, default);
                wgpuRenderPassEncoderSetBindGroup(pass, 0, _sceneGroup, 1, &passOffset);
            }

            if (frontTarget < 0 && backTarget < 0)
                return pass;

            DrawComposite(pass, passOffset, index, frontTarget, backTarget, ref values, scene);
            return pass;
        }

        if (finalPass.Kind == SceneEffectPass.ShaderKind)
        {
            if (!_gpu.TryGetEffectPipeline(finalPass.Shader!, blend: !finalPass.ReplacesBackdrop, out WGPURenderPipeline finalPipe))
            {
                if (needsOffscreen)
                {
                    pass = BeginPass(encoder, target.View, WGPULoadOp.Load, default);
                    wgpuRenderPassEncoderSetBindGroup(pass, 0, _sceneGroup, 1, &passOffset);
                }
                return pass;
            }

            EffectUniforms uniforms = BuildEffectUniforms(
                in finalPass, in effect, in composite, clip.NeedsShape ? clipIndex : 0u, clips.Length,
                rect.X, rect.Y, target.Width, target.Height, pixelScale: 1, isFinal: true,
                new Rect(region.X, region.Y, region.Width, region.Height),
                layerTarget, content, backdropCopy, backdropCopyRect,
                passTargets, passOriginX, passOriginY, passScales, passValidW, passValidH, passMode, scene,
                out WGPUBindGroup tex0Group, out WGPUBindGroup tex1Group);
            uint effectOffset = Push(ref _effectUniforms, EffectSlot, uniforms);

            if (needsOffscreen)
                pass = BeginPass(encoder, target.View, WGPULoadOp.Load, default);

            wgpuRenderPassEncoderSetPipeline(pass, finalPipe);
            wgpuRenderPassEncoderSetBindGroup(pass, 0, _effectGroup, 1, &effectOffset);
            wgpuRenderPassEncoderSetBindGroup(pass, 1, tex0Group, 0, null);
            wgpuRenderPassEncoderSetBindGroup(pass, 2, tex1Group, 0, null);
            wgpuRenderPassEncoderDraw(pass, 4, 1, 0, 0);

            // Restore group 0 to the pass's Scene bind group for subsequent batches.
            wgpuRenderPassEncoderSetBindGroup(pass, 0, _sceneGroup, 1, &passOffset);
            return pass;
        }

        int blurIdx = passTargets[lastIdx];
        Shaders.CompositeUniforms blurValues = new()
        {
            ContentX = content.X,
            ContentY = content.Y,
            ContentWidth = content.Width,
            ContentHeight = content.Height,
            BackdropX = passOriginX[lastIdx],
            BackdropY = passOriginY[lastIdx],
            BackdropScale = passScales[lastIdx],
            BackdropWidth = blurIdx >= 0 ? _targets[blurIdx].Width : 1,
            BackdropHeight = blurIdx >= 0 ? _targets[blurIdx].Height : 1,
        };
        if (needsOffscreen)
        {
            pass = BeginPass(encoder, target.View, WGPULoadOp.Load, default);
            wgpuRenderPassEncoderSetBindGroup(pass, 0, _sceneGroup, 1, &passOffset);
        }
        if (blurIdx >= 0 || layerTarget >= 0)
            DrawComposite(pass, passOffset, index, layerTarget, blurIdx, ref blurValues, scene);
        return pass;
    }

    private void DrawComposite(WGPURenderPassEncoder pass, uint passOffset, int index, int frontTarget, int backTarget,
        ref Shaders.CompositeUniforms values, Scene scene)
    {
        ref readonly LayerComposite composite = ref scene.LayerComposites[index];
        if ((composite.Flags & LayerComposite.PathMaskFlag) != 0)
        {
            if (!_pathLayout.TryGetMask(scene, composite, out Point maskOffset, out int maskLayer))
                return;
            values.MaskOffsetX = maskOffset.X;
            values.MaskOffsetY = maskOffset.Y;
            values.MaskLayer = (uint)maskLayer;
        }

        uint compositeOffset = Push(ref _compositeUniforms, CompositeSlot, values);
        WGPUBindGroupEntry* entries = stackalloc WGPUBindGroupEntry[5];
        for (int i = 0; i < 5; i++)
            entries[i] = default;
        entries[0].Binding = 2;
        entries[0].Sampler = _gpu.LinearSampler.Handle;
        entries[1].Binding = 3;
        entries[1].TextureView = frontTarget >= 0 ? _targets[frontTarget].View : _transparentView;
        entries[2].Binding = 4;
        entries[2].TextureView = backTarget >= 0 ? _targets[backTarget].View : _transparentView;
        entries[3].Binding = 5;
        entries[3].Buffer = _compositeUniforms.Buffer;
        entries[3].Size = (ulong)sizeof(Shaders.CompositeUniforms);
        entries[4].Binding = 6;
        entries[4].TextureView = CurrentPathCoverageView;
        WGPUBindGroup group = CreateGroup(_gpu.CompositeLayout, entries, 5);
        Track(group);

        wgpuRenderPassEncoderSetPipeline(pass, _gpu.CompositePipeline);
        wgpuRenderPassEncoderSetBindGroup(pass, 0, _sceneGroup, 1, &passOffset);
        wgpuRenderPassEncoderSetBindGroup(pass, 1, group, 1, &compositeOffset);
        wgpuRenderPassEncoderDraw(pass, 4, 1, 0, (uint)index);
    }

    private WGPURenderPassEncoder EncodeCompositeFallback(WGPUCommandEncoder encoder, WGPURenderPassEncoder pass,
        Target target, PixelRect rect, uint passOffset, int index, in LayerComposite composite, Rect clipBounds,
        int layerTarget, PixelRect content, Scene scene)
    {
        Shaders.CompositeUniforms values = new()
        {
            ContentX = content.X,
            ContentY = content.Y,
            ContentWidth = content.Width,
            ContentHeight = content.Height,
            BackdropScale = 1,
            BackdropWidth = 1,
            BackdropHeight = 1,
        };

        int blurred = -1;
        if (LayerEffectData.TryGetBackdropBlurSigma(scene, composite.Effect, out float sigma) && !target.Sampled.IsNull)
        {
            EndPass(pass);
            blurred = EncodeBackdrop(encoder, target, rect, composite, clipBounds, sigma, ref values);
            pass = BeginPass(encoder, target.View, WGPULoadOp.Load, default);
            wgpuRenderPassEncoderSetBindGroup(pass, 0, _sceneGroup, 1, &passOffset);
            if (blurred < 0 && content.IsEmpty)
                return pass;
        }
        else if (content.IsEmpty)
        {
            return pass;
        }

        DrawComposite(pass, passOffset, index, layerTarget, blurred, ref values, scene);
        return pass;
    }

    private void ResolveCompositeFinal(WGPUCommandEncoder encoder, in SceneEffectPass finalPass,
        int layerTarget, PixelRect content, int backdropCopy, PixelRect backdropCopyRect, PixelRect region,
        ReadOnlySpan<int> passTargets, ReadOnlySpan<int> passOriginX, ReadOnlySpan<int> passOriginY,
        ReadOnlySpan<int> passScales, ReadOnlySpan<int> passValidW, ReadOnlySpan<int> passValidH,
        out int frontTarget, out int backTarget, out Shaders.CompositeUniforms values)
    {
        values = new Shaders.CompositeUniforms { BackdropScale = 1, BackdropWidth = 1, BackdropHeight = 1 };
        frontTarget = -1;
        backTarget = -1;

        if (finalPass.Input0.IsContent)
        {
            frontTarget = layerTarget;
            values.ContentX = content.X;
            values.ContentY = content.Y;
            values.ContentWidth = content.Width;
            values.ContentHeight = content.Height;
        }
        else if (finalPass.Input0.IsBackdrop && backdropCopy >= 0)
        {
            frontTarget = backdropCopy;
            values.ContentX = backdropCopyRect.X;
            values.ContentY = backdropCopyRect.Y;
            values.ContentWidth = backdropCopyRect.Width;
            values.ContentHeight = backdropCopyRect.Height;
        }
        else if (finalPass.Input0.TryGetPass(out int fk) && passTargets[fk] >= 0)
        {
            int src = passTargets[fk];
            int s = passScales[fk];
            if (s <= 1)
            {
                frontTarget = src;
                values.ContentX = passOriginX[fk];
                values.ContentY = passOriginY[fk];
                values.ContentWidth = passValidW[fk];
                values.ContentHeight = passValidH[fk];
            }
            else
            {
                int up = AcquireTarget(region.Width, region.Height);
                Shaders.BlurUniforms upsample = new()
                {
                    SourceOffsetX = (region.X - passOriginX[fk]) / (float)s,
                    SourceOffsetY = (region.Y - passOriginY[fk]) / (float)s,
                    SourceScaleX = 1f / s,
                    SourceScaleY = 1f / s,
                    InverseSourceWidth = 1f / _targets[src].Width,
                    InverseSourceHeight = 1f / _targets[src].Height,
                    TapCount = 1,
                };
                EncodeFullscreen(encoder, _targets[up].View, _gpu.DownsamplePipeline, ref upsample, _targets[src].View);
                frontTarget = up;
                values.ContentX = region.X;
                values.ContentY = region.Y;
                values.ContentWidth = region.Width;
                values.ContentHeight = region.Height;
            }
        }

        if (finalPass.Input1.IsBackdrop && backdropCopy >= 0)
        {
            backTarget = backdropCopy;
            values.BackdropX = backdropCopyRect.X;
            values.BackdropY = backdropCopyRect.Y;
            values.BackdropScale = 1;
            values.BackdropWidth = _targets[backdropCopy].Width;
            values.BackdropHeight = _targets[backdropCopy].Height;
        }
        else if (finalPass.Input1.IsContent && layerTarget >= 0)
        {
            backTarget = layerTarget;
            values.BackdropX = content.X;
            values.BackdropY = content.Y;
            values.BackdropScale = 1;
            values.BackdropWidth = _targets[layerTarget].Width;
            values.BackdropHeight = _targets[layerTarget].Height;
        }
        else if (finalPass.Input1.TryGetPass(out int bk) && passTargets[bk] >= 0)
        {
            int src = passTargets[bk];
            backTarget = src;
            values.BackdropX = passOriginX[bk];
            values.BackdropY = passOriginY[bk];
            values.BackdropScale = passScales[bk];
            values.BackdropWidth = _targets[src].Width;
            values.BackdropHeight = _targets[src].Height;
        }
    }

    private EffectUniforms BuildEffectUniforms(
        in SceneEffectPass pass, in LayerEffectData effect, in LayerComposite composite,
        uint clipShape, int clipCount,
        float targetOriginX, float targetOriginY, int targetWidth, int targetHeight, int pixelScale, bool isFinal,
        in Rect quadRect, int layerTarget, PixelRect content, int backdropCopy, PixelRect backdropCopyRect,
        ReadOnlySpan<int> passTargets, ReadOnlySpan<int> passOriginX, ReadOnlySpan<int> passOriginY,
        ReadOnlySpan<int> passScales, ReadOnlySpan<int> passValidW, ReadOnlySpan<int> passValidH,
        ReadOnlySpan<float> passMode, Scene scene,
        out WGPUBindGroup tex0Group, out WGPUBindGroup tex1Group)
    {
        uint flags = isFinal ? EffectUniforms.FlagFinal : 0u;
        if (isFinal && (composite.Flags & LayerComposite.ShapeFlag) != 0)
            flags |= EffectUniforms.FlagShape;
        if (isFinal && clipShape != 0)
            flags |= EffectUniforms.FlagRoundedClip;
        if (isFinal && pass.ReplacesBackdrop)
            flags |= EffectUniforms.FlagReplace;

        EffectUniforms u = new()
        {
            TargetOriginX = targetOriginX,
            TargetOriginY = targetOriginY,
            TargetWidth = targetWidth,
            TargetHeight = targetHeight,
            QuadMinX = quadRect.X,
            QuadMinY = quadRect.Y,
            QuadMaxX = quadRect.Right,
            QuadMaxY = quadRect.Bottom,
            BoundsX = composite.Bounds.X,
            BoundsY = composite.Bounds.Y,
            BoundsWidth = composite.Bounds.Width,
            BoundsHeight = composite.Bounds.Height,
            CornerTopLeft = composite.CornerRadii.TopLeft,
            CornerTopRight = composite.CornerRadii.TopRight,
            CornerBottomRight = composite.CornerRadii.BottomRight,
            CornerBottomLeft = composite.CornerRadii.BottomLeft,
            ClipIndex = clipShape,
            ClipCount = clipCount,
            LogicalScale = effect.LogicalScale,
            Opacity = composite.Opacity,
            PixelScale = pixelScale,
            Flags = flags,
            ParamCount = pass.ParamCount,
        };

        WGPUTextureView tex0 = ResolveEffectInput(pass.Input0, layerTarget, content, backdropCopy, backdropCopyRect,
            passTargets, passOriginX, passOriginY, passScales, passValidW, passValidH, passMode,
            out u.In0OriginX, out u.In0OriginY, out u.In0Scale, out u.In0Mode,
            out u.In0ValidWidth, out u.In0ValidHeight, out u.In0InvTexWidth, out u.In0InvTexHeight);
        tex0Group = CreateEffectInputGroup(tex0);

        WGPUTextureView tex1 = ResolveEffectInput(pass.Input1, layerTarget, content, backdropCopy, backdropCopyRect,
            passTargets, passOriginX, passOriginY, passScales, passValidW, passValidH, passMode,
            out u.In1OriginX, out u.In1OriginY, out u.In1Scale, out u.In1Mode,
            out u.In1ValidWidth, out u.In1ValidHeight, out u.In1InvTexWidth, out u.In1InvTexHeight);
        tex1Group = CreateEffectInputGroup(tex1);

        if (pass.ParamCount > 0)
        {
            ReadOnlySpan<System.Numerics.Vector4> p = scene.EffectParameters.Slice(pass.ParamStart, pass.ParamCount);
            int count = Math.Min(p.Length, EffectUniforms.MaxParameters);
            for (int i = 0; i < count; i++)
            {
                int k = i * 4;
                u.Params[k] = p[i].X;
                u.Params[k + 1] = p[i].Y;
                u.Params[k + 2] = p[i].Z;
                u.Params[k + 3] = p[i].W;
            }
        }

        return u;
    }

    private WGPUTextureView ResolveEffectInput(EffectSource source,
        int layerTarget, PixelRect content, int backdropCopy, PixelRect backdropCopyRect,
        ReadOnlySpan<int> passTargets, ReadOnlySpan<int> passOriginX, ReadOnlySpan<int> passOriginY,
        ReadOnlySpan<int> passScales, ReadOnlySpan<int> passValidW, ReadOnlySpan<int> passValidH,
        ReadOnlySpan<float> passMode,
        out float ox, out float oy, out float scale, out float mode,
        out float vw, out float vh, out float invW, out float invH)
    {
        ox = oy = vw = vh = invW = invH = 0;
        scale = 1;
        mode = EffectUniforms.SourceNone;

        if (source.IsBackdrop && backdropCopy >= 0)
        {
            PooledTarget bt = _targets[backdropCopy];
            ox = backdropCopyRect.X;
            oy = backdropCopyRect.Y;
            scale = 1;
            mode = EffectUniforms.SourceClamp;
            vw = backdropCopyRect.Width;
            vh = backdropCopyRect.Height;
            invW = 1f / bt.Width;
            invH = 1f / bt.Height;
            return bt.View;
        }

        if (source.IsContent && layerTarget >= 0 && !content.IsEmpty)
        {
            PooledTarget lt = _targets[layerTarget];
            ox = content.X;
            oy = content.Y;
            scale = 1;
            mode = EffectUniforms.SourceZeroOutside;
            vw = content.Width;
            vh = content.Height;
            invW = 1f / lt.Width;
            invH = 1f / lt.Height;
            return lt.View;
        }

        if (source.TryGetPass(out int pk) && pk < passTargets.Length && passTargets[pk] >= 0)
        {
            PooledTarget pt = _targets[passTargets[pk]];
            ox = passOriginX[pk];
            oy = passOriginY[pk];
            scale = passScales[pk];
            mode = passMode[pk] > 0 ? passMode[pk] : EffectUniforms.SourceClamp;
            vw = passValidW[pk];
            vh = passValidH[pk];
            invW = 1f / pt.Width;
            invH = 1f / pt.Height;
            return pt.View;
        }

        return _transparentView;
    }

    private WGPUBindGroup CreateEffectInputGroup(WGPUTextureView view)
    {
        WGPUBindGroupEntry* entries = stackalloc WGPUBindGroupEntry[2];
        entries[0] = default;
        entries[0].Binding = 0;
        entries[0].TextureView = view;
        entries[1] = default;
        entries[1].Binding = 1;
        entries[1].Sampler = _gpu.LinearSampler.Handle;
        WGPUBindGroup group = CreateGroup(_gpu.EffectInputLayout, entries, 2);
        Track(group);
        return group;
    }

    private void EncodeEffectBlurPass(WGPUCommandEncoder encoder, Target target, PixelRect rect,
        PixelRect region, Rect compositeBounds, int layerTarget, PixelRect content,
        in SceneEffectPass p, int pi,
        Span<int> passTargets, Span<int> passOriginX, Span<int> passOriginY, Span<int> passScales,
        Span<int> passValidW, Span<int> passValidH, Span<float> passMode)
    {
        float sigma = p.Value;
        if (p.Input0.IsBackdrop)
        {
            if (target.Sampled.IsNull)
                return;
            if (sigma <= 0)
            {
                PixelRect extent = IntersectRect(InflateRect(region, (int)MathF.Ceiling(p.OutputMargin) + 1), rect);
                if (extent.IsEmpty)
                    return;
                int copy = AcquireTarget(extent.Width, extent.Height);
                Shaders.BlurUniforms u = new()
                {
                    SourceOffsetX = extent.X - rect.X,
                    SourceOffsetY = extent.Y - rect.Y,
                    SourceScaleX = 1,
                    SourceScaleY = 1,
                    InverseSourceWidth = 1f / target.Width,
                    InverseSourceHeight = 1f / target.Height,
                    TapCount = 1,
                };
                EncodeFullscreen(encoder, _targets[copy].View, _gpu.DownsamplePipeline, ref u, target.Sampled);
                passTargets[pi] = copy;
                passOriginX[pi] = extent.X;
                passOriginY[pi] = extent.Y;
                passScales[pi] = 1;
                passValidW[pi] = extent.Width;
                passValidH[pi] = extent.Height;
                passMode[pi] = EffectUniforms.SourceClamp;
                return;
            }

            int blurred = EncodeBlurredRegion(encoder, target.Sampled, rect, target.Width, target.Height, region, sigma, p.OutputMargin,
                out int ox, out int oy, out int factor, out int vw, out int vh);
            passTargets[pi] = blurred;
            passOriginX[pi] = ox;
            passOriginY[pi] = oy;
            passScales[pi] = factor;
            passValidW[pi] = vw;
            passValidH[pi] = vh;
            passMode[pi] = EffectUniforms.SourceClamp;
            return;
        }

        if (p.Input0.IsContent)
        {
            if (layerTarget < 0 || content.IsEmpty)
                return;
            if (sigma <= 0)
            {
                passTargets[pi] = layerTarget;
                passOriginX[pi] = content.X;
                passOriginY[pi] = content.Y;
                passScales[pi] = 1;
                passValidW[pi] = content.Width;
                passValidH[pi] = content.Height;
                passMode[pi] = EffectUniforms.SourceZeroOutside;
                return;
            }

            int guarded = AcquireTarget(content.Width + 2, content.Height + 2);
            PooledTarget gt = _targets[guarded];
            PooledTarget lt = _targets[layerTarget];
            Shaders.BlurUniforms guardCopy = new()
            {
                SourceOffsetX = -1,
                SourceOffsetY = -1,
                SourceScaleX = 1,
                SourceScaleY = 1,
                InverseSourceWidth = 1f / lt.Width,
                InverseSourceHeight = 1f / lt.Height,
                TapCount = 1,
            };
            uint guardOffset = Push(ref _blurUniforms, BlurSlot, guardCopy);
            WGPUBindGroup guardGroup = BlurGroup(_blurUniforms.Buffer, lt.View);
            WGPURenderPassEncoder gp = BeginPass(encoder, gt.View, WGPULoadOp.Clear, default);
            wgpuRenderPassEncoderSetScissorRect(gp, 1, 1, (uint)content.Width, (uint)content.Height);
            wgpuRenderPassEncoderSetPipeline(gp, _gpu.DownsamplePipeline);
            wgpuRenderPassEncoderSetBindGroup(gp, 0, guardGroup, 1, &guardOffset);
            wgpuRenderPassEncoderDraw(gp, 4, 1, 0, 0);
            EndPass(gp);

            PixelRect contentArea = InflateRect(CoverRect(compositeBounds), 1);
            var guardedRect = new PixelRect(content.X - 1, content.Y - 1, content.Width + 2, content.Height + 2);
            int blurred = EncodeBlurredRegion(encoder, gt.View, guardedRect, gt.Width, gt.Height, contentArea,
                sigma, p.OutputMargin, out int ox, out int oy, out int factor, out int vw, out int vh);
            passTargets[pi] = blurred;
            passOriginX[pi] = ox;
            passOriginY[pi] = oy;
            passScales[pi] = factor;
            passValidW[pi] = vw;
            passValidH[pi] = vh;
            passMode[pi] = EffectUniforms.SourceZeroOutside;
            return;
        }

        if (p.Input0.TryGetPass(out int prev) && prev < pi && passTargets[prev] >= 0)
        {
            if (sigma <= 0)
            {
                passTargets[pi] = passTargets[prev];
                passOriginX[pi] = passOriginX[prev];
                passOriginY[pi] = passOriginY[prev];
                passScales[pi] = passScales[prev];
                passValidW[pi] = passValidW[prev];
                passValidH[pi] = passValidH[prev];
                passMode[pi] = passMode[prev];
                return;
            }

            int prevScale = passScales[prev];
            float scaledSigma = sigma / prevScale;
            int stepFactor = scaledSigma <= 8 ? 1 : scaledSigma <= 16 ? 2 : scaledSigma <= 32 ? 4 : 8;
            float reduced = stepFactor == 1 ? scaledSigma : MathF.Sqrt(MathF.Max(scaledSigma * scaledSigma - stepFactor * stepFactor * 0.25f, 0.25f)) / stepFactor;
            int totalScale = prevScale * stepFactor;
            PixelRect outExtent = InflateRect(region, (int)MathF.Ceiling(p.OutputMargin) + totalScale);
            int outW = Math.Max(1, (outExtent.Width + totalScale - 1) / totalScale);
            int outH = Math.Max(1, (outExtent.Height + totalScale - 1) / totalScale);
            int vPad = (int)MathF.Ceiling(3 * reduced) + 1;

            PooledTarget prevTarget = _targets[passTargets[prev]];
            WGPUTextureView input = prevTarget.View;
            float invW = 1f / prevTarget.Width;
            float invH = 1f / prevTarget.Height;
            float oxIn = (outExtent.X - passOriginX[prev]) / (float)prevScale;
            float oyIn = (outExtent.Y - passOriginY[prev]) / (float)prevScale - vPad * stepFactor;

            Shaders.BlurUniforms pass = default;
            if (stepFactor > 1)
            {
                int downH = outH + 2 * vPad;
                int down = AcquireTarget(outW, downH);
                pass.SourceOffsetX = oxIn;
                pass.SourceOffsetY = oyIn;
                pass.SourceScaleX = pass.SourceScaleY = stepFactor;
                pass.InverseSourceWidth = invW;
                pass.InverseSourceHeight = invH;
                pass.TapCount = (uint)(stepFactor / 2);
                EncodeFullscreen(encoder, _targets[down].View, _gpu.DownsamplePipeline, ref pass, input);
                input = _targets[down].View;
                invW = 1f / _targets[down].Width;
                invH = 1f / _targets[down].Height;
                oxIn = oyIn = 0;
            }

            int horizH = outH + 2 * vPad;
            uint taps = Shaders.BlurTaps(reduced, ref pass);
            int horizontal = AcquireTarget(outW, horizH);
            pass.SourceOffsetX = oxIn;
            pass.SourceOffsetY = oyIn;
            pass.SourceScaleX = pass.SourceScaleY = 1;
            pass.InverseSourceWidth = invW;
            pass.InverseSourceHeight = invH;
            pass.DirectionX = 1;
            pass.DirectionY = 0;
            pass.TapCount = taps;
            EncodeFullscreen(encoder, _targets[horizontal].View, _gpu.BlurPipeline, ref pass, input);

            int vertical = AcquireTarget(outW, outH);
            pass.SourceOffsetX = 0;
            pass.SourceOffsetY = vPad;
            pass.InverseSourceWidth = 1f / _targets[horizontal].Width;
            pass.InverseSourceHeight = 1f / _targets[horizontal].Height;
            pass.DirectionX = 0;
            pass.DirectionY = 1;
            EncodeFullscreen(encoder, _targets[vertical].View, _gpu.BlurPipeline, ref pass, _targets[horizontal].View);

            passTargets[pi] = vertical;
            passOriginX[pi] = outExtent.X;
            passOriginY[pi] = outExtent.Y;
            passScales[pi] = totalScale;
            passValidW[pi] = outW;
            passValidH[pi] = outH;
            passMode[pi] = passMode[prev];
        }
    }

    private int EncodeBackdrop(WGPUCommandEncoder encoder, Target source, PixelRect sourceRect, in LayerComposite composite, Rect clipBounds,
        float sigma, ref Shaders.CompositeUniforms values)
    {
        if (!LayerPlan.Backdrop(composite, clipBounds, sourceRect, sigma, out PixelRect extent, out int factor, out float reduced))
            return -1;
        int blurred = EncodeBlurredExtent(encoder, source.Sampled, sourceRect, source.Width, source.Height, extent, factor, reduced);
        values.BackdropX = extent.X;
        values.BackdropY = extent.Y;
        values.BackdropScale = factor;
        values.BackdropWidth = _targets[blurred].Width;
        values.BackdropHeight = _targets[blurred].Height;
        return blurred;
    }

    private int EncodeBlurredRegion(WGPUCommandEncoder encoder, WGPUTextureView source, PixelRect sourceRect, int sourceWidth, int sourceHeight,
        PixelRect region, float sigma, float extraMargin,
        out int originX, out int originY, out int factor, out int validWidth, out int validHeight)
    {
        factor = sigma <= 8 ? 1 : sigma <= 16 ? 2 : sigma <= 32 ? 4 : 8;
        float reduced = factor == 1 ? sigma : MathF.Sqrt(MathF.Max(sigma * sigma - factor * factor * 0.25f, 0.25f)) / factor;
        int margin = Math.Max((int)MathF.Ceiling(3 * sigma) + factor, (int)MathF.Ceiling(extraMargin) + factor);
        PixelRect extent = InflateRect(region, margin);
        int blurred = EncodeBlurredExtent(encoder, source, sourceRect, sourceWidth, sourceHeight, extent, factor, reduced);
        originX = extent.X;
        originY = extent.Y;
        validWidth = Math.Max(1, (extent.Width + factor - 1) / factor);
        validHeight = Math.Max(1, (extent.Height + factor - 1) / factor);
        return blurred;
    }

    private int EncodeBlurredExtent(WGPUCommandEncoder encoder, WGPUTextureView source, PixelRect sourceRect, int sourceWidth, int sourceHeight,
        PixelRect extent, int factor, float reduced)
    {
        int width = Math.Max(1, (extent.Width + factor - 1) / factor);
        int height = Math.Max(1, (extent.Height + factor - 1) / factor);

        Shaders.BlurUniforms pass = default;
        WGPUTextureView input = source;
        float offsetX = extent.X - sourceRect.X;
        float offsetY = extent.Y - sourceRect.Y;
        float inverseWidth = 1f / sourceWidth;
        float inverseHeight = 1f / sourceHeight;
        if (factor > 1)
        {
            int down = AcquireTarget(width, height);
            pass.SourceOffsetX = offsetX;
            pass.SourceOffsetY = offsetY;
            pass.SourceScaleX = pass.SourceScaleY = factor;
            pass.InverseSourceWidth = inverseWidth;
            pass.InverseSourceHeight = inverseHeight;
            pass.TapCount = (uint)(factor / 2);
            EncodeFullscreen(encoder, _targets[down].View, _gpu.DownsamplePipeline, ref pass, input);
            input = _targets[down].View;
            offsetX = offsetY = 0;
            inverseWidth = 1f / _targets[down].Width;
            inverseHeight = 1f / _targets[down].Height;
        }

        uint taps = Shaders.BlurTaps(reduced, ref pass);
        int horizontal = AcquireTarget(width, height);
        pass.SourceOffsetX = offsetX;
        pass.SourceOffsetY = offsetY;
        pass.SourceScaleX = pass.SourceScaleY = 1;
        pass.InverseSourceWidth = inverseWidth;
        pass.InverseSourceHeight = inverseHeight;
        pass.DirectionX = 1;
        pass.DirectionY = 0;
        pass.TapCount = taps;
        EncodeFullscreen(encoder, _targets[horizontal].View, _gpu.BlurPipeline, ref pass, input);

        int vertical = AcquireTarget(width, height);
        pass.SourceOffsetX = pass.SourceOffsetY = 0;
        pass.InverseSourceWidth = 1f / _targets[horizontal].Width;
        pass.InverseSourceHeight = 1f / _targets[horizontal].Height;
        pass.DirectionX = 0;
        pass.DirectionY = 1;
        EncodeFullscreen(encoder, _targets[vertical].View, _gpu.BlurPipeline, ref pass, _targets[horizontal].View);
        return vertical;
    }

    private static PixelRect CoverRect(Rect rect)
    {
        if (rect.IsEmpty)
            return default;
        float left = MathF.Max(MathF.Floor(rect.X), -1e7f);
        float top = MathF.Max(MathF.Floor(rect.Y), -1e7f);
        float right = MathF.Min(MathF.Ceiling(rect.Right), 1e7f);
        float bottom = MathF.Min(MathF.Ceiling(rect.Bottom), 1e7f);
        return new PixelRect((int)left, (int)top, (int)(right - left), (int)(bottom - top));
    }

    private static PixelRect IntersectRect(PixelRect a, PixelRect b)
    {
        int left = Math.Max(a.X, b.X);
        int top = Math.Max(a.Y, b.Y);
        int right = Math.Min(a.X + a.Width, b.X + b.Width);
        int bottom = Math.Min(a.Y + a.Height, b.Y + b.Height);
        return right > left && bottom > top ? new PixelRect(left, top, right - left, bottom - top) : default;
    }

    private static PixelRect InflateRect(PixelRect rect, int amount) =>
        new(rect.X - amount, rect.Y - amount, rect.Width + 2 * amount, rect.Height + 2 * amount);

    /// <summary>Draws one triangle strip over the whole of a target, without blending.</summary>
    private void EncodeFullscreen(WGPUCommandEncoder encoder, WGPUTextureView target, WGPURenderPipeline pipeline, ref Shaders.BlurUniforms uniforms, WGPUTextureView source)
    {
        uint offset = Push(ref _blurUniforms, BlurSlot, uniforms);
        WGPUBindGroup group = BlurGroup(_blurUniforms.Buffer, source);
        WGPURenderPassEncoder pass = BeginPass(encoder, target, WGPULoadOp.Clear, default);
        wgpuRenderPassEncoderSetPipeline(pass, pipeline);
        wgpuRenderPassEncoderSetBindGroup(pass, 0, group, 1, &offset);
        wgpuRenderPassEncoderDraw(pass, 4, 1, 0, 0);
        EndPass(pass);
    }

    private WGPUBindGroup BlurGroup(WGPUBuffer uniforms, WGPUTextureView source)
    {
        WGPUBindGroupEntry* entries = stackalloc WGPUBindGroupEntry[3];
        for (int i = 0; i < 3; i++)
            entries[i] = default;
        entries[0].Binding = 0;
        entries[0].Buffer = uniforms;
        entries[0].Size = (ulong)sizeof(Shaders.BlurUniforms);
        entries[1].Binding = 1;
        entries[1].TextureView = source;
        entries[2].Binding = 2;
        entries[2].Sampler = _gpu.LinearSampler.Handle;
        WGPUBindGroup group = CreateGroup(_gpu.BlurLayout, entries, 3);
        Track(group);
        return group;
    }

    /// <summary>Keeps a bind group made for this frame, to release after submission.</summary>
    private void Track(WGPUBindGroup group)
    {
        if (_transientCount == _transient.Length)
            Array.Resize(ref _transient, _transient.Length * 2);
        _transient[_transientCount++] = group;
    }

    /// <summary>Keeps a texture view made for this submission, to release after it.</summary>
    private void Track(WGPUTextureView view)
    {
        if (_transientViewCount == _transientViews.Length)
            Array.Resize(ref _transientViews, _transientViews.Length * 2);
        _transientViews[_transientViewCount++] = view;
    }

    private void ReleaseTransient()
    {
        for (int i = 0; i < _transientCount; i++)
            wgpuBindGroupRelease(_transient[i]);
        for (int i = 0; i < _transientViewCount; i++)
            wgpuTextureViewRelease(_transientViews[i]);
        _transientCount = 0;
        _transientViewCount = 0;
    }

    /// <summary>A pooled offscreen target of at least the given size, not yet used in this frame.</summary>
    private int AcquireTarget(int width, int height)
    {
        width = Math.Min(MaxTextureSize, (width + TargetGranularity - 1) / TargetGranularity * TargetGranularity);
        height = Math.Min(MaxTextureSize, (height + TargetGranularity - 1) / TargetGranularity * TargetGranularity);
        for (int i = 0; i < _targetCount; i++)
        {
            ref PooledTarget candidate = ref _targets[i];
            if (!candidate.InUse && candidate.Width == width && candidate.Height == height)
            {
                candidate.InUse = true;
                candidate.LastUsed = _frameNumber;
                return i;
            }
        }

        WGPUTextureDescriptor descriptor = default;
        descriptor.Usage = WGPUTextureUsage.RenderAttachment | WGPUTextureUsage.TextureBinding;
        descriptor.Dimension = WGPUTextureDimension.D2;
        descriptor.Size = new WGPUExtent3D { Width = (uint)width, Height = (uint)height, DepthOrArrayLayers = 1 };
        descriptor.Format = _gpu.Format;
        descriptor.MipLevelCount = 1;
        descriptor.SampleCount = 1;
        WGPUTexture texture = wgpuDeviceCreateTexture(_gpu.Device, &descriptor);
        if (_targetCount == _targets.Length)
            Array.Resize(ref _targets, _targets.Length * 2);
        _targets[_targetCount] = new PooledTarget
        {
            Texture = texture,
            View = wgpuTextureCreateView(texture, null),
            Width = width,
            Height = height,
            LastUsed = _frameNumber,
            InUse = true,
        };
        return _targetCount++;
    }

    /// <summary>
    /// Makes every pooled target available to the next frame and releases those unused for a while. The queue
    /// orders a later frame's writes after an earlier one's reads, so reuse never races with the GPU.
    /// </summary>
    private void ReleaseTargets()
    {
        int kept = 0;
        for (int i = 0; i < _targetCount; i++)
        {
            PooledTarget target = _targets[i];
            if (_frameNumber - target.LastUsed > TargetIdleFrames)
            {
                ReleaseTarget(ref target);
                continue;
            }
            target.InUse = false;
            _targets[kept++] = target;
        }
        for (int i = kept; i < _targetCount; i++)
            _targets[i] = default;
        _targetCount = kept;
    }

    /// <summary>
    /// Copies <paramref name="ranges"/> of one of the scene's arrays into its buffer, or all of it after replacing the
    /// buffer if it is too small. Returns whether it was replaced.
    /// </summary>
    private bool Upload(ref InstanceBuffer buffer, ReadOnlySpan<byte> bytes, int count, int stride, SceneRanges ranges, long version)
    {
        bool grown = false;
        if (buffer.Capacity < count)
        {
            ReleaseBuffer(ref buffer.Buffer);
            buffer = CreateInstanceBuffer(count, stride);
            ranges = SceneRanges.All(count);
            grown = true;
        }
        if (count > 0)
        {
            fixed (byte* data = bytes)
            {
                foreach ((int start, int length) in ranges)
                    wgpuQueueWriteBuffer(_gpu.Queue, buffer.Buffer, (ulong)start * (ulong)stride, data + (nint)start * stride, (nuint)length * (nuint)stride);
            }
            buffer.Version = version;
        }
        return grown;
    }

    private void Submit(WGPUCommandEncoder encoder)
    {
        WGPUCommandBuffer commands = wgpuCommandEncoderFinish(encoder, null);
        wgpuQueueSubmit(_gpu.Queue, 1, &commands);
        wgpuCommandBufferRelease(commands);
        wgpuCommandEncoderRelease(encoder);
        ReleaseTransient();
    }
}
