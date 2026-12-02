using System.Runtime.CompilerServices;
using Fuju.Graphics;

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
public sealed class SoftwareRenderer : IRenderer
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
    public bool SupportsExternalTexture(ExternalTextureKind kind) => kind == ExternalTextureKind.SoftwarePixels;

    /// <inheritdoc />
    public TextureId ImportExternalTexture(in ExternalTextureDescriptor descriptor)
    {
        ThrowIfDisposed();
        if (!descriptor.IsValid)
            throw new ArgumentException("External texture descriptor must specify a valid handle and positive dimensions.", nameof(descriptor));
        if (!SupportsExternalTexture(descriptor.Kind))
            throw new NotSupportedException("Unsupported external texture kind for software renderer.");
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

        _textures[id] = new TextureEntry
        {
            Data = new byte[descriptor.Width * descriptor.Height * 4],
            Width = descriptor.Width,
            Height = descriptor.Height,
            BytesPerTexel = 4,
            Live = true,
            IsExternal = true,
        };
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
        if (descriptor.Width > MaxTextureSize || descriptor.Height > MaxTextureSize)
            throw new ArgumentOutOfRangeException(nameof(descriptor), "Texture dimensions exceed MaxTextureSize.");

        ref TextureEntry entry = ref GetTexture(texture);
        if (!entry.IsExternal)
            throw new InvalidOperationException("Only external textures can be replaced via ReplaceExternalTexture.");

        entry.Data = new byte[descriptor.Width * descriptor.Height * 4];
        entry.Width = descriptor.Width;
        entry.Height = descriptor.Height;
        entry.BytesPerTexel = 4;
        entry.Live = true;
        entry.IsExternal = true;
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
        if (!scene.PathFills.IsEmpty)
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

        var pass = new Pass(target, rect.X, rect.Y, width, height, rect, scissor);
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
    private readonly struct Pass(Target target, float originX, float originY, int width, int height, PxRect rect, PxRect scissor)
    {
        public readonly Target Target = target;
        public readonly float OriginX = originX;
        public readonly float OriginY = originY;
        public readonly int Width = width;
        public readonly int Height = height;
        public readonly PxRect Rect = rect;
        public readonly PxRect Scissor = scissor;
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
        Quad quad = Mapped(source, clip.Transform);

        float loX = quad.Bounds.X, loY = quad.Bounds.Y;
        float hiX = quad.Bounds.X + quad.Bounds.Width, hiY = quad.Bounds.Y + quad.Bounds.Height;
        bool shaped = Shading.HasRadii(quad.CornerRadii) || quad.BorderWidths.Left != 0 || quad.BorderWidths.Top != 0
            || quad.BorderWidths.Right != 0 || quad.BorderWidths.Bottom != 0;
        bool aligned = MathF.Floor(loX) == loX && MathF.Floor(loY) == loY && MathF.Floor(hiX) == hiX && MathF.Floor(hiY) == hiY;
        bool roundedClip = Shading.HasRadii(clip.CornerRadii);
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
                    color *= Shading.ClipCoverage(px, py, clip);
                pass.Target.Blend(x, y, color);
            }
        }
    }

    private static void DrawMonoSprite(in Pass pass, in MonoSprite sprite, ReadOnlySpan<ClipRect> clips, in TextureEntry texture)
    {
        uint clipIndex = CheckedClip(sprite.Clip, clips.Length);
        ref readonly ClipRect clip = ref clips[(int)clipIndex];
        Rect b = Map(clip.Transform, sprite.Bounds);
        if (!Cover(pass, b.X, b.Y, b.X + b.Width, b.Y + b.Height, clip.Bounds, out int x0, out int y0, out int x1, out int y1))
            return;
        bool rounded = clipIndex != 0 && Shading.HasRadii(clip.CornerRadii);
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
                float alpha = sprite.Color.A * coverage;
                if (rounded)
                    alpha *= Shading.ClipCoverage(px, py, clip);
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

    private static ReadOnlySpan<int> SampleX => [96, 224, 32, 160];

    private static ReadOnlySpan<int> SampleY => [32, 96, 160, 224];

    private readonly PathCoverageLayout _pathLayout = new();
    private int[] _winding = [];
    private byte[] _sampleCoverage = [];
    private byte[] _pathCoverage = [];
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
    }

    private void DrawPath(in Pass pass, in PathFill path, int index, Scene scene)
    {
        ReadOnlySpan<ClipRect> clips = scene.Clips;
        uint clipIndex = CheckedClip(path.Clip, clips.Length);
        ref readonly ClipRect clip = ref clips[(int)clipIndex];
        Rect b = Map(clip.Transform, path.Bounds);
        // Every pixel the mapped bounds touch: a sample of a pixel whose centre lies outside them may be inside the path.
        if (!Cover(pass, MathF.Floor(b.X), MathF.Floor(b.Y), MathF.Ceiling(b.X + b.Width), MathF.Ceiling(b.Y + b.Height), clip.Bounds,
            out int x0, out int y0, out int x1, out int y1))
            return;

        Point offset = index < _pathLayout.PathCount ? _pathLayout.Offsets[index] : default;
        int layer = index < _pathLayout.PathCount ? _pathLayout.Layers[index] : 0;
        bool rounded = clipIndex != 0 && Shading.HasRadii(clip.CornerRadii);
        int lastX = _pathCoverageWidth - 1, lastY = _pathCoverageHeight - 1;
        for (int y = y0; y < y1; y++)
        {
            float py = pass.OriginY + y + 0.5f;
            int texelY = layer * _pathCoverageHeight + (int)Math.Clamp(MathF.Floor(py + offset.Y), 0, lastY);
            for (int x = x0; x < x1; x++)
            {
                float px = pass.OriginX + x + 0.5f;
                int texelX = (int)Math.Clamp(MathF.Floor(px + offset.X), 0, lastX);
                float alpha = path.Color.A * (_pathCoverage[texelY * _pathCoverageWidth + texelX] / 255f);
                if (alpha == 0)
                    continue;
                if (rounded)
                    alpha *= Shading.ClipCoverage(px, py, clip);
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
        ReadOnlySpan<int> sampleX = SampleX, sampleY = SampleY;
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
        bool rounded = clipIndex != 0 && Shading.HasRadii(clip.CornerRadii);
        for (int y = y0; y < y1; y++)
        {
            float py = pass.OriginY + y + 0.5f;
            for (int x = x0; x < x1; x++)
            {
                float px = pass.OriginX + x + 0.5f;
                float alpha = Shading.ShadowAlpha(px, py, shadow);
                if (rounded)
                    alpha *= Shading.ClipCoverage(px, py, clip);
                pass.Target.Blend(x, y, new Rgba(shadow.Color.R * alpha, shadow.Color.G * alpha, shadow.Color.B * alpha, alpha));
            }
        }
    }

    private static void DrawUnderline(in Pass pass, in Underline source, ReadOnlySpan<ClipRect> clips)
    {
        uint clipIndex = CheckedClip(source.Clip, clips.Length);
        ref readonly ClipRect clip = ref clips[(int)clipIndex];
        Underline underline = Mapped(source, clip.Transform);
        Rect b = underline.Bounds;
        if (!Cover(pass, b.X, b.Y, b.X + b.Width, b.Y + b.Height, clip.Bounds, out int x0, out int y0, out int x1, out int y1))
            return;
        bool rounded = clipIndex != 0 && Shading.HasRadii(clip.CornerRadii);
        for (int y = y0; y < y1; y++)
        {
            float py = pass.OriginY + y + 0.5f;
            for (int x = x0; x < x1; x++)
            {
                float px = pass.OriginX + x + 0.5f;
                float alpha = Shading.UnderlineAlpha(px, py, underline);
                if (rounded)
                    alpha *= Shading.ClipCoverage(px, py, clip);
                pass.Target.Blend(x, y, new Rgba(underline.Color.R * alpha, underline.Color.G * alpha, underline.Color.B * alpha, alpha));
            }
        }
    }

    private static void DrawPolySprite(in Pass pass, in PolySprite source, ReadOnlySpan<ClipRect> clips, in TextureEntry texture)
    {
        uint clipIndex = CheckedClip(source.Clip, clips.Length);
        ref readonly ClipRect clip = ref clips[(int)clipIndex];
        PolySprite sprite = source;
        if (!clip.Transform.IsIdentity)
        {
            sprite.Bounds = Map(clip.Transform, source.Bounds);
            sprite.CornerRadii = source.CornerRadii.Scale(clip.Transform.Scale);
        }

        Rect b = sprite.Bounds;
        if (!Cover(pass, b.X, b.Y, b.X + b.Width, b.Y + b.Height, clip.Bounds, out int x0, out int y0, out int x1, out int y1))
            return;
        bool rounded = clipIndex != 0 && Shading.HasRadii(clip.CornerRadii);
        bool shaped = Shading.HasRadii(sprite.CornerRadii);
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
            for (int x = x0; x < x1; x++)
            {
                float px = pass.OriginX + x + 0.5f;
                float tx = sprite.Source.X + (px - b.X) * scaleX;
                Rgba texel = sprite.Nearest != 0
                    ? texture.Read4((int)Math.Clamp(MathF.Floor(tx), firstX, lastX), (int)Math.Clamp(MathF.Floor(ty), firstY, lastY))
                    : texture.Sample4(Math.Clamp(tx, loX, hiX), Math.Clamp(ty, loY, hiY));
                float coverage = sprite.Tint.A;
                if (shaped)
                    coverage *= Shading.Saturate(Shading.AntialiasThreshold - Shading.RoundedRectSdf(px, py, sprite.Bounds, sprite.CornerRadii));
                if (rounded)
                    coverage *= Shading.ClipCoverage(px, py, clip);
                pass.Target.Blend(x, y, new Rgba(texel.R * sprite.Tint.R * coverage, texel.G * sprite.Tint.G * coverage, texel.B * sprite.Tint.B * coverage, texel.A * coverage));
            }
        }
    }

    // ---- Layers --------------------------------------------------------------------------------------

    private void DrawComposite(in Pass pass, int index, Scene scene)
    {
        ref readonly LayerComposite composite = ref scene.LayerComposites[index];
        int source = (int)composite.Source;
        int layerTarget = source < _layerTargets.Length && source < scene.Layers.Length ? _layerTargets[source] : -1;
        PxRect content = layerTarget >= 0 ? _layerRects[source] : default;
        bool backdrop = (composite.Flags & LayerComposite.BackdropFlag) != 0 && composite.BackdropSigma > 0;
        if (content.IsEmpty && !backdrop)
            return;

        ReadOnlySpan<ClipRect> clips = scene.Clips;
        Target? blurred = null;
        float backdropX = 0, backdropY = 0, backdropScale = 1;
        if (backdrop)
        {
            Rect clipBounds = composite.Clip < (uint)clips.Length ? clips[(int)composite.Clip].Bounds : clips[0].Bounds;
            int blur = BlurBackdrop(pass, composite, clipBounds, out backdropX, out backdropY, out backdropScale);
            if (blur >= 0)
                blurred = _pool[blur];
            if (blurred is null && content.IsEmpty)
                return;
        }

        uint clipIndex = CheckedClip(composite.Clip, clips.Length);
        ref readonly ClipRect clip = ref clips[(int)clipIndex];
        Rect b = composite.Bounds;
        bool shape = (composite.Flags & LayerComposite.ShapeFlag) != 0;
        float grow = shape ? 1 : 0;
        if (!Cover(pass, b.X - grow, b.Y - grow, b.X + b.Width + grow, b.Y + b.Height + grow, clip.Bounds, out int x0, out int y0, out int x1, out int y1))
            return;
        bool rounded = clipIndex != 0 && Shading.HasRadii(clip.CornerRadii);
        bool flagBackdrop = (composite.Flags & LayerComposite.BackdropFlag) != 0;
        Target? layer = layerTarget >= 0 ? _pool[layerTarget] : null;

        for (int y = y0; y < y1; y++)
        {
            float py = pass.OriginY + y + 0.5f;
            for (int x = x0; x < x1; x++)
            {
                float px = pass.OriginX + x + 0.5f;
                Rgba color = default;
                float localX = px - content.X, localY = py - content.Y;
                if (layer is not null && localX >= 0 && localY >= 0 && localX < content.Width && localY < content.Height)
                    color = layer.Read((int)localX, (int)localY);

                if (flagBackdrop)
                {
                    // Without a blurred backdrop the shader samples an empty placeholder texture.
                    if (blurred is not null)
                    {
                        Rgba sample = blurred.Sample((px - backdropX) / backdropScale, (py - backdropY) / backdropScale);
                        color += sample * (1 - color.A);
                    }
                }

                float coverage = composite.Opacity;
                if (shape)
                    coverage *= Shading.Saturate(Shading.AntialiasThreshold - Shading.RoundedRectSdf(px, py, composite.Bounds, composite.CornerRadii));
                if (rounded)
                    coverage *= Shading.ClipCoverage(px, py, clip);
                pass.Target.Blend(x, y, color * coverage);
            }
        }
    }

    /// <summary>
    /// Blurs the part of a pass's target that a backdrop-blurring composite reads, as
    /// <c>MetalRenderer.EncodeBackdrop</c> does. Returns the pooled target holding the result, or -1.
    /// </summary>
    private int BlurBackdrop(in Pass pass, in LayerComposite composite, Rect clipBounds, out float backdropX, out float backdropY, out float backdropScale)
    {
        backdropX = backdropY = 0;
        backdropScale = 1;
        PxRect sourceRect = pass.Rect;
        PxRect region = PxRect.Cover(composite.Bounds).Inflate(1)
            .Intersect(sourceRect)
            .Intersect(PxRect.Cover(clipBounds));
        if (region.IsEmpty)
            return -1;

        float sigma = composite.BackdropSigma;
        int factor = sigma <= 8 ? 1 : sigma <= 16 ? 2 : sigma <= 32 ? 4 : 8;
        float reduced = factor == 1 ? sigma : MathF.Sqrt(MathF.Max(sigma * sigma - factor * factor * 0.25f, 0.25f)) / factor;
        int margin = (int)MathF.Ceiling(3 * sigma) + factor;
        PxRect extent = region.Inflate(margin);
        int width = (extent.Width + factor - 1) / factor;
        int height = (extent.Height + factor - 1) / factor;

        Target input = pass.Target;
        float offsetX = extent.X - sourceRect.X;
        float offsetY = extent.Y - sourceRect.Y;
        if (factor > 1)
        {
            int down = AcquireTarget(width, height);
            Downsample(_pool[down], input, offsetX, offsetY, factor, factor / 2);
            input = _pool[down];
            offsetX = offsetY = 0;
        }

        int taps = BlurTaps(reduced, _taps);
        int horizontal = AcquireTarget(width, height);
        Blur(_pool[horizontal], input, offsetX, offsetY, 1, 0, taps);
        int vertical = AcquireTarget(width, height);
        Blur(_pool[vertical], _pool[horizontal], 0, 0, 0, 1, taps);

        backdropX = extent.X;
        backdropY = extent.Y;
        backdropScale = factor;
        return vertical;
    }

    /// <summary><c>downsample_fragment</c> over the whole of a target.</summary>
    private static void Downsample(Target destination, Target source, float offsetX, float offsetY, float scale, int tapCount)
    {
        int taps = Math.Max(tapCount, 1);
        float first = 1 - taps;
        for (int y = 0; y < destination.Height; y++)
        {
            for (int x = 0; x < destination.Width; x++)
            {
                float cx = (x + 0.5f) * scale + offsetX, cy = (y + 0.5f) * scale + offsetY;
                Rgba sum;
                if (taps == 1 && scale == 1)
                {
                    sum = source.Sample(cx, cy);
                }
                else
                {
                    sum = default;
                    for (int j = 0; j < taps; j++)
                    {
                        for (int i = 0; i < taps; i++)
                            sum += source.Sample(cx + first + 2 * i, cy + first + 2 * j);
                    }

                    sum *= 1f / (taps * taps);
                }

                destination.Store(x, y, sum);
            }
        }
    }

    /// <summary><c>blur_fragment</c> over the whole of a target.</summary>
    private void Blur(Target destination, Target source, float offsetX, float offsetY, float directionX, float directionY, int tapCount)
    {
        float[] taps = _taps;
        for (int y = 0; y < destination.Height; y++)
        {
            for (int x = 0; x < destination.Width; x++)
            {
                float cx = x + 0.5f + offsetX, cy = y + 0.5f + offsetY;
                Rgba sum = source.Sample(cx, cy) * taps[1];
                for (int i = 1; i < tapCount; i++)
                {
                    float ox = directionX * taps[i * 2], oy = directionY * taps[i * 2];
                    sum += (source.Sample(cx + ox, cy + oy) + source.Sample(cx - ox, cy - oy)) * taps[i * 2 + 1];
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

        /// <summary>The first channel of a texel, normalised (a mask's coverage).</summary>
        public readonly float Read1(int x, int y) => Data[(y * Width + x) * BytesPerTexel] * (1f / 255);

        public readonly Rgba Read4(int x, int y)
        {
            int i = (y * Width + x) * 4;
            const float s = 1f / 255;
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

        /// <summary>A bilinear sample at a position in texels, clamped to the edge of the whole target.</summary>
        public Rgba Sample(float u, float v)
        {
            float fx = u - 0.5f, fy = v - 0.5f;
            float x0f = MathF.Floor(fx), y0f = MathF.Floor(fy);
            float tx = fx - x0f, ty = fy - y0f;
            int x0 = Math.Clamp((int)x0f, 0, Width - 1), x1 = Math.Clamp((int)x0f + 1, 0, Width - 1);
            int y0 = Math.Clamp((int)y0f, 0, Height - 1), y1 = Math.Clamp((int)y0f + 1, 0, Height - 1);
            Rgba top = Rgba.Mix(Read(x0, y0), Read(x1, y0), tx);
            Rgba bottom = Rgba.Mix(Read(x0, y1), Read(x1, y1), tx);
            return Rgba.Mix(top, bottom, ty);
        }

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
