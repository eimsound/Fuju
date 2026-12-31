using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Fuju.Graphics;
using Fuju.Typography;

namespace Fuju.Testing;

/// <summary>
/// A renderer that draws on the CPU: the reference port of the Metal renderer's shaders
/// (<c>shaders/metal/Fuju.metal</c>) and pass structure, for tests that must run anywhere, without a GPU.
/// </summary>
/// <remarks>
/// <para>
/// Every primitive kind of a <see cref="Scene"/> is drawn: quads, monochrome sprites, shadows, underlines,
/// colour sprites, rounded clips and layers (group opacity, rounded composites, backdrop blur). The
/// renderer emulates the GPU pipeline: each primitive covers the pixels whose centre lies inside its
/// (clip-clamped) quad, the fragment function is evaluated at the pixel centre with the shader's float
/// arithmetic, blending is <c>One, OneMinusSourceAlpha</c>, and each draw is stored into an 8-bit target
/// rounded to nearest, as a <c>BGRA8Unorm</c> target stores it. Layers and blurs go through intermediate
/// targets sized as the Metal renderer sizes them (in steps of 64 pixels), so that even the clamp-to-edge
/// reads at their borders agree.
/// </para>
/// <para>
/// Textures have no mipmaps (<see cref="IRenderer.SupportsMipmaps"/> is false), so images drawn much smaller than
/// their size are sampled bilinearly from the full-size level only; a GPU renderer with mipmaps samples
/// them differently.
/// </para>
/// <para>
/// <see cref="Render(Scene, Color)"/> draws into a surface sized by <see cref="Resize"/> and keeps it, for
/// <see cref="CaptureFrame"/>. <see cref="Render(Scene, Color, FrameDamage)"/> draws a window's frame as a GPU renderer
/// does: into one of <see cref="BufferCount"/> buffers in turn, as a swap chain whose buffers keep their contents, only
/// where the frame differs from what that buffer holds. Targets and textures are reused, so a frame of a steady scene at
/// an unchanged size allocates nothing. All members must be called on one thread at a time.
/// </para>
/// </remarks>
public sealed partial class SoftwareRenderer : IRenderer
{
    /// <summary>Intermediate targets are sized up to a multiple of this, as the Metal renderer does.</summary>
    private const int TargetGranularity = 64;

    /// <summary>The most taps of one blur pass; <c>max_blur_taps</c> in the shaders.</summary>
    private const int MaxBlurTaps = 32;

    private TextureEntry[] _textures = new TextureEntry[16];
    private int _textureSlots = 1; // Entry zero is never used: TextureId zero is invalid.
    private int _liveTextures;
    private int[] _freeTextureIds = new int[16];
    private int _freeTextureIdCount;

    private Target[] _buffers = [new Target()];
    private long[] _bufferFrames = new long[1];
    private int _current; // The buffer last drawn: the surface.
    private long _lastPresented;
    private readonly Target _offscreen = new();
    private bool _hasFrame;
    private bool _disposed;

    private Target[] _pool = new Target[8];
    private int _poolCount;
    private PxRect[] _layerRects = new PxRect[4];
    private int[] _layerTargets = new int[4];
    private readonly float[] _taps = new float[MaxBlurTaps * 2];

    /// <summary>Creates a renderer.</summary>
    /// <param name="maxTextureSize">The largest texture dimension to report and accept.</param>
    public SoftwareRenderer(int maxTextureSize = 8192)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxTextureSize, 1);
        MaxTextureSize = maxTextureSize;
    }

    /// <inheritdoc />
    public int MaxTextureSize { get; }

    /// <summary>The surface size last passed to <see cref="Resize"/>, in device pixels.</summary>
    public PixelSize Size { get; private set; }

    /// <summary>The number of scenes drawn by either overload of <see cref="Render(Scene, Color)"/>, partly or wholly.</summary>
    public int RenderCount { get; private set; }

    /// <summary>The number of scenes drawn only where they differ from what the buffer drawn into held.</summary>
    public int PartialRenderCount { get; private set; }

    /// <summary>
    /// How many buffers frames are drawn into, in turn, by <see cref="Render(Scene, Color, FrameDamage)"/>, as a swap chain
    /// whose buffers keep their contents: one (the default) keeps the last frame; with more, each frame is drawn over the
    /// one that buffer held, frames ago. Setting it forgets every buffer.
    /// </summary>
    public int BufferCount
    {
        get => _buffers.Length;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 4);
            _buffers = new Target[value];
            for (int i = 0; i < value; i++)
                _buffers[i] = new Target();
            _bufferFrames = new long[value];
            _current = 0;
            _lastPresented = 0;
            _hasFrame = false;
        }
    }

    /// <summary>The number of scenes drawn by <see cref="RenderToPixels"/>.</summary>
    public int OffscreenRenderCount { get; private set; }

    /// <summary>The number of textures that exist: created and not yet destroyed.</summary>
    public int TextureCount => _liveTextures;

    /// <summary>The number of calls of <see cref="Resize"/> that changed the size.</summary>
    public int ResizeCount { get; private set; }

    /// <summary>Whether <see cref="Render(Scene, Color)"/> has drawn a frame that <see cref="CaptureFrame"/> can return.</summary>
    public bool HasFrame => _hasFrame;

    /// <inheritdoc />
    public void Resize(PixelSize size)
    {
        ThrowIfDisposed();
        if (size.Width < 0 || size.Height < 0)
            throw new ArgumentOutOfRangeException(nameof(size));
        if (size == Size)
            return;
        Size = size;
        ResizeCount++;
        _hasFrame = false;
        Array.Clear(_bufferFrames);
        _lastPresented = 0;
    }

    /// <inheritdoc />
    /// <remarks>Draws into the surface, which <see cref="CaptureFrame"/> copies out. Does nothing while the surface has no area.</remarks>
    public void Render(Scene scene, Color clear)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ThrowIfDisposed();
        if (Size.Width <= 0 || Size.Height <= 0)
            return;
        Target surface = _buffers[_current];
        surface.Ensure(Size.Width, Size.Height);
        DrawScene(surface, Size, scene, clear, default);
        _bufferFrames[_current] = 0; // A frame without a number: no later frame is drawn over it.
        _lastPresented = 0;
        _hasFrame = true;
        RenderCount++;
    }

    /// <inheritdoc />
    /// <remarks>
    /// Draws into the next of <see cref="BufferCount"/> buffers: in each rectangle that changed since the frame that buffer
    /// holds (cleared, then every primitive confined to it), or everything when that frame is not known. An unchanged frame
    /// draws nothing.
    /// </remarks>
    public void Render(Scene scene, Color clear, FrameDamage damage)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ThrowIfDisposed();
        if (Size.Width <= 0 || Size.Height <= 0)
            return;
        if (damage.Frame != 0 && damage.Frame == _lastPresented)
            return; // The surface shows this frame already.

        int next = (_current + 1) % _buffers.Length;
        Target target = _buffers[next];
        target.Ensure(Size.Width, Size.Height);
        long held = _bufferFrames[next];
        if (held > 0 && damage.TryGetSince(held, out ReadOnlySpan<PixelRect> rects))
        {
            if (!rects.IsEmpty)
                DrawScene(target, Size, scene, clear, rects);
            PartialRenderCount++;
        }
        else
        {
            DrawScene(target, Size, scene, clear, default);
        }

        _bufferFrames[next] = damage.Frame;
        _current = next;
        _lastPresented = damage.Frame;
        _hasFrame = true;
        RenderCount++;
    }

    /// <inheritdoc />
    public void RenderToPixels(Scene scene, PixelSize size, Color clear, Span<byte> rgba)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ThrowIfDisposed();
        if (size.Width <= 0 || size.Height <= 0 || size.Width > MaxTextureSize || size.Height > MaxTextureSize)
            throw new ArgumentOutOfRangeException(nameof(size));
        int byteCount = size.Width * size.Height * 4;
        if (rgba.Length < byteCount)
            throw new ArgumentException("The pixel buffer is smaller than width * height * 4 bytes.", nameof(rgba));

        _offscreen.Ensure(size.Width, size.Height);
        DrawScene(_offscreen, size, scene, clear, default);
        _offscreen.Pixels.AsSpan(0, byteCount).CopyTo(rgba);
        OffscreenRenderCount++;
    }

    /// <summary>A copy of the surface as the last render left it: premultiplied RGBA.</summary>
    /// <exception cref="InvalidOperationException">Nothing has been rendered at the current size.</exception>
    public Image CaptureFrame()
    {
        ThrowIfDisposed();
        if (!_hasFrame)
            throw new InvalidOperationException("Nothing has been rendered at the current surface size.");
        var bytes = new byte[Size.Width * Size.Height * 4];
        _buffers[_current].Pixels.AsSpan(0, bytes.Length).CopyTo(bytes);
        return new Image(Size.Width, Size.Height, bytes);
    }

    /// <summary>Copies the surface as the last render left it into a buffer, without allocating.</summary>
    /// <param name="rgba">Receives <c>Size.Width * Size.Height * 4</c> bytes, premultiplied.</param>
    public void CopyFrame(Span<byte> rgba)
    {
        ThrowIfDisposed();
        if (!_hasFrame)
            throw new InvalidOperationException("Nothing has been rendered at the current surface size.");
        int count = Size.Width * Size.Height * 4;
        if (rgba.Length < count)
            throw new ArgumentException("The buffer is smaller than width * height * 4 bytes.", nameof(rgba));
        _buffers[_current].Pixels.AsSpan(0, count).CopyTo(rgba);
    }

    /// <inheritdoc />
    public TextureId CreateTexture(PixelSize size, TextureFormat format)
    {
        ThrowIfDisposed();
        if (size.Width <= 0 || size.Height <= 0 || size.Width > MaxTextureSize || size.Height > MaxTextureSize)
            throw new ArgumentOutOfRangeException(nameof(size), "Texture dimensions must be between 1 and MaxTextureSize.");
        int bytesPerTexel = format switch
        {
            TextureFormat.Alpha8 => 1,
            TextureFormat.Rgba8 or TextureFormat.Rgba8Premultiplied => 4,
            _ => throw new ArgumentOutOfRangeException(nameof(format)),
        };

        int id;
        if (_freeTextureIdCount > 0)
        {
            id = _freeTextureIds[--_freeTextureIdCount];
        }
        else
        {
            if (_textureSlots == _textures.Length)
                Array.Resize(ref _textures, _textures.Length * 2);
            id = _textureSlots++;
        }

        _textures[id] = new TextureEntry
        {
            Data = new byte[size.Width * size.Height * bytesPerTexel],
            Width = size.Width,
            Height = size.Height,
            BytesPerTexel = bytesPerTexel,
            Live = true,
        };
        _liveTextures++;
        return new TextureId((uint)id);
    }

    /// <inheritdoc />
    public NativeGraphicsDevice NativeDevice =>
        _disposed ? default : new NativeGraphicsDevice(NativeGraphicsApi.Software, 1, 0);

    /// <inheritdoc />
    public bool SupportsEffect(EffectShader shader) =>
        ReferenceEquals(shader, BlendModes.Shader) || ReferenceEquals(shader, LayerOperators.Shader);

    /// <inheritdoc />
    public bool SupportsExternalTexture(ExternalTextureKind kind) => kind == ExternalTextureKind.SoftwarePixels;

    /// <inheritdoc />
    public TextureId ImportExternalTexture(in ExternalTextureDescriptor descriptor)
    {
        ThrowIfDisposed();
        if (!descriptor.IsValid)
            throw new ArgumentException("External texture descriptor must specify a valid handle and positive dimensions.", nameof(descriptor));
        if (!SupportsExternalTexture(descriptor.Kind))
            throw new NotSupportedException("Unsupported external texture kind for software renderer.");
        if (descriptor.Sync.Kind != ExternalTextureSyncKind.None)
            throw new NotSupportedException("The software renderer cannot synchronise a surface with a keyed mutex or a fence; only Direct3D 11 can.");
        if (descriptor.Width > MaxTextureSize || descriptor.Height > MaxTextureSize)
            throw new ArgumentOutOfRangeException(nameof(descriptor), "Texture dimensions exceed MaxTextureSize.");

        int id;
        if (_freeTextureIdCount > 0)
        {
            id = _freeTextureIds[--_freeTextureIdCount];
        }
        else
        {
            if (_textureSlots == _textures.Length)
                Array.Resize(ref _textures, _textures.Length * 2);
            id = _textureSlots++;
        }

        _textures[id] = new TextureEntry { Data = [], BytesPerTexel = 4, Live = true, IsExternal = true };
        _textures[id].Bind(in descriptor);
        _liveTextures++;
        return new TextureId((uint)id);
    }

    /// <inheritdoc />
    public void ReplaceExternalTexture(TextureId texture, in ExternalTextureDescriptor descriptor)
    {
        ThrowIfDisposed();
        if (!descriptor.IsValid)
            throw new ArgumentException("External texture descriptor must specify a valid handle and positive dimensions.", nameof(descriptor));
        if (!SupportsExternalTexture(descriptor.Kind))
            throw new NotSupportedException("Unsupported external texture kind for software renderer.");
        if (descriptor.Sync.Kind != ExternalTextureSyncKind.None)
            throw new NotSupportedException("The software renderer cannot synchronise a surface with a keyed mutex or a fence; only Direct3D 11 can.");
        if (descriptor.Width > MaxTextureSize || descriptor.Height > MaxTextureSize)
            throw new ArgumentOutOfRangeException(nameof(descriptor), "Texture dimensions exceed MaxTextureSize.");

        ref TextureEntry entry = ref GetTexture(texture);
        if (!entry.IsExternal)
            throw new InvalidOperationException("Only external textures can be replaced via ReplaceExternalTexture.");

        entry.Bind(in descriptor);
    }

    /// <inheritdoc />
    public bool SupportsVideoTextures => true;

    /// <inheritdoc />
    /// <remarks>An RGBA texture, opaque black until a frame is written, which <see cref="UpdateVideoTexture(TextureId, ReadOnlySpan{byte}, int, ReadOnlySpan{byte}, int, VideoColorimetry)"/> converts into as a GPU renderer's pass does.</remarks>
    public TextureId CreateVideoTexture(PixelSize size, VideoPixelFormat format)
    {
        TextureId id = CreateTexture(size, TextureFormat.Rgba8Premultiplied);
        ref TextureEntry entry = ref GetTexture(id);
        entry.IsVideo = true;
        entry.VideoFormat = format;
        for (int i = 3; i < entry.Data.Length; i += 4)
            entry.Data[i] = 255;
        return id;
    }

    /// <inheritdoc />
    /// <remarks>The planes are converted into the texture before this returns; nothing is allocated.</remarks>
    public void UpdateVideoTexture(TextureId texture, ReadOnlySpan<byte> luma, int lumaStride, ReadOnlySpan<byte> chroma, int chromaStride, VideoColorimetry colorimetry)
    {
        ThrowIfDisposed();
        ref TextureEntry entry = ref GetTexture(texture);
        if (!entry.IsVideo || entry.VideoFormat != VideoPixelFormat.Nv12)
            throw new ArgumentException("The texture is not an NV12 video texture.", nameof(texture));
        VideoConversion.Nv12(luma, lumaStride, chroma, chromaStride, entry.Width, entry.Height, colorimetry, entry.Data);
    }

    /// <inheritdoc />
    /// <remarks>The samples are converted into the texture before this returns; nothing is allocated.</remarks>
    public void UpdateVideoTexture(TextureId texture, ReadOnlySpan<byte> packed, int stride, VideoColorimetry colorimetry)
    {
        ThrowIfDisposed();
        ref TextureEntry entry = ref GetTexture(texture);
        if (!entry.IsVideo || entry.VideoFormat != VideoPixelFormat.Yuy2)
            throw new ArgumentException("The texture is not a YUY2 video texture.", nameof(texture));
        VideoConversion.Yuy2(packed, stride, entry.Width, entry.Height, colorimetry, entry.Data);
    }

    /// <inheritdoc />
    public void UpdateTexture(TextureId texture, int x, int y, int width, int height, ReadOnlySpan<byte> pixels)
    {
        ThrowIfDisposed();
        ref TextureEntry entry = ref GetTexture(texture);
        if (entry.IsExternal)
            throw new InvalidOperationException("External textures cannot be updated via UpdateTexture.");
        if (x < 0 || y < 0 || width < 0 || height < 0 || x + width > entry.Width || y + height > entry.Height)
            throw new ArgumentOutOfRangeException(nameof(width), "The rectangle does not lie inside the texture.");
        if (width == 0 || height == 0)
            return;
        int rowBytes = width * entry.BytesPerTexel;
        if (pixels.Length < rowBytes * height)
            throw new ArgumentException("The pixel data is smaller than width * height texels.", nameof(pixels));
        for (int row = 0; row < height; row++)
            pixels.Slice(row * rowBytes, rowBytes).CopyTo(entry.Data.AsSpan(((y + row) * entry.Width + x) * entry.BytesPerTexel, rowBytes));
    }

    /// <inheritdoc />
    public void DestroyTexture(TextureId texture)
    {
        ThrowIfDisposed();
        ref TextureEntry entry = ref GetTexture(texture);
        entry = default;
        _liveTextures--;
        if (_freeTextureIdCount == _freeTextureIds.Length)
            Array.Resize(ref _freeTextureIds, _freeTextureIds.Length * 2);
        _freeTextureIds[_freeTextureIdCount++] = (int)texture.Value;
    }

    /// <summary>Releases the renderer's memory. Further calls throw.</summary>
    public void Dispose()
    {
        _disposed = true;
        _textures = [];
        _pool = [];
        _poolCount = 0;
    }

    // ---- Scene and passes ------------------------------------------------------------------------

    /// <summary>
    /// Draws a scene into a target: all of it, or with <paramref name="damage"/> only those rectangles of layer zero, each
    /// cleared and drawn on its own (a scissor rectangle), the rest of the target kept. Layers are drawn whole.
    /// </summary>
    private void DrawScene(Target target, PixelSize size, Scene scene, Color clear, ReadOnlySpan<PixelRect> damage)
    {
        if (!scene.PathFills.IsEmpty || !scene.LayerMasks.IsEmpty)
            RasterizePaths(scene, size, damage);
        ReadOnlySpan<LayerInfo> layers = scene.Layers;
        var surface = new PxRect(0, 0, size.Width, size.Height);
        Rgba clearColor = Rgba.Premultiply(clear);
        if (layers.Length <= 1)
        {
            DrawLayerZero(target, surface, scene, 0, scene.Batches.Length, clearColor, damage);
            return;
        }

        int count = layers.Length;
        if (_layerRects.Length < count)
        {
            _layerRects = new PxRect[Math.Max(count, _layerRects.Length * 2)];
            _layerTargets = new int[_layerRects.Length];
        }

        ReadOnlySpan<LayerComposite> composites = scene.LayerComposites;
        ReadOnlySpan<ClipRect> clips = scene.Clips;
        _layerRects[0] = surface;
        _layerTargets[0] = -1;
        for (int l = 1; l < count; l++)
        {
            LayerInfo info = layers[l];
            PxRect rect = default;
            if (info.Composite >= 0 && !_layerRects[info.Parent].IsEmpty)
            {
                ref readonly LayerComposite composite = ref composites[info.Composite];
                Rect clipBounds = composite.Clip < (uint)clips.Length ? clips[(int)composite.Clip].Bounds : clips[0].Bounds;
                rect = PxRect.Cover(composite.ContentBounds)
                    .Intersect(PxRect.Cover(composite.Bounds))
                    .Intersect(PxRect.Cover(clipBounds))
                    .Intersect(_layerRects[info.Parent]);
            }

            _layerRects[l] = rect;
            _layerTargets[l] = -1;
        }

        for (int l = count - 1; l >= 1; l--)
        {
            PxRect rect = _layerRects[l];
            if (rect.IsEmpty)
                continue;
            int index = AcquireTarget(rect.Width, rect.Height);
            _layerTargets[l] = index;
            Target texture = _pool[index];
            DrawPass(texture, rect, texture.Width, texture.Height, layers[l].BatchStart, layers[l].BatchCount, default, scene);
        }

        DrawLayerZero(target, surface, scene, layers[0].BatchStart, layers[0].BatchCount, clearColor, damage);
        ReleaseTargets();
    }

    /// <summary>Draws layer zero: over the whole target, or rectangle by rectangle of the damage.</summary>
    private void DrawLayerZero(Target target, PxRect surface, Scene scene, int batchStart, int batchCount, Rgba clear, ReadOnlySpan<PixelRect> damage)
    {
        if (damage.IsEmpty)
        {
            DrawPass(target, surface, surface.Width, surface.Height, batchStart, batchCount, clear, scene);
            return;
        }

        for (int i = 0; i < damage.Length; i++)
        {
            PxRect rect = new PxRect(damage[i].X, damage[i].Y, damage[i].Width, damage[i].Height).Intersect(surface);
            if (rect.IsEmpty)
                continue;
            target.Clear(rect, clear);
            DrawPass(target, surface, surface.Width, surface.Height, batchStart, batchCount, clear, scene, rect);
        }
    }

    /// <summary>
    /// Draws the batches of one layer into a target that covers <paramref name="rect"/> of the window
    /// from its top-left corner and is <paramref name="width"/> by <paramref name="height"/> texels.
    /// </summary>
    private void DrawPass(Target target, PxRect rect, int width, int height, int batchStart, int batchCount, Rgba clear, Scene scene,
        PxRect scissor = default)
    {
        if (scissor.IsEmpty)
        {
            target.Clear(width, height, clear);
            scissor = new PxRect(0, 0, width, height);
        }

        var pass = new Pass(target, rect.X, rect.Y, width, height, rect, scissor, scene.GlyphCorrection);
        ReadOnlySpan<Batch> batches = scene.Batches;
        for (int i = batchStart; i < batchStart + batchCount; i++)
        {
            Batch batch = batches[i];
            if (batch.Count <= 0)
                continue;
            switch (batch.Kind)
            {
                case PrimitiveKind.Quad:
                    CheckRange(batch, scene.Quads.Length);
                    for (int q = batch.Start; q < batch.Start + batch.Count; q++)
                        DrawQuad(pass, scene.Quads[q], scene.Clips);
                    break;

                case PrimitiveKind.MonoSprite:
                {
                    CheckRange(batch, scene.MonoSprites.Length);
                    if (!TryLookUp(batch.Texture, out TextureEntry texture))
                        break;
                    for (int s = batch.Start; s < batch.Start + batch.Count; s++)
                        DrawMonoSprite(pass, scene.MonoSprites[s], scene.Clips, texture);
                    break;
                }

                case PrimitiveKind.Shadow:
                    CheckRange(batch, scene.Shadows.Length);
                    for (int s = batch.Start; s < batch.Start + batch.Count; s++)
                        DrawShadow(pass, scene.Shadows[s], scene.Clips);
                    break;

                case PrimitiveKind.Underline:
                    CheckRange(batch, scene.Underlines.Length);
                    for (int u = batch.Start; u < batch.Start + batch.Count; u++)
                        DrawUnderline(pass, scene.Underlines[u], scene.Clips);
                    break;

                case PrimitiveKind.PolySprite:
                {
                    CheckRange(batch, scene.PolySprites.Length);
                    if (!TryLookUp(batch.Texture, out TextureEntry texture))
                        break;
                    for (int s = batch.Start; s < batch.Start + batch.Count; s++)
                        DrawPolySprite(pass, scene.PolySprites[s], scene.Clips, texture);
                    break;
                }

                case PrimitiveKind.Layer:
                    CheckRange(batch, scene.LayerComposites.Length);
                    DrawComposite(pass, batch.Start, scene);
                    break;

                case PrimitiveKind.Path:
                    CheckRange(batch, scene.PathFills.Length);
                    for (int f = batch.Start; f < batch.Start + batch.Count; f++)
                        DrawPath(pass, scene.PathFills[f], f, scene);
                    break;
            }
        }
    }

    /// <summary>
    /// The target of a pass, where it lies in the window, and the texels it may write (its scissor rectangle, in the
    /// target's texels): all of them, or one rectangle of a frame's damage.
    /// </summary>
    private readonly struct Pass(Target target, float originX, float originY, int width, int height, PxRect rect, PxRect scissor, GlyphCorrection correction)
    {
        public readonly Target Target = target;
        public readonly float OriginX = originX;
        public readonly float OriginY = originY;
        public readonly int Width = width;
        public readonly int Height = height;
        public readonly PxRect Rect = rect;
        public readonly PxRect Scissor = scissor;
        public readonly GlyphCorrection Correction = correction;
    }

    /// <summary>The pixels of a pass whose centre lies inside [lo, hi) after clamping to a clip's bounds.</summary>
    private static bool Cover(in Pass pass, float loX, float loY, float hiX, float hiY, in Rect clip,
        out int x0, out int y0, out int x1, out int y1)
    {
        loX = MathF.Max(loX, clip.X);
        loY = MathF.Max(loY, clip.Y);
        hiX = MathF.Min(hiX, clip.X + clip.Width);
        hiY = MathF.Min(hiY, clip.Y + clip.Height);
        x0 = y0 = x1 = y1 = 0;
        if (hiX <= loX || hiY <= loY)
            return false;
        x0 = (int)MathF.Max(0, MathF.Min(pass.Width, MathF.Ceiling(loX - pass.OriginX - 0.5f)));
        y0 = (int)MathF.Max(0, MathF.Min(pass.Height, MathF.Ceiling(loY - pass.OriginY - 0.5f)));
        x1 = (int)MathF.Max(0, MathF.Min(pass.Width, MathF.Ceiling(hiX - pass.OriginX - 0.5f)));
        y1 = (int)MathF.Max(0, MathF.Min(pass.Height, MathF.Ceiling(hiY - pass.OriginY - 0.5f)));
        PxRect scissor = pass.Scissor;
        x0 = Math.Max(x0, scissor.X);
        y0 = Math.Max(y0, scissor.Y);
        x1 = Math.Min(x1, scissor.X + scissor.Width);
        y1 = Math.Min(y1, scissor.Y + scissor.Height);
        return x1 > x0 && y1 > y0;
    }

    private static uint CheckedClip(uint clip, int clipCount) => clip < (uint)clipCount ? clip : 0u;

    // ---- Transforms: a primitive's geometry mapped to the target through its clip entry's transform. A uniform scale and an
    // offset map every distance by the scale, so a primitive mapped so is shaded exactly as it would be in its own coordinates
    // with its antialiasing widths scaled. The GPU renderers do the same as they load an instance.

    private static Rect Map(in DrawTransform t, in Rect r) => new(t.Scale * r.X + t.OffsetX, t.Scale * r.Y + t.OffsetY, t.Scale * r.Width, t.Scale * r.Height);

    private static Edges Scaled(in Edges e, float s) => new(e.Left * s, e.Top * s, e.Right * s, e.Bottom * s);

    /// <summary>Whether a transform moves a sprite by whole pixels only, so that it still samples texel for texel.</summary>
    private static bool KeepsTexels(in DrawTransform t) => t.Scale == 1 && MathF.Floor(t.OffsetX) == t.OffsetX && MathF.Floor(t.OffsetY) == t.OffsetY;

    private static Quad Mapped(in Quad q, in DrawTransform t)
    {
        if (t.IsIdentity)
            return q;
        Quad m = q;
        m.Bounds = Map(t, q.Bounds);
        m.CornerRadii = q.CornerRadii.Scale(t.Scale);
        m.BorderWidths = Scaled(q.BorderWidths, t.Scale);
        return m;
    }

    private static ShadowPrimitive Mapped(in ShadowPrimitive s, in DrawTransform t)
    {
        if (t.IsIdentity)
            return s;
        ShadowPrimitive m = s;
        m.Bounds = Map(t, s.Bounds);
        m.CornerRadii = s.CornerRadii.Scale(t.Scale);
        m.ShapeBounds = Map(t, s.ShapeBounds);
        m.ShapeRadii = s.ShapeRadii.Scale(t.Scale);
        m.Sigma = s.Sigma * t.Scale;
        return m;
    }

    private static Underline Mapped(in Underline u, in DrawTransform t)
    {
        if (t.IsIdentity)
            return u;
        Underline m = u;
        m.Bounds = Map(t, u.Bounds);
        m.Thickness = u.Thickness * t.Scale;
        m.Amplitude = u.Amplitude * t.Scale;
        m.Wavelength = u.Wavelength * t.Scale;
        return m;
    }

    private static void DrawQuad(in Pass pass, in Quad source, ReadOnlySpan<ClipRect> clips)
    {
        uint clipIndex = CheckedClip(source.Clip, clips.Length);
        ref readonly ClipRect clip = ref clips[(int)clipIndex];
        if (!clip.Transform.IsScaleTranslate)
        {
            DrawQuadTransformed(pass, source, clips, clipIndex);
            return;
        }

        Quad quad = Mapped(source, clip.Transform);

        float loX = quad.Bounds.X, loY = quad.Bounds.Y;
        float hiX = quad.Bounds.X + quad.Bounds.Width, hiY = quad.Bounds.Y + quad.Bounds.Height;
        bool shaped = Shading.HasRadii(quad.CornerRadii) || quad.BorderWidths.Left != 0 || quad.BorderWidths.Top != 0
            || quad.BorderWidths.Right != 0 || quad.BorderWidths.Bottom != 0;
        bool aligned = Shading.IsAligned(quad.Bounds);
        bool roundedClip = clip.NeedsShape;
        if (shaped || !aligned)
        {
            loX -= 1;
            loY -= 1;
            hiX += 1;
            hiY += 1;
        }

        if (!Cover(pass, loX, loY, hiX, hiY, clip.Bounds, out int x0, out int y0, out int x1, out int y1))
            return;
        bool rounded = roundedClip && clipIndex != 0;
        bool simple = !shaped && aligned && !rounded;
        Rgba fill = Rgba.Premultiply(quad.Background);
        for (int y = y0; y < y1; y++)
        {
            float py = pass.OriginY + y + 0.5f;
            for (int x = x0; x < x1; x++)
            {
                if (simple)
                {
                    pass.Target.Blend(x, y, fill);
                    continue;
                }

                float px = pass.OriginX + x + 0.5f;
                Rgba color = Shading.ShadeQuad(px, py, quad);
                if (rounded)
                    color *= Shading.ClipChainCoverage(px, py, clips, clipIndex);
                pass.Target.Blend(x, y, color);
            }
        }
    }

    private static void DrawMonoSprite(in Pass pass, in MonoSprite sprite, ReadOnlySpan<ClipRect> clips, in TextureEntry texture)
    {
        uint clipIndex = CheckedClip(sprite.Clip, clips.Length);
        ref readonly ClipRect clip = ref clips[(int)clipIndex];
        if (!clip.Transform.IsScaleTranslate)
        {
            DrawMonoSpriteTransformed(pass, sprite, clips, clipIndex, texture);
            return;
        }

        Rect b = Map(clip.Transform, sprite.Bounds);
        if (!Cover(pass, b.X, b.Y, b.X + b.Width, b.Y + b.Height, clip.Bounds, out int x0, out int y0, out int x1, out int y1))
            return;
        bool rounded = clipIndex != 0 && clip.NeedsShape;
        bool filtered = !KeepsTexels(clip.Transform); // Moved by a fraction or scaled: the mask is filtered, as an image is.
        float scaleX = sprite.Source.Width / b.Width, scaleY = sprite.Source.Height / b.Height;
        float firstX = sprite.Source.X, firstY = sprite.Source.Y;
        float lastX = sprite.Source.X + sprite.Source.Width - 1, lastY = sprite.Source.Y + sprite.Source.Height - 1;
        float loX = sprite.Source.X + 0.5f, loY = sprite.Source.Y + 0.5f;
        float hiX = MathF.Max(loX, sprite.Source.X + sprite.Source.Width - 0.5f);
        float hiY = MathF.Max(loY, sprite.Source.Y + sprite.Source.Height - 0.5f);
        for (int y = y0; y < y1; y++)
        {
            float py = pass.OriginY + y + 0.5f;
            float ty = sprite.Source.Y + (py - b.Y) * scaleY;
            int texelY = (int)Math.Clamp(MathF.Floor(ty), firstY, lastY);
            for (int x = x0; x < x1; x++)
            {
                float px = pass.OriginX + x + 0.5f;
                float tx = sprite.Source.X + (px - b.X) * scaleX;
                int texelX = (int)Math.Clamp(MathF.Floor(tx), firstX, lastX);
                float coverage = filtered ? texture.Sample1(Math.Clamp(tx, loX, hiX), Math.Clamp(ty, loY, hiY)) : texture.Read1(texelX, texelY);
                float alpha = sprite.Color.A * pass.Correction.Apply(coverage, sprite.Color);
                if (rounded)
                    alpha *= Shading.ClipChainCoverage(px, py, clips, clipIndex);
                pass.Target.Blend(x, y, new Rgba(sprite.Color.R * alpha, sprite.Color.G * alpha, sprite.Color.B * alpha, alpha));
            }
        }
    }

    // ---- Paths: the coverage pass of the GPU renderers, sample by sample, laid out by the same PathCoverageLayout. Each
    // draw's points, already in texels of the coverage texture, are snapped to 1/256 of a texel as a rasteriser snaps them,
    // and each of the four standard sample positions of 4x multisampling is inside a triangle by its edge functions in those
    // fixed-point units, with the top-left rule for a sample on an edge. A triangle adds +1 or -1 to the samples it holds by
    // its orientation, as the stencil's increment and decrement by facing do (an even-odd fill only needs the parity). Each
    // piece then blends its alpha over the coverage of the samples it fills, stored in 8 bits as the multisampled target
    // stores it, and the resolve averages the four and stores the mean in 8 bits. A path is then drawn like a monochrome
    // sprite over every pixel its bounds touch, fetching the coverage texel of its layer at the pixel plus its offset.
    //
    // Colour paths take two more passes, as the GPU renderers draw them: the blur pass blurs each shadow's silhouette along
    // its rows into the blur texture, stored in 8 bits, and the colour pass draws each colour path's pieces and paints into
    // four RGBA samples per pixel with a stencil of 8 bits per sample, every blend stored in 8 bits per channel as the
    // multisampled target stores it, then resolves the mean of the four in 8 bits. A fragment is computed once per pixel,
    // at its centre, and written to the samples the stencil lets through. A colour path is then drawn like a colour sprite.

    private static readonly int[] s_sampleX = [96, 224, 32, 160];

    private static readonly int[] s_sampleY = [32, 96, 160, 224];

    private readonly PathCoverageLayout _pathLayout = new();
    private int[] _winding = [];
    private byte[] _sampleCoverage = [];
    private byte[] _pathCoverage = [];
    private byte[] _pathBlur = [];
    private byte[] _pathColor = [];
    private byte[] _sampleColor = [];
    private int[] _stencil = [];
    private int _pathCoverageWidth;
    private int _pathCoverageHeight;

    private void RasterizePaths(Scene scene, PixelSize size, ReadOnlySpan<PixelRect> damage)
    {
        PathCoverageLayout layout = _pathLayout;
        layout.Build(scene, size, MaxTextureSize, damage);
        int width = layout.Width, height = Math.Max(1, layout.Height), layers = Math.Max(1, layout.LayerCount);
        _pathCoverageWidth = width;
        _pathCoverageHeight = height;
        if (_pathCoverage.Length < width * height * layers)
            _pathCoverage = new byte[width * height * layers];
        _pathCoverage.AsSpan(0, width * height * layers).Clear();

        ReadOnlySpan<Point> vertices = layout.Vertices;
        ReadOnlySpan<PathCoverageDraw> draws = layout.Draws;
        int d = 0;
        while (d < draws.Length)
        {
            // The draws of one path share its rectangle: its samples start cleared, and its pieces blend in turn.
            PixelRect region = draws[d].Scissor;
            int layer = draws[d].Layer;
            int samples = region.Width * region.Height * 4;
            if (_winding.Length < samples)
            {
                _winding = new int[samples];
                _sampleCoverage = new byte[samples];
            }

            Span<int> winding = _winding.AsSpan(0, samples);
            Span<byte> coverage = _sampleCoverage.AsSpan(0, samples);
            coverage.Clear();
            for (; d < draws.Length && draws[d].Scissor == region && draws[d].Layer == layer; d++)
            {
                PathCoverageDraw draw = draws[d];
                winding.Clear();
                long originX = (long)region.X << 8, originY = (long)region.Y << 8;
                for (int v = draw.VertexStart; v + 2 < draw.VertexStart + draw.VertexCount; v += 3)
                {
                    Snap(vertices[v], out long ax, out long ay);
                    Snap(vertices[v + 1], out long bx, out long by);
                    Snap(vertices[v + 2], out long cx, out long cy);
                    AddTriangle(winding, region.Width, region.Height, ax - originX, ay - originY, bx - originX, by - originY, cx - originX, cy - originY);
                }

                for (int i = 0; i < samples; i++)
                {
                    if (draw.EvenOdd ? (winding[i] & 1) == 0 : winding[i] == 0)
                        continue;
                    coverage[i] = Unorm8(draw.Alpha + coverage[i] / 255f * (1 - draw.Alpha));
                }
            }

            for (int y = 0; y < region.Height; y++)
            {
                for (int x = 0; x < region.Width; x++)
                {
                    int s = (y * region.Width + x) * 4;
                    float mean = (coverage[s] + coverage[s + 1] + coverage[s + 2] + coverage[s + 3]) / (4 * 255f);
                    _pathCoverage[(layer * height + region.Y + y) * width + region.X + x] = Unorm8(mean);
                }
            }
        }

        if (!layout.BlurDraws.IsEmpty)
            BlurPaths(layout, width, height);
        if (!layout.ColorDraws.IsEmpty)
            PaintColorPaths(layout, width, height);
    }

    /// <summary>The blur pass: each silhouette blurred along its rows into the blur texture.</summary>
    private void BlurPaths(PathCoverageLayout layout, int width, int height)
    {
        int layers = Math.Max(1, layout.BlurLayerCount);
        if (_pathBlur.Length < width * height * layers)
            _pathBlur = new byte[width * height * layers];
        _pathBlur.AsSpan(0, width * height * layers).Clear();
        ReadOnlySpan<PathPaintUniforms> uniforms = layout.Uniforms;
        foreach (PathBlurDraw draw in layout.BlurDraws)
        {
            PathPaintUniforms u = uniforms[draw.Uniforms];
            PixelRect r = draw.Scissor;
            for (int y = r.Y; y < r.Y + r.Height; y++)
            {
                for (int x = r.X; x < r.X + r.Width; x++)
                {
                    float sum = 0, total = 0;
                    for (int k = -u.Radius; k <= u.Radius; k++)
                    {
                        float w = Weight(k, u.Blur.Y, u.Blur.X);
                        total += w;
                        int sx = x - k;
                        if (Inside(u, sx, y) && _pathCoverage[(u.Layer * height + y) * width + sx] > 0)
                            sum += w;
                    }

                    _pathBlur[(draw.Layer * height + y) * width + x] = Unorm8(total > 0 ? sum / total : 0);
                }
            }
        }
    }

    /// <summary>The colour pass: each colour path's draws into four samples per pixel with a stencil, then resolved.</summary>
    private void PaintColorPaths(PathCoverageLayout layout, int width, int height)
    {
        int layers = Math.Max(1, layout.ColorLayerCount);
        if (_pathColor.Length < width * height * layers * 4)
            _pathColor = new byte[width * height * layers * 4];
        _pathColor.AsSpan(0, width * height * layers * 4).Clear();
        ReadOnlySpan<Point> vertices = layout.Vertices;
        ReadOnlySpan<PathColorDraw> draws = layout.ColorDraws;
        ReadOnlySpan<PathPaintUniforms> uniforms = layout.Uniforms;
        int d = 0;
        while (d < draws.Length)
        {
            PixelRect region = draws[d].Scissor;
            int layer = draws[d].Layer;
            int samples = region.Width * region.Height * 4;
            if (_winding.Length < samples)
            {
                _winding = new int[samples];
                _sampleCoverage = new byte[samples];
            }

            if (_stencil.Length < samples)
                _stencil = new int[samples];
            if (_sampleColor.Length < samples * 4)
                _sampleColor = new byte[samples * 4];
            Span<int> winding = _winding.AsSpan(0, samples);
            Span<int> stencil = _stencil.AsSpan(0, samples);
            Span<byte> color = _sampleColor.AsSpan(0, samples * 4);
            stencil.Clear();
            color.Clear();
            for (; d < draws.Length && draws[d].Scissor == region && draws[d].Layer == layer; d++)
            {
                PathColorDraw draw = draws[d];
                switch (draw.Kind)
                {
                    case PathColorDrawKind.Stencil:
                    {
                        winding.Clear();
                        long originX = (long)region.X << 8, originY = (long)region.Y << 8;
                        for (int v = draw.VertexStart; v + 2 < draw.VertexStart + draw.VertexCount; v += 3)
                        {
                            Snap(vertices[v], out long ax, out long ay);
                            Snap(vertices[v + 1], out long bx, out long by);
                            Snap(vertices[v + 2], out long cx, out long cy);
                            AddTriangle(winding, region.Width, region.Height, ax - originX, ay - originY, bx - originX, by - originY, cx - originX, cy - originY);
                        }

                        for (int i = 0; i < samples; i++)
                            stencil[i] = draw.EvenOdd ? ((winding[i] & 1) != 0 ? stencil[i] ^ 0xFF : stencil[i]) : (stencil[i] + winding[i]) & 0xFF;
                        break;
                    }

                    case PathColorDrawKind.ResetStencil:
                        stencil.Clear();
                        break;

                    default:
                    {
                        PathPaintUniforms u = uniforms[draw.Uniforms];
                        bool shadow = draw.Kind == PathColorDrawKind.Shadow;
                        for (int y = 0; y < region.Height; y++)
                        {
                            for (int x = 0; x < region.Width; x++)
                            {
                                float px = region.X + x + 0.5f, py = region.Y + y + 0.5f;
                                if (!(shadow ? ShadowFragment(u, px, py, width, height, out Rgba src) : PaintFragment(u, px, py, draw.Texture, out src)))
                                    continue;
                                for (int sample = 0; sample < 4; sample++)
                                {
                                    int i = (y * region.Width + x) * 4 + sample;
                                    if (!shadow && stencil[i] == 0)
                                        continue;
                                    int c = i * 4;
                                    float keep = 1 - src.A;
                                    color[c] = Unorm8(src.R + color[c] / 255f * keep);
                                    color[c + 1] = Unorm8(src.G + color[c + 1] / 255f * keep);
                                    color[c + 2] = Unorm8(src.B + color[c + 2] / 255f * keep);
                                    color[c + 3] = Unorm8(src.A + color[c + 3] / 255f * keep);
                                    if (!shadow && draw.ZeroStencil)
                                        stencil[i] = 0;
                                }
                            }
                        }

                        break;
                    }
                }
            }

            for (int y = 0; y < region.Height; y++)
            {
                for (int x = 0; x < region.Width; x++)
                {
                    int c = (y * region.Width + x) * 16;
                    int t = ((layer * height + region.Y + y) * width + region.X + x) * 4;
                    for (int channel = 0; channel < 4; channel++)
                        _pathColor[t + channel] = Unorm8((color[c + channel] + color[c + 4 + channel] + color[c + 8 + channel] + color[c + 12 + channel]) / (4 * 255f));
                }
            }
        }
    }

    /// <summary>A weight of a blur's kernel before it is divided by their sum.</summary>
    private static float Weight(int k, float fraction, float sigma)
    {
        float d = k - fraction;
        return MathF.Exp(d * d * (-0.5f / (sigma * sigma)));
    }

    private static bool Inside(in PathPaintUniforms u, int x, int y) =>
        x >= u.RegionX && x < u.RegionX + u.RegionWidth && y >= u.RegionY && y < u.RegionY + u.RegionHeight;

    /// <summary>A shadow's fragment at a texel's centre, premultiplied; false where it is discarded.</summary>
    private bool ShadowFragment(in PathPaintUniforms u, float px, float py, int width, int height, out Rgba color)
    {
        color = default;
        int x = (int)MathF.Floor(px) + (int)u.Shift.X, y0 = (int)MathF.Floor(py) + (int)u.Shift.Y;
        float sum = 0, total = 0;
        for (int k = -u.Radius; k <= u.Radius; k++)
        {
            float w = Weight(k, u.Blur.Y, u.Blur.X);
            total += w;
            int y = y0 - k;
            if (Inside(u, x, y))
                sum += w * (_pathBlur[(u.Layer * height + y) * width + x] / 255f);
        }

        float alpha = total > 0 ? sum / total : 0;
        if (alpha <= 1e-4f)
            return false;
        alpha = MathF.Min(alpha, 1) * u.Color.A;
        color = new Rgba(u.Color.R * alpha, u.Color.G * alpha, u.Color.B * alpha, alpha);
        return true;
    }

    /// <summary>A paint's fragment at a texel's centre, premultiplied; false where it is discarded.</summary>
    private bool PaintFragment(in PathPaintUniforms u, float px, float py, TextureId texture, out Rgba color)
    {
        color = default;
        Color c = u.Color;
        if (u.Kind == (uint)PathPaintKind.Image)
            return ImageFragment(u, px, py, texture, out color);
        if (u.Kind != (uint)PathPaintKind.Solid)
        {
            float t;
            if (u.Kind == (uint)PathPaintKind.LinearGradient)
            {
                t = u.Map0.X * px + u.Map0.Y * py + u.Map0.Z;
            }
            else
            {
                float gu = u.Map0.X * px + u.Map0.Z * py + u.Map1.X;
                float gv = u.Map0.Y * px + u.Map0.W * py + u.Map1.Y;
                if (u.Kind == (uint)PathPaintKind.FocalRadialGradient)
                {
                    if (!FocalT(u.Shift.X, u.Shift.Y, u.Shift.Z, gu, gv, out t))
                        return false;
                }
                else if (u.Kind == (uint)PathPaintKind.SweepGradient)
                {
                    float theta = MathF.Atan2(gv, gu);
                    if (theta < 0)
                        theta += 6.28318531f;
                    t = (theta - u.Shift.X) / (u.Shift.Y - u.Shift.X);
                }
                else
                {
                    t = MathF.Sqrt(gu * gu + gv * gv);
                }
            }

            if (t < u.Map1.Z || t >= u.Map1.W)
                return false;
            Color stop = StopsAt(u, t);
            c = new Color(stop.R, stop.G, stop.B, stop.A * c.A);
        }

        color = new Rgba(c.R * c.A, c.G * c.A, c.B * c.A, c.A);
        return true;
    }

    /// <summary>An image paint's fragment (see <see cref="PathPaintKind.Image"/>), premultiplied; false where nothing is painted.</summary>
    private bool ImageFragment(in PathPaintUniforms u, float px, float py, TextureId id, out Rgba color)
    {
        color = default;
        if (!TryLookUp(id, out TextureEntry texture) || texture.BytesPerTexel != 4)
            return false;
        float gu = u.Map0.X * px + u.Map0.Z * py + u.Map1.X;
        float gv = u.Map0.Y * px + u.Map0.W * py + u.Map1.Y;
        int wrap = (int)u.Shift.X;
        float sx = u.Blur.X, sy = u.Blur.Y, sw = u.Blur.Z, sh = u.Blur.W;
        bool straight = u.Shift.Z != 0;
        Rgba result;
        if (u.Shift.Y != 0)
        {
            result = Texel(texture, sx + WrapTexel(MathF.Floor(gu), sw, wrap & 3), sy + WrapTexel(MathF.Floor(gv), sh, (wrap >> 2) & 3), straight);
        }
        else
        {
            float fx = gu - 0.5f, fy = gv - 0.5f;
            float x0 = MathF.Floor(fx), y0 = MathF.Floor(fy);
            float tx = fx - x0, ty = fy - y0;
            float xa = sx + WrapTexel(x0, sw, wrap & 3), xb = sx + WrapTexel(x0 + 1, sw, wrap & 3);
            float ya = sy + WrapTexel(y0, sh, (wrap >> 2) & 3), yb = sy + WrapTexel(y0 + 1, sh, (wrap >> 2) & 3);
            Rgba top = Rgba.Mix(Texel(texture, xa, ya, straight), Texel(texture, xb, ya, straight), tx);
            Rgba bottom = Rgba.Mix(Texel(texture, xa, yb, straight), Texel(texture, xb, yb, straight), tx);
            result = Rgba.Mix(top, bottom, ty);
        }

        float a = u.Color.A;
        color = new Rgba(result.R * a, result.G * a, result.B * a, result.A * a);
        return true;
    }

    /// <summary>A texel index wrapped into a picture <paramref name="size"/> texels wide: clamped (0), repeated (1) or mirrored (2).</summary>
    private static float WrapTexel(float i, float size, int mode)
    {
        if (mode == 1)
            return i - MathF.Floor((i + 0.5f) / size) * size;
        if (mode == 2)
        {
            float period = 2 * size;
            float m = i - MathF.Floor((i + 0.5f) / period) * period;
            return m >= size ? period - 1 - m : m;
        }

        return MathF.Min(MathF.Max(i, 0), size - 1);
    }

    private static Rgba Texel(in TextureEntry texture, float x, float y, bool straight)
    {
        Rgba t = texture.Read4(Math.Clamp((int)x, 0, texture.Width - 1), Math.Clamp((int)y, 0, texture.Height - 1));
        return straight ? new Rgba(t.R * t.A, t.G * t.A, t.B * t.A, t.A) : t;
    }

    /// <summary>
    /// A focal radial gradient's <c>t</c> at (<paramref name="gx"/>, <paramref name="gy"/>): the largest whose circle, centred at
    /// (<paramref name="fx"/>, <paramref name="fy"/>) · (1 − t) with radius <paramref name="fr"/> + t · (1 − <paramref name="fr"/>),
    /// passes through it; false where none does.
    /// </summary>
    private static bool FocalT(float fx, float fy, float fr, float gx, float gy, out float t)
    {
        t = 0;
        float dx = gx - fx, dy = gy - fy, cx = -fx, cy = -fy, dr = 1 - fr;
        float a = cx * cx + cy * cy - dr * dr;
        float b = -2 * (dx * cx + dy * cy + fr * dr);
        float c = dx * dx + dy * dy - fr * fr;
        if (MathF.Abs(a) < 1e-6f)
        {
            if (MathF.Abs(b) < 1e-6f)
                return false;
            t = -c / b;
            return true;
        }

        float disc = b * b - 4 * a * c;
        if (disc < 0)
            return false;
        float root = MathF.Sqrt(disc);
        float t1 = (-b + root) / (2 * a), t2 = (-b - root) / (2 * a);
        float hi = MathF.Max(t1, t2), lo = MathF.Min(t1, t2);
        if (fr + hi * dr >= 0)
            t = hi;
        else if (fr + lo * dr >= 0)
            t = lo;
        else
            return false;
        return true;
    }

    /// <summary>The colour of a gradient's stops at <paramref name="t"/>.</summary>
    private static Color StopsAt(in PathPaintUniforms u, float t)
    {
        ReadOnlySpan<float> offsets = MemoryMarshal.Cast<System.Numerics.Vector4, float>((ReadOnlySpan<System.Numerics.Vector4>)u.StopOffsets);
        ReadOnlySpan<Color> colors = u.StopColors;
        int last = (int)u.StopCount - 1;
        if (last < 0)
            return default;
        if (t <= offsets[0])
            return colors[0];
        if (t >= offsets[last])
            return colors[last];
        int i = 0;
        while (i + 1 <= last && offsets[i + 1] <= t)
            i++;
        if (i >= last)
            return colors[last];
        float span = offsets[i + 1] - offsets[i];
        if (span <= 1e-6f)
            return colors[i + 1];
        float k = (t - offsets[i]) / span;
        Color a = colors[i], b = colors[i + 1];
        return new Color(a.R + (b.R - a.R) * k, a.G + (b.G - a.G) * k, a.B + (b.B - a.B) * k, a.A + (b.A - a.A) * k);
    }

    private void DrawPath(in Pass pass, in PathFill path, int index, Scene scene)
    {
        ReadOnlySpan<ClipRect> clips = scene.Clips;
        uint clipIndex = CheckedClip(path.Clip, clips.Length);
        ref readonly ClipRect clip = ref clips[(int)clipIndex];
        Rect b = clip.Transform.Map(path.Bounds);
        // Every pixel the mapped bounds touch: a sample of a pixel whose centre lies outside them may be inside the path.
        if (!Cover(pass, MathF.Floor(b.X), MathF.Floor(b.Y), MathF.Ceiling(b.X + b.Width), MathF.Ceiling(b.Y + b.Height), clip.Bounds,
            out int x0, out int y0, out int x1, out int y1))
            return;

        Point offset = index < _pathLayout.PathCount ? _pathLayout.Offsets[index] : default;
        int layer = index < _pathLayout.PathCount ? _pathLayout.Layers[index] : 0;
        bool color = index < _pathLayout.PathCount && _pathLayout.Colors[index];
        bool rounded = clipIndex != 0 && clip.NeedsShape;
        int lastX = _pathCoverageWidth - 1, lastY = _pathCoverageHeight - 1;
        for (int y = y0; y < y1; y++)
        {
            float py = pass.OriginY + y + 0.5f;
            int texelY = layer * _pathCoverageHeight + (int)Math.Clamp(MathF.Floor(py + offset.Y), 0, lastY);
            for (int x = x0; x < x1; x++)
            {
                float px = pass.OriginX + x + 0.5f;
                int texelX = (int)Math.Clamp(MathF.Floor(px + offset.X), 0, lastX);
                if (color)
                {
                    int t = (texelY * _pathCoverageWidth + texelX) * 4;
                    float k = path.Color.A / 255f;
                    if (rounded)
                        k *= Shading.ClipChainCoverage(px, py, clips, clipIndex);
                    if (_pathColor[t + 3] == 0 || k == 0)
                        continue;
                    pass.Target.Blend(x, y, new Rgba(_pathColor[t] * k, _pathColor[t + 1] * k, _pathColor[t + 2] * k, _pathColor[t + 3] * k));
                    continue;
                }

                float alpha = path.Color.A * (_pathCoverage[texelY * _pathCoverageWidth + texelX] / 255f);
                if (alpha == 0)
                    continue;
                if (rounded)
                    alpha *= Shading.ClipChainCoverage(px, py, clips, clipIndex);
                pass.Target.Blend(x, y, new Rgba(path.Color.R * alpha, path.Color.G * alpha, path.Color.B * alpha, alpha));
            }
        }
    }

    private static byte Unorm8(float value) => (byte)MathF.Floor(Math.Clamp(value, 0f, 1f) * 255 + 0.5f);

    /// <summary>A point of the coverage texture in 1/256 of a texel.</summary>
    private static void Snap(Point p, out long x, out long y)
    {
        x = (long)MathF.Round(p.X * 256);
        y = (long)MathF.Round(p.Y * 256);
    }

    /// <summary>
    /// Adds a triangle's winding, +1 or -1 by its orientation, to the samples of a region (<paramref name="width"/> by
    /// <paramref name="height"/> texels from 0, the points in 1/256 of a texel) that it holds.
    /// </summary>
    private static void AddTriangle(Span<int> winding, int width, int height, long ax, long ay, long bx, long by, long cx, long cy)
    {
        long area = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax);
        if (area == 0)
            return;
        int sign = 1;
        if (area < 0)
        {
            (bx, cx) = (cx, bx);
            (by, cy) = (cy, by);
            sign = -1;
        }

        int px0 = (int)Math.Max(0, Math.Min(Math.Min(ax, bx), cx) >> 8);
        int py0 = (int)Math.Max(0, Math.Min(Math.Min(ay, by), cy) >> 8);
        int px1 = (int)Math.Min(width - 1, Math.Max(Math.Max(ax, bx), cx) >> 8);
        int py1 = (int)Math.Min(height - 1, Math.Max(Math.Max(ay, by), cy) >> 8);
        ReadOnlySpan<int> sampleX = s_sampleX, sampleY = s_sampleY;
        for (int y = py0; y <= py1; y++)
        {
            for (int x = px0; x <= px1; x++)
            {
                for (int s = 0; s < 4; s++)
                {
                    long sx = ((long)x << 8) + sampleX[s], sy = ((long)y << 8) + sampleY[s];
                    if (Inside(ax, ay, bx, by, sx, sy) && Inside(bx, by, cx, cy, sx, sy) && Inside(cx, cy, ax, ay, sx, sy))
                        winding[(y * width + x) * 4 + s] += sign;
                }
            }
        }
    }

    /// <summary>
    /// Whether a sample is on the inner side of an edge of a triangle whose edge functions are positive inside, counting a
    /// sample exactly on it only for a top edge (horizontal, the inside below) or a left edge (the inside to its right).
    /// </summary>
    private static bool Inside(long x0, long y0, long x1, long y1, long px, long py)
    {
        long e = (x1 - x0) * (py - y0) - (y1 - y0) * (px - x0);
        if (e != 0)
            return e > 0;
        long dy = y1 - y0;
        return dy < 0 || (dy == 0 && x1 > x0);
    }

    private static void DrawShadow(in Pass pass, in ShadowPrimitive source, ReadOnlySpan<ClipRect> clips)
    {
        uint clipIndex = CheckedClip(source.Clip, clips.Length);
        ref readonly ClipRect clip = ref clips[(int)clipIndex];
        if (!clip.Transform.IsScaleTranslate)
        {
            DrawShadowTransformed(pass, source, clips, clipIndex);
            return;
        }

        ShadowPrimitive shadow = Mapped(source, clip.Transform);
        float loX, loY, hiX, hiY;
        if (shadow.Inset != 0)
        {
            loX = shadow.Bounds.X - 1;
            loY = shadow.Bounds.Y - 1;
            hiX = shadow.Bounds.X + shadow.Bounds.Width + 1;
            hiY = shadow.Bounds.Y + shadow.Bounds.Height + 1;
        }
        else
        {
            float margin = 3 * shadow.Sigma + 1;
            loX = shadow.ShapeBounds.X - margin;
            loY = shadow.ShapeBounds.Y - margin;
            hiX = shadow.ShapeBounds.X + shadow.ShapeBounds.Width + margin;
            hiY = shadow.ShapeBounds.Y + shadow.ShapeBounds.Height + margin;
        }

        if (!Cover(pass, loX, loY, hiX, hiY, clip.Bounds, out int x0, out int y0, out int x1, out int y1))
            return;
        bool rounded = clipIndex != 0 && clip.NeedsShape;
        for (int y = y0; y < y1; y++)
        {
            float py = pass.OriginY + y + 0.5f;
            for (int x = x0; x < x1; x++)
            {
                float px = pass.OriginX + x + 0.5f;
                float alpha = Shading.ShadowAlpha(px, py, shadow);
                if (rounded)
                    alpha *= Shading.ClipChainCoverage(px, py, clips, clipIndex);
                pass.Target.Blend(x, y, new Rgba(shadow.Color.R * alpha, shadow.Color.G * alpha, shadow.Color.B * alpha, alpha));
            }
        }
    }

    private static void DrawUnderline(in Pass pass, in Underline source, ReadOnlySpan<ClipRect> clips)
    {
        uint clipIndex = CheckedClip(source.Clip, clips.Length);
        ref readonly ClipRect clip = ref clips[(int)clipIndex];
        if (!clip.Transform.IsScaleTranslate)
        {
            DrawUnderlineTransformed(pass, source, clips, clipIndex);
            return;
        }

        Underline underline = Mapped(source, clip.Transform);
        Rect b = underline.Bounds;
        float grow = Shading.IsAligned(b) ? 0 : 1; // Edges inside a pixel need the pixels just outside them as well.
        if (!Cover(pass, b.X - grow, b.Y - grow, b.X + b.Width + grow, b.Y + b.Height + grow, clip.Bounds, out int x0, out int y0, out int x1, out int y1))
            return;
        bool rounded = clipIndex != 0 && clip.NeedsShape;
        for (int y = y0; y < y1; y++)
        {
            float py = pass.OriginY + y + 0.5f;
            for (int x = x0; x < x1; x++)
            {
                float px = pass.OriginX + x + 0.5f;
                float alpha = Shading.UnderlineAlpha(px, py, underline);
                if (rounded)
                    alpha *= Shading.ClipChainCoverage(px, py, clips, clipIndex);
                pass.Target.Blend(x, y, new Rgba(underline.Color.R * alpha, underline.Color.G * alpha, underline.Color.B * alpha, alpha));
            }
        }
    }

    private static void DrawPolySprite(in Pass pass, in PolySprite source, ReadOnlySpan<ClipRect> clips, in TextureEntry texture)
    {
        uint clipIndex = CheckedClip(source.Clip, clips.Length);
        ref readonly ClipRect clip = ref clips[(int)clipIndex];
        if (!clip.Transform.IsScaleTranslate)
        {
            DrawPolySpriteTransformed(pass, source, clips, clipIndex, texture);
            return;
        }

        PolySprite sprite = source;
        if (!clip.Transform.IsIdentity)
        {
            sprite.Bounds = Map(clip.Transform, source.Bounds);
            sprite.CornerRadii = source.CornerRadii.Scale(clip.Transform.Scale);
        }

        Rect b = sprite.Bounds;
        float grow = Shading.IsAligned(b) ? 0 : 1; // Edges inside a pixel need the pixels just outside them as well.
        if (!Cover(pass, b.X - grow, b.Y - grow, b.X + b.Width + grow, b.Y + b.Height + grow, clip.Bounds, out int x0, out int y0, out int x1, out int y1))
            return;
        bool rounded = clipIndex != 0 && clip.NeedsShape;
        bool shaped = Shading.HasRadii(sprite.CornerRadii) || grow != 0;
        float firstX = sprite.Source.X, firstY = sprite.Source.Y;
        float lastX = sprite.Source.X + sprite.Source.Width - 1, lastY = sprite.Source.Y + sprite.Source.Height - 1;
        float loX = sprite.Source.X + 0.5f, loY = sprite.Source.Y + 0.5f;
        float hiX = MathF.Max(loX, sprite.Source.X + sprite.Source.Width - 0.5f);
        float hiY = MathF.Max(loY, sprite.Source.Y + sprite.Source.Height - 0.5f);
        for (int y = y0; y < y1; y++)
        {
            float py = pass.OriginY + y + 0.5f;
            for (int x = x0; x < x1; x++)
            {
                float px = pass.OriginX + x + 0.5f;
                SpriteTexel(sprite, b, px, py, out float tx, out float ty);
                Rgba texel = SpriteAlpha(sprite.Nearest != 0
                    ? texture.Read4((int)Math.Clamp(MathF.Floor(tx), firstX, lastX), (int)Math.Clamp(MathF.Floor(ty), firstY, lastY))
                    : texture.Sample4(Math.Clamp(tx, loX, hiX), Math.Clamp(ty, loY, hiY)), sprite.Alpha);
                float coverage = sprite.Tint.A;
                if (shaped)
                    coverage *= Shading.Saturate(Shading.AntialiasThreshold - Shading.RoundedRectSdf(px, py, sprite.Bounds, sprite.CornerRadii));
                if (rounded)
                    coverage *= Shading.ClipChainCoverage(px, py, clips, clipIndex);
                pass.Target.Blend(x, y, new Rgba(texel.R * sprite.Tint.R * coverage, texel.G * sprite.Tint.G * coverage, texel.B * sprite.Tint.B * coverage, texel.A * coverage));
            }
        }
    }

    /// <summary><c>sprite_texel</c>: the texel a point of a sprite's bounds shows, through the sprite's orientation.</summary>
    internal static void SpriteTexel(in PolySprite sprite, in Rect bounds, float px, float py, out float tx, out float ty)
    {
        float u = (px - bounds.X) / bounds.Width, v = (py - bounds.Y) / bounds.Height;
        uint orientation = (uint)sprite.Orientation;
        if ((orientation & 4) != 0)
            (u, v) = (v, u);
        if ((orientation & 1) != 0)
            u = 1 - u;
        if ((orientation & 2) != 0)
            v = 1 - v;
        tx = sprite.Source.X + u * sprite.Source.Width;
        ty = sprite.Source.Y + v * sprite.Source.Height;
    }

    /// <summary><c>sprite_alpha</c>: a sprite's texel as premultiplied colour.</summary>
    internal static Rgba SpriteAlpha(Rgba texel, TextureAlpha alpha) => alpha switch
    {
        TextureAlpha.Straight => new Rgba(texel.R * texel.A, texel.G * texel.A, texel.B * texel.A, texel.A),
        TextureAlpha.Opaque => new Rgba(texel.R, texel.G, texel.B, 1),
        _ => texel,
    };

    // ---- Layers --------------------------------------------------------------------------------------

    private void DrawComposite(in Pass pass, int index, Scene scene)
    {
        ref readonly LayerComposite composite = ref scene.LayerComposites[index];
        int source = (int)composite.Source;
        int layerTarget = source < _layerTargets.Length && source < scene.Layers.Length ? _layerTargets[source] : -1;
        PxRect content = layerTarget >= 0 ? _layerRects[source] : default;
        ReadOnlySpan<ClipRect> clips = scene.Clips;
        uint clipIndex = CheckedClip(composite.Clip, clips.Length);
        ref readonly ClipRect clip = ref clips[(int)clipIndex];
        Rect clipBounds = clip.Bounds;

        Target? front = layerTarget >= 0 ? _pool[layerTarget] : null;
        float frontX = content.X, frontY = content.Y, frontScale = 1;
        int frontW = content.Width, frontH = content.Height;
        bool hasFront = front is not null && !content.IsEmpty;
        bool frontFromContent = true;

        Target? back = null;
        float backX = 0, backY = 0, backScale = 1;
        int backW = 0, backH = 0;
        bool backIsLiveBackdrop = false;
        BlendMode blendMode = BlendMode.Normal;
        LayerOperator? layerOperator = null;

        bool hasEffect = composite.Effect != 0 && composite.Effect <= (uint)scene.LayerEffects.Length;
        if (!hasEffect)
        {
            if (!hasFront)
                return;
        }
        else
        {
            ref readonly LayerEffectData effect = ref scene.LayerEffects[(int)composite.Effect - 1];
            if (effect.HasCustomShader)
            {
                blendMode = BlendModeOf(scene, in effect);
                layerOperator = OperatorOf(scene, in effect);
                if (LayerEffectData.TryGetBackdropBlurSigma(scene, composite.Effect, out float sigma))
                {
                    int blur = BlurBackdrop(pass, composite, clipBounds, sigma, 0,
                        out backX, out backY, out backScale, out backW, out backH);
                    if (blur >= 0)
                        back = _pool[blur];
                }

                if (back is null && !hasFront && layerOperator is null)
                    return;
            }
            else
            {
                ReadOnlySpan<SceneEffectPass> passes = scene.EffectPasses.Slice(effect.PassStart, effect.PassCount);
                Span<int> passTargets = stackalloc int[EffectPass.MaxPasses + 1];
                Span<float> passOriginX = stackalloc float[EffectPass.MaxPasses + 1];
                Span<float> passOriginY = stackalloc float[EffectPass.MaxPasses + 1];
                Span<float> passScales = stackalloc float[EffectPass.MaxPasses + 1];
                Span<int> passValidW = stackalloc int[EffectPass.MaxPasses + 1];
                Span<int> passValidH = stackalloc int[EffectPass.MaxPasses + 1];
                Span<bool> passZeroOutside = stackalloc bool[EffectPass.MaxPasses + 1];
                passTargets.Fill(-1);

                bool composited = false;
                for (int pi = 0; pi < passes.Length; pi++)
                {
                    ref readonly SceneEffectPass p = ref passes[pi];
                    if (p.Kind == SceneEffectPass.BlurKind)
                    {
                        if (p.Input0.IsBackdrop)
                        {
                            int t = BlurBackdrop(pass, composite, clipBounds, p.Value, p.OutputMargin,
                                out float ox, out float oy, out float scale, out int vw, out int vh);
                            passTargets[pi] = t;
                            passOriginX[pi] = ox;
                            passOriginY[pi] = oy;
                            passScales[pi] = scale;
                            passValidW[pi] = vw;
                            passValidH[pi] = vh;
                            passZeroOutside[pi] = false;
                        }
                        else if (p.Input0.IsContent)
                        {
                            if (hasFront)
                            {
                                int t = BlurTarget(front!, content, composite.Bounds, p.Value, p.OutputMargin,
                                    zeroOutside: true, out float ox, out float oy, out float scale, out int vw, out int vh);
                                passTargets[pi] = t;
                                passOriginX[pi] = ox;
                                passOriginY[pi] = oy;
                                passScales[pi] = scale;
                                passValidW[pi] = vw;
                                passValidH[pi] = vh;
                                passZeroOutside[pi] = true;
                            }
                        }
                        else if (p.Input0.TryGetPass(out int prev) && prev < pi && passTargets[prev] >= 0)
                        {
                            if (p.Value <= 0)
                            {
                                passTargets[pi] = passTargets[prev];
                                passOriginX[pi] = passOriginX[prev];
                                passOriginY[pi] = passOriginY[prev];
                                passScales[pi] = passScales[prev];
                                passValidW[pi] = passValidW[prev];
                                passValidH[pi] = passValidH[prev];
                                passZeroOutside[pi] = passZeroOutside[prev];
                            }
                            else
                            {
                                var prevRect = new PxRect((int)passOriginX[prev], (int)passOriginY[prev], passValidW[prev], passValidH[prev]);
                                int t = BlurScaledTarget(_pool[passTargets[prev]], prevRect, passScales[prev],
                                    passZeroOutside[prev], p.Value, out float ox, out float oy, out float scale, out int vw, out int vh);
                                passTargets[pi] = t;
                                passOriginX[pi] = ox;
                                passOriginY[pi] = oy;
                                passScales[pi] = scale;
                                passValidW[pi] = vw;
                                passValidH[pi] = vh;
                                passZeroOutside[pi] = passZeroOutside[prev];
                            }
                        }
                    }
                    else if (p.Kind == SceneEffectPass.CompositeKind)
                    {
                        ResolvePassSource(p.Input0, front, content, passTargets, passOriginX, passOriginY, passScales, passValidW, passValidH,
                            out front, out frontX, out frontY, out frontScale, out frontW, out frontH, out hasFront, out frontFromContent, out _);
                        ResolvePassSource(p.Input1, front, content, passTargets, passOriginX, passOriginY, passScales, passValidW, passValidH,
                            out back, out backX, out backY, out backScale, out backW, out backH, out _, out _, out backIsLiveBackdrop);
                        composited = true;
                    }
                }

                if (!composited && passes.Length > 0)
                {
                    int last = passes.Length - 1;
                    if (passTargets[last] >= 0)
                    {
                        front = _pool[passTargets[last]];
                        frontX = passOriginX[last];
                        frontY = passOriginY[last];
                        frontScale = passScales[last];
                        frontW = passValidW[last];
                        frontH = passValidH[last];
                        hasFront = frontW > 0 && frontH > 0;
                        frontFromContent = false;
                    }
                    else
                    {
                        hasFront = false;
                    }
                }

                if (!hasFront && back is null && !backIsLiveBackdrop)
                    return;
            }
        }

        Rect b = composite.Bounds;
        bool shape = (composite.Flags & LayerComposite.ShapeFlag) != 0;
        bool pathMask = (composite.Flags & LayerComposite.PathMaskFlag) != 0;
        float grow = shape ? 1 : 0;
        float loX = pathMask ? MathF.Floor(b.X - grow) : b.X - grow;
        float loY = pathMask ? MathF.Floor(b.Y - grow) : b.Y - grow;
        float hiX = pathMask ? MathF.Ceiling(b.X + b.Width + grow) : b.X + b.Width + grow;
        float hiY = pathMask ? MathF.Ceiling(b.Y + b.Height + grow) : b.Y + b.Height + grow;
        if (!Cover(pass, loX, loY, hiX, hiY, clipBounds, out int x0, out int y0, out int x1, out int y1))
            return;
        bool rounded = clipIndex != 0 && clip.NeedsShape;
        Point maskOffset = default;
        int maskLayer = 0;
        if (pathMask && (!_pathLayout.TryGetMask(scene, composite, out maskOffset, out maskLayer) ||
                         _pathCoverageWidth <= 0 || _pathCoverageHeight <= 0))
        {
            return;
        }
        int lastMaskX = _pathCoverageWidth - 1, lastMaskY = _pathCoverageHeight - 1;

        for (int y = y0; y < y1; y++)
        {
            float py = pass.OriginY + y + 0.5f;
            int maskRowOffset = pathMask ? (maskLayer * _pathCoverageHeight + (int)Math.Clamp(MathF.Floor(py + maskOffset.Y), 0, lastMaskY)) * _pathCoverageWidth : 0;
            for (int x = x0; x < x1; x++)
            {
                float px = pass.OriginX + x + 0.5f;
                Rgba color = default;
                if (hasFront && front is not null)
                {
                    if (frontFromContent && frontScale == 1)
                    {
                        float localX = px - frontX, localY = py - frontY;
                        if (localX >= 0 && localY >= 0 && localX < frontW && localY < frontH)
                            color = front.Read((int)localX, (int)localY);
                    }
                    else
                    {
                        color = front.Sample((px - frontX) / frontScale, (py - frontY) / frontScale, frontW, frontH, zeroOutside: true);
                    }
                }

                if (back is not null)
                {
                    Rgba sample = back.Sample((px - backX) / backScale, (py - backY) / backScale, backW, backH);
                    color += sample * (1 - color.A);
                }
                else if (backIsLiveBackdrop)
                {
                    Rgba sample = pass.Target.Read(x, y);
                    color += sample * (1 - color.A);
                }
                else if (blendMode != BlendMode.Normal)
                {
                    color = Blending.Blend(color, pass.Target.Read(x, y), blendMode);
                }

                Rgba behind = default;
                if (layerOperator is { } op)
                {
                    behind = pass.Target.Read(x, y);
                    color = Blending.Operate(color, behind, op);
                }

                float coverage = composite.Opacity;
                if (pathMask)
                {
                    int maskTexelX = (int)Math.Clamp(MathF.Floor(px + maskOffset.X), 0, lastMaskX);
                    coverage *= _pathCoverage[maskRowOffset + maskTexelX] / 255f;
                }
                if (shape)
                    coverage *= Shading.Saturate(Shading.AntialiasThreshold - Shading.RoundedRectSdf(px, py, composite.Bounds, composite.CornerRadii));
                if (rounded)
                    coverage *= Shading.ClipChainCoverage(px, py, clips, clipIndex);
                if (layerOperator is not null)
                    pass.Target.Store(x, y, Rgba.Mix(behind, color, coverage));
                else
                    pass.Target.Blend(x, y, color * coverage);
            }
        }
    }

    /// <summary>The operator of a layer whose chain is the one replacing pass of <see cref="LayerOperators.Shader"/>; <see langword="null"/> otherwise.</summary>
    private static LayerOperator? OperatorOf(Scene scene, in LayerEffectData effect)
    {
        if (effect.PassCount != 1)
            return null;
        ref readonly SceneEffectPass p = ref scene.EffectPasses[effect.PassStart];
        if (p.Kind != SceneEffectPass.ShaderKind || !p.ReplacesBackdrop || !ReferenceEquals(p.Shader, LayerOperators.Shader) || p.ParamCount < 1)
            return null;
        float op = scene.EffectParameters[p.ParamStart].X;
        return op >= 0 && op < (int)LayerOperator.Plus + 1 ? (LayerOperator)(int)(op + 0.5f) : null;
    }

    /// <summary>The blend mode of a layer whose chain is the one pass of <see cref="BlendModes.Shader"/>; Normal otherwise.</summary>
    private static BlendMode BlendModeOf(Scene scene, in LayerEffectData effect)
    {
        if (effect.PassCount != 1)
            return BlendMode.Normal;
        ref readonly SceneEffectPass p = ref scene.EffectPasses[effect.PassStart];
        if (p.Kind != SceneEffectPass.ShaderKind || !ReferenceEquals(p.Shader, BlendModes.Shader) || p.ParamCount < 1)
            return BlendMode.Normal;
        float mode = scene.EffectParameters[p.ParamStart].X;
        return mode >= 0 && mode < (int)BlendMode.HardMix + 1 ? (BlendMode)(int)(mode + 0.5f) : BlendMode.Normal;
    }

    private void ResolvePassSource(EffectSource source, Target? layer, PxRect content,
        ReadOnlySpan<int> passTargets, ReadOnlySpan<float> passOriginX, ReadOnlySpan<float> passOriginY,
        ReadOnlySpan<float> passScales, ReadOnlySpan<int> passValidW, ReadOnlySpan<int> passValidH,
        out Target? target, out float ox, out float oy, out float scale, out int vw, out int vh,
        out bool valid, out bool isContent, out bool isLiveBackdrop)
    {
        target = null;
        ox = oy = 0;
        scale = 1;
        vw = vh = 0;
        valid = false;
        isContent = false;
        isLiveBackdrop = false;
        if (source.IsContent)
        {
            target = layer;
            ox = content.X;
            oy = content.Y;
            vw = content.Width;
            vh = content.Height;
            valid = layer is not null && !content.IsEmpty;
            isContent = true;
        }
        else if (source.IsBackdrop)
        {
            isLiveBackdrop = true;
        }
        else if (source.TryGetPass(out int idx) && idx < passTargets.Length && passTargets[idx] >= 0)
        {
            target = _pool[passTargets[idx]];
            ox = passOriginX[idx];
            oy = passOriginY[idx];
            scale = passScales[idx];
            vw = passValidW[idx];
            vh = passValidH[idx];
            valid = vw > 0 && vh > 0;
        }
    }

    /// <summary>
    /// Blurs the part of a pass's target that a backdrop-blurring composite reads, as
    /// <c>MetalRenderer.EncodeBackdrop</c> does. Returns the pooled target holding the result, or -1.
    /// </summary>
    private int BlurBackdrop(in Pass pass, in LayerComposite composite, Rect clipBounds, float sigma, float extraMargin,
        out float backdropX, out float backdropY, out float backdropScale, out int validW, out int validH)
    {
        backdropX = backdropY = 0;
        backdropScale = 1;
        validW = validH = 0;
        PxRect sourceRect = pass.Rect;
        PxRect region = PxRect.Cover(composite.Bounds).Inflate(1 + (int)MathF.Ceiling(extraMargin))
            .Intersect(sourceRect)
            .Intersect(PxRect.Cover(clipBounds));
        if (region.IsEmpty)
            return -1;

        return BlurRegion(pass.Target, sourceRect, region, sigma, zeroOutside: false,
            out backdropX, out backdropY, out backdropScale, out validW, out validH);
    }

    private int BlurTarget(Target source, PxRect sourceRect, Rect bounds, float sigma, float extraMargin, bool zeroOutside,
        out float outX, out float outY, out float outScale, out int validW, out int validH)
    {
        int inflate = 1 + (int)MathF.Ceiling(3 * sigma + extraMargin);
        PxRect region = PxRect.Cover(bounds).Inflate(inflate);
        return BlurRegion(source, sourceRect, region, sigma, zeroOutside, out outX, out outY, out outScale, out validW, out validH);
    }

    private int BlurRegion(Target input, PxRect sourceRect, PxRect region, float sigma, bool zeroOutside,
        out float outX, out float outY, out float outScale, out int validW, out int validH)
    {
        int factor = sigma <= 8 ? 1 : sigma <= 16 ? 2 : sigma <= 32 ? 4 : 8;
        float reduced = sigma <= 0 ? 0 : factor == 1 ? sigma : MathF.Sqrt(MathF.Max(sigma * sigma - factor * factor * 0.25f, 0.25f)) / factor;
        int margin = sigma <= 0 ? factor : (int)MathF.Ceiling(3 * sigma) + factor;
        PxRect extent = region.Inflate(margin);
        int width = Math.Max(1, (extent.Width + factor - 1) / factor);
        int height = Math.Max(1, (extent.Height + factor - 1) / factor);

        int srcW = sourceRect.Width, srcH = sourceRect.Height;
        float offsetX = extent.X - sourceRect.X;
        float offsetY = extent.Y - sourceRect.Y;
        if (sigma <= 0)
        {
            int copy = AcquireTarget(width, height);
            Downsample(_pool[copy], width, height, input, srcW, srcH, offsetX, offsetY, factor, 1, zeroOutside);
            outX = extent.X;
            outY = extent.Y;
            outScale = factor;
            validW = width;
            validH = height;
            return copy;
        }

        if (factor > 1)
        {
            int down = AcquireTarget(width, height);
            Downsample(_pool[down], width, height, input, srcW, srcH, offsetX, offsetY, factor, factor / 2, zeroOutside);
            input = _pool[down];
            srcW = width;
            srcH = height;
            offsetX = offsetY = 0;
        }

        int taps = BlurTaps(reduced, _taps);
        int horizontal = AcquireTarget(width, height);
        Blur(_pool[horizontal], width, height, input, srcW, srcH, offsetX, offsetY, 1, 0, taps, zeroOutside);
        int vertical = AcquireTarget(width, height);
        Blur(_pool[vertical], width, height, _pool[horizontal], width, height, 0, 0, 0, 1, taps, zeroOutside);

        outX = extent.X;
        outY = extent.Y;
        outScale = factor;
        validW = width;
        validH = height;
        return vertical;
    }

    private int BlurScaledTarget(Target input, PxRect sourceRect, float sourceScale, bool zeroOutside, float sigma,
        out float outX, out float outY, out float outScale, out int validW, out int validH)
    {
        float scaledSigma = sigma / MathF.Max(sourceScale, 1);
        int width = sourceRect.Width, height = sourceRect.Height;
        int taps = BlurTaps(MathF.Max(scaledSigma, 0.25f), _taps);
        int horizontal = AcquireTarget(width, height);
        Blur(_pool[horizontal], width, height, input, width, height, 0, 0, 1, 0, taps, zeroOutside);
        int vertical = AcquireTarget(width, height);
        Blur(_pool[vertical], width, height, _pool[horizontal], width, height, 0, 0, 0, 1, taps, zeroOutside);

        outX = sourceRect.X;
        outY = sourceRect.Y;
        outScale = sourceScale;
        validW = width;
        validH = height;
        return vertical;
    }

    /// <summary><c>downsample_fragment</c> over a valid rectangle of a target.</summary>
    private static void Downsample(Target destination, int destW, int destH, Target source, int srcW, int srcH,
        float offsetX, float offsetY, float scale, int tapCount, bool zeroOutside)
    {
        int taps = Math.Max(tapCount, 1);
        float first = 1 - taps;
        for (int y = 0; y < destH; y++)
        {
            for (int x = 0; x < destW; x++)
            {
                float cx = (x + 0.5f) * scale + offsetX, cy = (y + 0.5f) * scale + offsetY;
                Rgba sum;
                if (taps == 1 && scale == 1)
                {
                    sum = source.Sample(cx, cy, srcW, srcH, zeroOutside);
                }
                else
                {
                    sum = default;
                    for (int j = 0; j < taps; j++)
                    {
                        for (int i = 0; i < taps; i++)
                            sum += source.Sample(cx + first + 2 * i, cy + first + 2 * j, srcW, srcH, zeroOutside);
                    }

                    sum *= 1f / (taps * taps);
                }

                destination.Store(x, y, sum);
            }
        }
    }

    /// <summary><c>blur_fragment</c> over a valid rectangle of a target.</summary>
    private void Blur(Target destination, int destW, int destH, Target source, int srcW, int srcH,
        float offsetX, float offsetY, float directionX, float directionY, int tapCount, bool zeroOutside)
    {
        float[] taps = _taps;
        for (int y = 0; y < destH; y++)
        {
            for (int x = 0; x < destW; x++)
            {
                float cx = x + 0.5f + offsetX, cy = y + 0.5f + offsetY;
                Rgba sum = source.Sample(cx, cy, srcW, srcH, zeroOutside) * taps[1];
                for (int i = 1; i < tapCount; i++)
                {
                    float ox = directionX * taps[i * 2], oy = directionY * taps[i * 2];
                    sum += (source.Sample(cx + ox, cy + oy, srcW, srcH, zeroOutside) +
                            source.Sample(cx - ox, cy - oy, srcW, srcH, zeroOutside)) * taps[i * 2 + 1];
                }

                destination.Store(x, y, sum);
            }
        }
    }

    /// <summary>
    /// The taps of a Gaussian of standard deviation <paramref name="sigma"/> in texels, as
    /// <c>MetalRenderer.BlurTaps</c> computes them: offset and weight per tap, the centre first.
    /// </summary>
    private static int BlurTaps(float sigma, float[] taps)
    {
        int radius = Math.Min((int)MathF.Ceiling(3 * sigma), 2 * (MaxBlurTaps - 1));
        float twoSigmaSquared = 2 * sigma * sigma;
        float total = 1;
        for (int i = 1; i <= radius; i++)
            total += 2 * MathF.Exp(-i * i / twoSigmaSquared);

        taps[0] = 0;
        taps[1] = 1 / total;
        int count = 1;
        for (int i = 1; i <= radius; i += 2)
        {
            float a = MathF.Exp(-i * i / twoSigmaSquared) / total;
            float b = i + 1 <= radius ? MathF.Exp(-(i + 1) * (i + 1) / twoSigmaSquared) / total : 0;
            taps[count * 2] = (i * a + (i + 1) * b) / (a + b);
            taps[count * 2 + 1] = a + b;
            count++;
        }

        return count;
    }

    private int AcquireTarget(int width, int height)
    {
        width = Math.Min(MaxTextureSize, (width + TargetGranularity - 1) / TargetGranularity * TargetGranularity);
        height = Math.Min(MaxTextureSize, (height + TargetGranularity - 1) / TargetGranularity * TargetGranularity);
        for (int i = 0; i < _poolCount; i++)
        {
            Target candidate = _pool[i];
            if (!candidate.InUse && candidate.Width == width && candidate.Height == height)
            {
                candidate.InUse = true;
                return i;
            }
        }

        var target = new Target { InUse = true };
        target.Ensure(width, height);
        if (_poolCount == _pool.Length)
            Array.Resize(ref _pool, _pool.Length * 2);
        _pool[_poolCount] = target;
        return _poolCount++;
    }

    private void ReleaseTargets()
    {
        for (int i = 0; i < _poolCount; i++)
            _pool[i].InUse = false;
    }

    private static void CheckRange(Batch batch, int count)
    {
        if (batch.Start < 0 || batch.Start > count - batch.Count)
            throw new InvalidOperationException("A batch refers to primitives the scene does not have.");
    }

    /// <summary>
    /// Replaces every texture with ones that share their storage with the caller: <see cref="TestRenderer"/> keeps the
    /// textures of a window and lends them for a capture, so that textures exist once and the renderer is created only
    /// when something is captured. Ids are the caller's; textures created afterwards through
    /// <see cref="CreateTexture(PixelSize, TextureFormat)"/> must not be mixed with these.
    /// </summary>
    internal void ShareTextures(Dictionary<uint, TextureContents> textures)
    {
        uint highest = 0;
        foreach (uint id in textures.Keys)
            highest = Math.Max(highest, id);
        if (_textures.Length <= highest)
            Array.Resize(ref _textures, (int)highest + 1);
        Array.Clear(_textures);
        _textureSlots = (int)highest + 1;
        _freeTextureIdCount = 0;
        _liveTextures = textures.Count;
        foreach (KeyValuePair<uint, TextureContents> texture in textures)
        {
            _textures[texture.Key] = new TextureEntry
            {
                Data = texture.Value.Pixels,
                Width = texture.Value.Size.Width,
                Height = texture.Value.Size.Height,
                BytesPerTexel = texture.Value.Format == TextureFormat.Alpha8 ? 1 : 4,
                Live = true,
                IsExternal = texture.Value.IsExternal,
                IsVideo = texture.Value.IsVideo,
                VideoFormat = texture.Value.VideoFormat,
                Surface = texture.Value.Surface,
                Stride = texture.Value.Stride,
                Bgra = texture.Value.Bgra,
            };
        }
    }

    private bool TryLookUp(TextureId id, out TextureEntry texture)
    {
        if (id.Value != 0 && id.Value < (uint)_textureSlots && _textures[id.Value].Live)
        {
            texture = _textures[id.Value];
            return true;
        }

        texture = default;
        return false;
    }

    private ref TextureEntry GetTexture(TextureId id)
    {
        if (id.Value == 0 || id.Value >= (uint)_textureSlots || !_textures[id.Value].Live)
            throw new ArgumentException("Unknown texture.", nameof(id));
        return ref _textures[id.Value];
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);

    // ---- Storage -------------------------------------------------------------------------------------

    private struct TextureEntry
    {
        public byte[] Data;
        public int Width;
        public int Height;
        public int BytesPerTexel;
        public bool Live;
        public bool IsExternal;
        public bool IsVideo;
        public VideoPixelFormat VideoFormat;

        /// <summary>An external surface's first row (<see cref="ExternalTextureKind.SoftwarePixels"/>), read where it is; 0 when the texels are <see cref="Data"/>.</summary>
        public nint Surface;

        /// <summary>Bytes from one of <see cref="Surface"/>'s rows to the next.</summary>
        public int Stride;

        /// <summary>Whether <see cref="Surface"/>'s texels are BGRA rather than RGBA.</summary>
        public bool Bgra;

        /// <summary>Points an external texture at the surface a descriptor names, as a GPU renderer opens a shared one.</summary>
        public void Bind(in ExternalTextureDescriptor descriptor)
        {
            if (descriptor.IsYuv)
            {
                // Converted now, as a GPU renderer's pass converts a written surface; the picture is Data.
                VideoConversion.Surface(in descriptor, ref Data);
                Surface = 0;
                Width = descriptor.Width;
                Height = descriptor.Height;
                return;
            }

            int stride = descriptor.Stride == 0 ? descriptor.Width * 4 : descriptor.Stride;
            if (stride < descriptor.Width * 4)
                throw new ArgumentException("A surface's rows are at least four bytes a texel apart.", nameof(descriptor));
            Surface = descriptor.Handle;
            Stride = stride;
            Bgra = descriptor.PixelFormat == ExternalTexturePixelFormat.Bgra8Unorm;
            Width = descriptor.Width;
            Height = descriptor.Height;
        }

        /// <summary>The first channel of a texel, normalised (a mask's coverage).</summary>
        public readonly float Read1(int x, int y) => Data[(y * Width + x) * BytesPerTexel] * (1f / 255);

        public readonly unsafe Rgba Read4(int x, int y)
        {
            const float s = 1f / 255;
            if (Surface != 0)
            {
                byte* texel = (byte*)Surface + ((nint)y * Stride) + (x * 4);
                return Bgra
                    ? new Rgba(texel[2] * s, texel[1] * s, texel[0] * s, texel[3] * s)
                    : new Rgba(texel[0] * s, texel[1] * s, texel[2] * s, texel[3] * s);
            }

            int i = (y * Width + x) * 4;
            return new Rgba(Data[i] * s, Data[i + 1] * s, Data[i + 2] * s, Data[i + 3] * s);
        }

        /// <summary>A bilinear sample of the first channel at a position in texels, clamped to the edge.</summary>
        public readonly float Sample1(float u, float v)
        {
            float fx = u - 0.5f, fy = v - 0.5f;
            float x0f = MathF.Floor(fx), y0f = MathF.Floor(fy);
            float tx = fx - x0f, ty = fy - y0f;
            int x0 = Math.Clamp((int)x0f, 0, Width - 1), x1 = Math.Clamp((int)x0f + 1, 0, Width - 1);
            int y0 = Math.Clamp((int)y0f, 0, Height - 1), y1 = Math.Clamp((int)y0f + 1, 0, Height - 1);
            float top = Read1(x0, y0) + (Read1(x1, y0) - Read1(x0, y0)) * tx;
            float bottom = Read1(x0, y1) + (Read1(x1, y1) - Read1(x0, y1)) * tx;
            return top + (bottom - top) * ty;
        }

        /// <summary>A bilinear sample at a position in texels, clamped to the edge.</summary>
        public readonly Rgba Sample4(float u, float v)
        {
            float fx = u - 0.5f, fy = v - 0.5f;
            float x0f = MathF.Floor(fx), y0f = MathF.Floor(fy);
            float tx = fx - x0f, ty = fy - y0f;
            int x0 = Math.Clamp((int)x0f, 0, Width - 1), x1 = Math.Clamp((int)x0f + 1, 0, Width - 1);
            int y0 = Math.Clamp((int)y0f, 0, Height - 1), y1 = Math.Clamp((int)y0f + 1, 0, Height - 1);
            Rgba top = Rgba.Mix(Read4(x0, y0), Read4(x1, y0), tx);
            Rgba bottom = Rgba.Mix(Read4(x0, y1), Read4(x1, y1), tx);
            return Rgba.Mix(top, bottom, ty);
        }
    }

    /// <summary>An 8-bit RGBA render target, premultiplied, reused across frames.</summary>
    private sealed class Target
    {
        public byte[] Pixels = [];
        public int Width;
        public int Height;
        public bool InUse;

        public void Ensure(int width, int height)
        {
            if (Pixels.Length < width * height * 4)
                Pixels = new byte[width * height * 4];
            Width = width;
            Height = height;
        }

        /// <summary>Sets a rectangle of the target to a colour.</summary>
        public void Clear(PxRect rect, Rgba color)
        {
            byte r = Quantise(color.R), g = Quantise(color.G), b = Quantise(color.B), a = Quantise(color.A);
            for (int y = rect.Y; y < rect.Y + rect.Height; y++)
            {
                Span<byte> row = Pixels.AsSpan((y * Width + rect.X) * 4, rect.Width * 4);
                for (int i = 0; i < row.Length; i += 4)
                {
                    row[i] = r;
                    row[i + 1] = g;
                    row[i + 2] = b;
                    row[i + 3] = a;
                }
            }
        }

        public void Clear(int width, int height, Rgba color)
        {
            byte r = Quantise(color.R), g = Quantise(color.G), b = Quantise(color.B), a = Quantise(color.A);
            Span<byte> pixels = Pixels.AsSpan(0, width * height * 4);
            if ((r | g | b | a) == 0)
            {
                pixels.Clear();
                return;
            }

            for (int i = 0; i < pixels.Length; i += 4)
            {
                pixels[i] = r;
                pixels[i + 1] = g;
                pixels[i + 2] = b;
                pixels[i + 3] = a;
            }
        }

        /// <summary>Blends a premultiplied colour over a pixel: <c>One, OneMinusSourceAlpha</c>, then stores it in 8 bits.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Blend(int x, int y, Rgba source)
        {
            int i = (y * Width + x) * 4;
            byte[] p = Pixels;
            const float s = 1f / 255;
            float keep = 1 - source.A;
            p[i] = Quantise(source.R + p[i] * s * keep);
            p[i + 1] = Quantise(source.G + p[i + 1] * s * keep);
            p[i + 2] = Quantise(source.B + p[i + 2] * s * keep);
            p[i + 3] = Quantise(source.A + p[i + 3] * s * keep);
        }

        public void Store(int x, int y, Rgba value)
        {
            int i = (y * Width + x) * 4;
            Pixels[i] = Quantise(value.R);
            Pixels[i + 1] = Quantise(value.G);
            Pixels[i + 2] = Quantise(value.B);
            Pixels[i + 3] = Quantise(value.A);
        }

        public Rgba Read(int x, int y)
        {
            int i = (y * Width + x) * 4;
            const float s = 1f / 255;
            return new Rgba(Pixels[i] * s, Pixels[i + 1] * s, Pixels[i + 2] * s, Pixels[i + 3] * s);
        }

        /// <summary>A bilinear sample at a position in texels, clamped or zeroed outside the valid rectangle.</summary>
        public Rgba Sample(float u, float v, int validWidth, int validHeight, bool zeroOutside = false)
        {
            float fx = u - 0.5f, fy = v - 0.5f;
            int x0i = (int)MathF.Floor(fx), y0i = (int)MathF.Floor(fy);
            float tx = fx - x0i, ty = fy - y0i;
            if (zeroOutside)
            {
                Rgba c00 = ReadOrZero(x0i, y0i, validWidth, validHeight);
                Rgba c10 = ReadOrZero(x0i + 1, y0i, validWidth, validHeight);
                Rgba c01 = ReadOrZero(x0i, y0i + 1, validWidth, validHeight);
                Rgba c11 = ReadOrZero(x0i + 1, y0i + 1, validWidth, validHeight);
                return Rgba.Mix(Rgba.Mix(c00, c10, tx), Rgba.Mix(c01, c11, tx), ty);
            }

            int maxX = Math.Max(validWidth - 1, 0), maxY = Math.Max(validHeight - 1, 0);
            int x0 = Math.Clamp(x0i, 0, maxX), x1 = Math.Clamp(x0i + 1, 0, maxX);
            int y0 = Math.Clamp(y0i, 0, maxY), y1 = Math.Clamp(y0i + 1, 0, maxY);
            Rgba top = Rgba.Mix(Read(x0, y0), Read(x1, y0), tx);
            Rgba bottom = Rgba.Mix(Read(x0, y1), Read(x1, y1), tx);
            return Rgba.Mix(top, bottom, ty);
        }

        private Rgba ReadOrZero(int x, int y, int validWidth, int validHeight) =>
            (uint)x < (uint)validWidth && (uint)y < (uint)validHeight ? Read(x, y) : default;

        /// <summary>A bilinear sample at a position in texels, clamped to the edge of the whole target.</summary>
        public Rgba Sample(float u, float v) => Sample(u, v, Width, Height);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static byte Quantise(float value) => (byte)(Shading.Saturate(value) * 255 + 0.5f);
    }

    /// <summary>A rectangle of whole device pixels.</summary>
    private readonly struct PxRect(int x, int y, int width, int height)
    {
        public int X { get; } = x;

        public int Y { get; } = y;

        public int Width { get; } = width;

        public int Height { get; } = height;

        public bool IsEmpty => Width <= 0 || Height <= 0;

        public static PxRect Cover(Rect rect)
        {
            if (rect.IsEmpty)
                return default;
            float left = MathF.Max(MathF.Floor(rect.X), -1e7f), top = MathF.Max(MathF.Floor(rect.Y), -1e7f);
            float right = MathF.Min(MathF.Ceiling(rect.Right), 1e7f), bottom = MathF.Min(MathF.Ceiling(rect.Bottom), 1e7f);
            return new PxRect((int)left, (int)top, (int)(right - left), (int)(bottom - top));
        }

        public PxRect Intersect(PxRect other)
        {
            int left = Math.Max(X, other.X), top = Math.Max(Y, other.Y);
            int right = Math.Min(X + Width, other.X + other.Width), bottom = Math.Min(Y + Height, other.Y + other.Height);
            return right > left && bottom > top ? new PxRect(left, top, right - left, bottom - top) : default;
        }

        public PxRect Inflate(int amount) => new(X - amount, Y - amount, Width + 2 * amount, Height + 2 * amount);
    }
}
