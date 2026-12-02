using System.Runtime.InteropServices;
using Fuju.Apple.Interop;
using Fuju.Graphics;

namespace Fuju.Apple.Metal;

/// <summary>
/// The Metal implementation of <see cref="IRenderer"/>, shared by macOS and iOS.
/// </summary>
/// <remarks>
/// <para>
/// A renderer either draws into a <c>CAMetalLayer</c> it is given by the platform layer, or, when
/// created with <see cref="CreateOffscreen()"/>, only into offscreen targets through
/// <see cref="RenderToPixels"/>. It depends on Metal and QuartzCore only, never on AppKit or UIKit.
/// </para>
/// <para>
/// Each frame copies the scene's quads, sprites and clip table into one shared buffer and issues one
/// instanced draw per batch. Up to three frames are in flight; each has its own buffers, which grow
/// as needed and are reused, so after warm-up a frame allocates neither managed memory nor Metal
/// buffers. Texture updates are staged in the same per-frame memory and copied on the GPU timeline
/// at the start of the next frame, so they never race with a frame that is still reading the texture.
/// </para>
/// <para>
/// A scene without layers is drawn in one render pass, as it always was. With layers, each layer is
/// drawn first, from the last to the first, into a texture of its own covering its content (clamped to
/// the target it is composited into), and then composited into its parent by its
/// <see cref="LayerComposite"/>. A composite that blurs its backdrop ends the pass it is drawn in,
/// blurs the region it needs from that pass's target (downsampled first for large blurs), and resumes
/// the pass. Offscreen targets come from a pool, sized in steps of 64 pixels and released after some
/// frames without use, so a steady scene allocates nothing.
/// </para>
/// <para>
/// <b>Drawing only what changed.</b> A window's frame is drawn straight into the drawable the layer gives. The layer
/// reuses a few drawables whose textures keep what was drawn into them, so the renderer remembers which frame each texture
/// holds and, for a frame that comes with its damage (<see cref="Render(Scene, Color, FrameDamage)"/>), draws in place
/// only what changed since then: one pass that loads the texture, each rectangle under a scissor rectangle, cleared by a
/// fill without blending, in the coordinates of a whole frame, so the pixels are exactly a whole frame's. A texture not
/// seen since the drawable size changed is drawn whole, and an unchanged frame is not drawn or presented. The layer is not
/// framebuffer-only, so that a backdrop blur can read the drawable.
/// </para>
/// <para>All members must be called on the UI thread.</para>
/// </remarks>
public sealed unsafe partial class MetalRenderer : IRenderer
{
    private static class Sel
    {
        internal static readonly nint NextDrawable = ObjC.Sel("nextDrawable"u8);
        internal static readonly nint Texture = ObjC.Sel("texture"u8);
        internal static readonly nint Present = ObjC.Sel("present"u8);
        internal static readonly nint CommandBuffer = ObjC.Sel("commandBuffer"u8);
        internal static readonly nint RenderPassDescriptor = ObjC.Sel("renderPassDescriptor"u8);
        internal static readonly nint SetTexture = ObjC.Sel("setTexture:"u8);
        internal static readonly nint SetLoadAction = ObjC.Sel("setLoadAction:"u8);
        internal static readonly nint SetStoreAction = ObjC.Sel("setStoreAction:"u8);
        internal static readonly nint SetClearColor = ObjC.Sel("setClearColor:"u8);
        internal static readonly nint RenderCommandEncoderWithDescriptor = ObjC.Sel("renderCommandEncoderWithDescriptor:"u8);
        internal static readonly nint BlitCommandEncoder = ObjC.Sel("blitCommandEncoder"u8);
        internal static readonly nint SetRenderPipelineState = ObjC.Sel("setRenderPipelineState:"u8);
        internal static readonly nint SetVertexBytesLengthAtIndex = ObjC.Sel("setVertexBytes:length:atIndex:"u8);
        internal static readonly nint SetVertexBufferOffsetAtIndex = ObjC.Sel("setVertexBuffer:offset:atIndex:"u8);
        internal static readonly nint SetFragmentBufferOffsetAtIndex = ObjC.Sel("setFragmentBuffer:offset:atIndex:"u8);
        internal static readonly nint SetVertexBufferOffset = ObjC.Sel("setVertexBufferOffset:atIndex:"u8);
        internal static readonly nint SetFragmentBufferOffset = ObjC.Sel("setFragmentBufferOffset:atIndex:"u8);
        internal static readonly nint SetFragmentTextureAtIndex = ObjC.Sel("setFragmentTexture:atIndex:"u8);
        internal static readonly nint DrawPrimitives = ObjC.Sel("drawPrimitives:vertexStart:vertexCount:instanceCount:"u8);
        internal static readonly nint EndEncoding = ObjC.Sel("endEncoding"u8);
        internal static readonly nint CopyFromBufferToTexture = ObjC.Sel("copyFromBuffer:sourceOffset:sourceBytesPerRow:sourceBytesPerImage:sourceSize:toTexture:destinationSlice:destinationLevel:destinationOrigin:"u8);
        internal static readonly nint SetScissorRect = ObjC.Sel("setScissorRect:"u8);
        internal static readonly nint CopyFromTextureToBuffer = ObjC.Sel("copyFromTexture:sourceSlice:sourceLevel:sourceOrigin:sourceSize:toBuffer:destinationOffset:destinationBytesPerRow:destinationBytesPerImage:"u8);
        internal static readonly nint PresentDrawable = ObjC.Sel("presentDrawable:"u8);
        internal static readonly nint Commit = ObjC.Sel("commit"u8);
        internal static readonly nint WaitUntilCompleted = ObjC.Sel("waitUntilCompleted"u8);
        internal static readonly nint WaitUntilScheduled = ObjC.Sel("waitUntilScheduled"u8);
        internal static readonly nint Status = ObjC.Sel("status"u8);
        internal static readonly nint Error = ObjC.Sel("error"u8);
        internal static readonly nint NewBufferWithLengthOptions = ObjC.Sel("newBufferWithLength:options:"u8);
        internal static readonly nint Contents = ObjC.Sel("contents"u8);
        internal static readonly nint Texture2DDescriptor = ObjC.Sel("texture2DDescriptorWithPixelFormat:width:height:mipmapped:"u8);
        internal static readonly nint SetUsage = ObjC.Sel("setUsage:"u8);
        internal static readonly nint SetStorageMode = ObjC.Sel("setStorageMode:"u8);
        internal static readonly nint NewTextureWithDescriptor = ObjC.Sel("newTextureWithDescriptor:"u8);
        internal static readonly nint SetDevice = ObjC.Sel("setDevice:"u8);
        internal static readonly nint SetPixelFormat = ObjC.Sel("setPixelFormat:"u8);
        internal static readonly nint SetFramebufferOnly = ObjC.Sel("setFramebufferOnly:"u8);
        internal static readonly nint SetDrawableSize = ObjC.Sel("setDrawableSize:"u8);
        internal static readonly nint SetOpaque = ObjC.Sel("setOpaque:"u8);
        internal static readonly nint SetPresentsWithTransaction = ObjC.Sel("setPresentsWithTransaction:"u8);
        internal static readonly nint SetFragmentBytesLengthAtIndex = ObjC.Sel("setFragmentBytes:length:atIndex:"u8);
        internal static readonly nint GenerateMipmapsForTexture = ObjC.Sel("generateMipmapsForTexture:"u8);
        internal static readonly nint NewTextureWithDescriptorIosurfacePlane = ObjC.Sel("newTextureWithDescriptor:iosurface:plane:"u8);
    }

    /// <summary>Frames that may be queued or executing on the GPU while the CPU prepares the next.</summary>
    private const int FramesInFlight = 3;

    /// <summary>Alignment of each array inside a frame's instance buffer.</summary>
    private const int ArrayAlignment = 256;

    /// <summary>Alignment of each staged texture update.</summary>
    private const int StagingAlignment = 16;

    /// <summary>Staged texture data beyond which updates are submitted without waiting for a frame.</summary>
    private const int StagingFlushThreshold = 16 << 20;

    /// <summary>Smallest buffer allocated for a frame's instances or staging.</summary>
    private const int MinimumBufferSize = 64 << 10;

    /// <summary>Largest texture dimension of every GPU that runs the supported macOS and iOS releases.</summary>
    private const int MaxTextureDimension = 16384;

    /// <summary>Strides of the instance arrays; equal to the C# struct sizes and the shader struct sizes.</summary>
    internal const int QuadStride = 96;
    internal const int MonoSpriteStride = 64;
    internal const int ShadowStride = 112;
    internal const int UnderlineStride = 64;
    internal const int PolySpriteStride = 96;
    internal const int CompositeStride = 80;
    internal const int ClipStride = 48;
    internal const int PathStride = 64;

    // Argument table indices; see shaders/metal/Fuju.metal.
    private const nuint BufferIndexPrimitives = 0;
    private const nuint BufferIndexClips = 1;
    private const nuint BufferIndexUniforms = 2;
    private const nuint BufferIndexComposite = 3;
    private const nuint TextureIndexMask = 0;
    private const nuint TextureIndexBackdrop = 1;
    private const nuint TextureIndexPathColor = 2;

    /// <summary>The most taps of one blur pass; <c>max_blur_taps</c> in the shaders.</summary>
    internal const int MaxBlurTaps = 32;

    /// <summary>Offscreen targets are sized up to a multiple of this, so that targets of similar sizes are reused.</summary>
    private const int TargetGranularity = 64;

    /// <summary>Frames an offscreen target may go unused before it is released.</summary>
    private const uint TargetIdleFrames = 120;

    private static nint s_renderPassDescriptorClass;
    private static nint s_textureDescriptorClass;

    private readonly MetalContext _context;
    private readonly FrameSlot[] _slots = new FrameSlot[FramesInFlight];
    private nint _layer;
    private PixelSize _size;
    private bool _presentsWithTransaction;
    private int _slot;
    private bool _slotPrepared;

    private TextureEntry[] _textures = new TextureEntry[16];
    private int _textureCount = 1; // Entry zero is never used: TextureId zero is invalid.
    private int[] _freeTextureIds = new int[16];
    private int _freeTextureIdCount;

    private PendingUpload[] _uploads = new PendingUpload[16];
    private int _uploadCount;

    private nint _offscreenTarget;
    private PixelSize _offscreenSize;


    private nint _readback;
    private nuint _readbackCapacity;
    private bool _disposed;

    // Offscreen targets of layers and blurs, and per-layer state of the frame being encoded.
    private PooledTarget[] _targets = new PooledTarget[8];
    private int _targetCount;
    private uint _frameNumber;
    private PxRect[] _layerRects = new PxRect[4];
    private int[] _layerTargets = new int[4];
    private nint _dummyTexture;

    private struct PooledTarget
    {
        public nint Texture;
        public int Width;
        public int Height;
        public uint LastUsed;
        public bool InUse;
    }

    /// <summary>A rectangle of whole device pixels.</summary>
    private readonly struct PxRect(int x, int y, int width, int height)
    {
        public int X { get; } = x;

        public int Y { get; } = y;

        public int Width { get; } = width;

        public int Height { get; } = height;

        public bool IsEmpty => Width <= 0 || Height <= 0;

        /// <summary>The smallest rectangle of whole pixels covering a rectangle, limited to a sane range.</summary>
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

    private struct FrameSlot
    {
        public nint Instances;
        public nuint InstanceCapacity;
        public nint Staging;
        public nuint StagingCapacity;
        public nuint StagingUsed;
        public nint CommandBuffer;
        public nint PathVertices;
        public nuint PathVertexCapacity;
    }

    private struct TextureEntry
    {
        public nint Handle;
        public int Width;
        public int Height;
        public TextureFormat Format;
        public bool Mipmapped;
        public bool Live;
        public bool IsExternal;
    }

    private struct PendingUpload
    {
        public nint Texture;
        public uint TextureId;
        public bool Mipmapped;
        public nuint Offset;
        public nuint BytesPerRow;
        public int X;
        public int Y;
        public int Width;
        public int Height;
    }

    /// <summary>Where each array of a frame sits in its instance buffer.</summary>
    private struct FrameLayout
    {
        public nuint SpriteOffset;
        public nuint ShadowOffset;
        public nuint UnderlineOffset;
        public nuint PolySpriteOffset;
        public nuint CompositeOffset;
        public nuint PathOffset;
        public nuint ClipOffset;
        public uint ClipCount;
    }

    /// <summary>Matches <c>Uniforms</c> in the shaders.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct Uniforms
    {
        public float ViewportWidth;
        public float ViewportHeight;
        public uint ClipCount;
        public uint Reserved;
        public float OriginX;
        public float OriginY;
        public float Reserved1;
        public float Reserved2;
    }

    /// <summary>Matches <c>CompositeUniforms</c> in the shaders.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct CompositeUniforms
    {
        public float ContentX;
        public float ContentY;
        public float ContentWidth;
        public float ContentHeight;
        public float BackdropX;
        public float BackdropY;
        public float BackdropScale;
        public float Reserved0;
        public float BackdropWidth;
        public float BackdropHeight;
        public float Reserved1;
        public float Reserved2;
    }

    /// <summary>Matches <c>BlurUniforms</c> in the shaders.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct BlurUniforms
    {
        public float SourceOffsetX;
        public float SourceOffsetY;
        public float SourceScaleX;
        public float SourceScaleY;
        public float InverseSourceWidth;
        public float InverseSourceHeight;
        public float DirectionX;
        public float DirectionY;
        public uint TapCount;
        public uint Reserved0;
        public uint Reserved1;
        public uint Reserved2;

        /// <summary><see cref="MaxBlurTaps"/> four-float taps: offset, weight and two unused values.</summary>
        public fixed float Taps[MaxBlurTaps * 4];
    }

    private MetalRenderer(MetalContext context, nint layer, bool transparent = false)
    {
        _context = context;
        if (layer != 0)
        {
            _layer = ObjC.Retain(layer);
            Msg.Void(_layer, Sel.SetDevice, context.Device);
            Msg.Void(_layer, Sel.SetPixelFormat, MTL.PixelFormatBGRA8Unorm);
            // Not framebuffer-only: a frame drawn over what a drawable holds samples it where a backdrop blur reads it.
            Msg.Void(_layer, Sel.SetFramebufferOnly, (byte)0);
            // A transparent layer is composed with its alpha, which the renderer writes premultiplied, as Core Animation expects.
            Msg.Void(_layer, Sel.SetOpaque, transparent ? (byte)0 : (byte)1);
            IsTransparent = transparent;
        }
    }

    /// <summary>
    /// Creates a renderer that draws into a <c>CAMetalLayer</c>. The layer is configured for a
    /// non-sRGB BGRA8 drawable and retained until the renderer is disposed. Its contents scale is the
    /// platform layer's business; its drawable size follows <see cref="Resize"/>.
    /// </summary>
    internal static MetalRenderer ForLayer(nint metalLayer, bool transparent = false)
    {
        if (metalLayer == 0)
            throw new ArgumentException("A CAMetalLayer is required.", nameof(metalLayer));
        return new MetalRenderer(MetalContext.Shared, metalLayer, transparent);
    }

    /// <summary>Whether the layer is composed with its alpha (not opaque), for tests.</summary>
    internal bool IsTransparent { get; private set; }

    /// <summary>Makes the layer composed with its alpha, or opaque again: a window's backdrop changed.</summary>
    internal void SetTransparent(bool transparent)
    {
        if (_layer == 0 || transparent == IsTransparent)
            return;
        Msg.Void(_layer, Sel.SetOpaque, transparent ? (byte)0 : (byte)1);
        IsTransparent = transparent;
    }

    /// <summary>
    /// Creates a renderer without a surface. Only <see cref="RenderToPixels"/> draws anything;
    /// <see cref="Render(Scene, Color)"/> throws. Useful for tests and for rendering images.
    /// </summary>
    public static MetalRenderer CreateOffscreen() => new(MetalContext.Shared, 0);

    /// <inheritdoc />
    public int MaxTextureSize => MaxTextureDimension;

    /// <summary>The surface size last passed to <see cref="Resize"/>, in device pixels.</summary>
    internal PixelSize Size => _size;

    /// <summary>
    /// Whether frames are presented as part of the current Core Animation transaction instead of as
    /// soon as the GPU finishes. The platform layer turns this on during a live window resize so that
    /// each frame appears together with the window frame it was drawn for; it costs a CPU wait for
    /// the command buffer to be scheduled, so it is off otherwise.
    /// </summary>
    internal bool PresentsWithTransaction
    {
        get => _presentsWithTransaction;
        set
        {
            if (_presentsWithTransaction == value || _layer == 0)
                return;
            _presentsWithTransaction = value;
            Msg.Void(_layer, Sel.SetPresentsWithTransaction, value ? (byte)1 : (byte)0);
        }
    }

    /// <inheritdoc />
    public void Resize(PixelSize size)
    {
        ThrowIfDisposed();
        if (size.Width < 0 || size.Height < 0)
            throw new ArgumentOutOfRangeException(nameof(size));
        if (size == _size)
            return;
        _size = size;
        ForgetDrawables(); // The layer makes drawables of the new size.
        if (_layer != 0 && size.Width > 0 && size.Height > 0)
            Msg.Void(_layer, Sel.SetDrawableSize, new CGSize(size.Width, size.Height));
    }

    /// <inheritdoc />
    /// <remarks>
    /// Does nothing while the surface has no area. Blocks only when three frames are already queued,
    /// which is the back-pressure that paces a renderer driven faster than the display.
    /// </remarks>
    public void Render(Scene scene, Color clear) => Present(scene, clear, default);

    /// <inheritdoc />
    /// <remarks>
    /// Draws into the drawable the layer gives: only where the frame differs from what that drawable's texture holds (the
    /// layer reuses a few drawables, whose textures keep what was drawn into them), or everything for a texture not seen
    /// since the drawable size changed. An unchanged frame does nothing.
    /// </remarks>
    public void Render(Scene scene, Color clear, FrameDamage damage) => Present(scene, clear, damage);

    /// <summary>The number of frames drawn only where they changed, for tests.</summary>
    internal int PartialFrames { get; private set; }

    /// <summary>
    /// For tests: after drawing into a drawable, before presenting it, copy it out to <see cref="LastDrawablePixels"/>
    /// (RGBA, premultiplied), which waits for the GPU.
    /// </summary>
    internal bool CapturesDrawables { get; set; }

    /// <summary>The pixels of the last drawable drawn, when <see cref="CapturesDrawables"/> is set.</summary>
    internal byte[]? LastDrawablePixels { get; private set; }

    // The textures of the drawables the layer has given since its drawable size last changed, retained so that a texture
    // is never mistaken for another made at the same address, and the number of the frame each holds. A layer keeps two or
    // three drawables; a texture not here is drawn whole.
    private const int MaxDrawables = 4;
    private readonly nint[] _drawableTextures = new nint[MaxDrawables];
    private readonly long[] _drawableFrames = new long[MaxDrawables];
    private long _lastPresented;

    private void Present(Scene scene, Color clear, FrameDamage damage)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ThrowIfDisposed();
        if (_layer == 0)
            throw new InvalidOperationException("This renderer has no surface; use RenderToPixels.");
        if (_size.Width <= 0 || _size.Height <= 0)
            return;
        if (damage.Frame != 0 && damage.Frame == _lastPresented)
            return; // The layer shows this frame already.

        using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();

        ref FrameSlot slot = ref PrepareSlot();
        FrameLayout layout = UploadInstances(ref slot, scene);

        // Without a drawable the frame is dropped: nothing is recorded, so the next frame draws all that changed since
        // what each drawable holds.
        nint drawable = Msg.Id(_layer, Sel.NextDrawable);
        if (drawable == 0)
            return;
        nint target = Msg.Id(drawable, Sel.Texture);
        int known = FindDrawable(target);
        long held = known >= 0 ? _drawableFrames[known] : 0;

        nint commandBuffer = Msg.Id(_context.CommandQueue, Sel.CommandBuffer);
        EncodeUploads(commandBuffer, ref slot);
        if (held > 0 && damage.TryGetSince(held, out ReadOnlySpan<PixelRect> rects))
        {
            if (!rects.IsEmpty)
                EncodeScene(commandBuffer, target, _size, scene, clear, ref slot, layout, targetReadable: true, rects);
            PartialFrames++;
        }
        else
        {
            EncodeScene(commandBuffer, target, _size, scene, clear, ref slot, layout, targetReadable: true);
        }

        RememberDrawable(known, target, damage.Frame);
        _lastPresented = damage.Frame;
        if (CapturesDrawables)
            CaptureDrawable(commandBuffer, target);

        if (_presentsWithTransaction)
        {
            Msg.Void(commandBuffer, Sel.Commit);
            Msg.Void(commandBuffer, Sel.WaitUntilScheduled);
            Msg.Void(drawable, Sel.Present);
        }
        else
        {
            Msg.Void(commandBuffer, Sel.PresentDrawable, drawable);
            Msg.Void(commandBuffer, Sel.Commit);
        }

        if (CapturesDrawables)
            ReadCapture(commandBuffer);
        FinishSlot(ref slot, commandBuffer);
    }

    private int FindDrawable(nint texture)
    {
        for (int i = 0; i < MaxDrawables; i++)
        {
            if (_drawableTextures[i] == texture)
                return i;
        }

        return -1;
    }

    /// <summary>Notes the frame a drawable's texture holds now; a new texture takes a free entry, or the oldest one's.</summary>
    private void RememberDrawable(int known, nint texture, long frame)
    {
        if (known < 0)
        {
            known = 0;
            for (int i = 0; i < MaxDrawables; i++)
            {
                if (_drawableTextures[i] == 0)
                {
                    known = i;
                    break;
                }

                if (_drawableFrames[i] < _drawableFrames[known])
                    known = i;
            }

            ObjC.Release(_drawableTextures[known]);
            _drawableTextures[known] = ObjC.Retain(texture);
        }

        _drawableFrames[known] = frame;
    }

    /// <summary>Forgets every drawable's texture: after a change of drawable size, which makes new ones, or a reset.</summary>
    private void ForgetDrawables()
    {
        for (int i = 0; i < MaxDrawables; i++)
        {
            ObjC.Release(_drawableTextures[i]);
            _drawableTextures[i] = 0;
            _drawableFrames[i] = 0;
        }

        _lastPresented = 0;
    }

    private nuint _captureBytes;

    private void CaptureDrawable(nint commandBuffer, nint texture)
    {
        _captureBytes = (nuint)_size.Width * (nuint)_size.Height * 4;
        EnsureBuffer(ref _readback, ref _readbackCapacity, _captureBytes, MTL.ResourceShared, preserve: 0);
        nint blit = Msg.Id(commandBuffer, Sel.BlitCommandEncoder);
        MetalMsg.Void(blit, Sel.CopyFromTextureToBuffer,
            texture, 0, 0, default(MTLOrigin),
            new MTLSize { Width = (nuint)_size.Width, Height = (nuint)_size.Height, Depth = 1 },
            _readback, 0, (nuint)_size.Width * 4, _captureBytes);
        Msg.Void(blit, Sel.EndEncoding);
    }

    private void ReadCapture(nint commandBuffer)
    {
        Msg.Void(commandBuffer, Sel.WaitUntilCompleted);
        ThrowIfFailed(commandBuffer);
        byte[] pixels = LastDrawablePixels is { } last && (nuint)last.Length == _captureBytes ? last : new byte[_captureBytes];
        uint* source = (uint*)Msg.Id(_readback, Sel.Contents);
        Span<uint> destination = MemoryMarshal.Cast<byte, uint>(pixels.AsSpan());
        for (int i = 0; i < destination.Length; i++)
        {
            uint p = source[i];
            destination[i] = (p & 0xFF00FF00u) | ((p & 0xFFu) << 16) | ((p >> 16) & 0xFFu);
        }

        LastDrawablePixels = pixels;
    }

    /// <summary>
    /// Draws a frame into a kept frame texture: whole, or with <paramref name="damage"/> only those rectangles if the
    /// texture holds the last frame at this size. Creates the texture at the size if needed, and marks it valid.
    /// </summary>
    private void EncodeFrame(nint commandBuffer, ref nint frame, ref PixelSize frameSize, ref bool valid, PixelSize size,
        Scene scene, Color clear, ref FrameSlot slot, FrameLayout layout, ReadOnlySpan<PixelRect> damage)
    {
        if (frame == 0 || frameSize != size)
        {
            ObjC.Release(frame);
            frame = NewTargetTexture(size.Width, size.Height);
            frameSize = size;
            valid = false;
        }

        bool partial = valid && !damage.IsEmpty;
        EncodeScene(commandBuffer, frame, size, scene, clear, ref slot, layout, targetReadable: true, partial ? damage : default);
        valid = true;
        if (partial)
            PartialFrames++;
    }

    /// <summary>
    /// Draws a frame into an offscreen texture kept across calls, as a window's frames are kept: whole, or only inside
    /// <paramref name="damage"/> over the last frame drawn here at this size; then reads it back. For tests that hold a
    /// partial frame to a full one.
    /// </summary>
    internal void RenderKeptToPixels(Scene scene, PixelSize size, Color clear, ReadOnlySpan<PixelRect> damage, Span<byte> rgba)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ThrowIfDisposed();
        if (size.Width <= 0 || size.Height <= 0 || size.Width > MaxTextureDimension || size.Height > MaxTextureDimension)
            throw new ArgumentOutOfRangeException(nameof(size));
        nuint byteCount = (nuint)size.Width * (nuint)size.Height * 4;
        if ((nuint)rgba.Length < byteCount)
            throw new ArgumentException("The pixel buffer is smaller than width * height * 4 bytes.", nameof(rgba));

        using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();
        ref FrameSlot slot = ref PrepareSlot();
        FrameLayout layout = UploadInstances(ref slot, scene);
        EnsureBuffer(ref _readback, ref _readbackCapacity, byteCount, MTL.ResourceShared, preserve: 0);
        nint commandBuffer = Msg.Id(_context.CommandQueue, Sel.CommandBuffer);
        EncodeUploads(commandBuffer, ref slot);
        EncodeFrame(commandBuffer, ref _keptOffscreen, ref _keptOffscreenSize, ref _keptOffscreenValid, size, scene, clear, ref slot, layout, damage);
        ReadBack(commandBuffer, _keptOffscreen, size, byteCount, ref slot, rgba);
    }

    private nint _keptOffscreen;
    private PixelSize _keptOffscreenSize;
    private bool _keptOffscreenValid;

    /// <inheritdoc />
    /// <remarks>
    /// Uses the same pipelines as <see cref="Render(Scene, Color)"/> on a BGRA8 target, then converts to RGBA. The
    /// values are the target's contents, so alpha is premultiplied. Waits for the GPU to finish.
    /// </remarks>
    public void RenderToPixels(Scene scene, PixelSize size, Color clear, Span<byte> rgba)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ThrowIfDisposed();
        if (size.Width <= 0 || size.Height <= 0 || size.Width > MaxTextureDimension || size.Height > MaxTextureDimension)
            throw new ArgumentOutOfRangeException(nameof(size));
        nuint byteCount = (nuint)size.Width * (nuint)size.Height * 4;
        if ((nuint)rgba.Length < byteCount)
            throw new ArgumentException("The pixel buffer is smaller than width * height * 4 bytes.", nameof(rgba));

        using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();

        ref FrameSlot slot = ref PrepareSlot();
        FrameLayout layout = UploadInstances(ref slot, scene);
        EnsureOffscreenTarget(size);
        EnsureBuffer(ref _readback, ref _readbackCapacity, byteCount, MTL.ResourceShared, preserve: 0);

        nint commandBuffer = Msg.Id(_context.CommandQueue, Sel.CommandBuffer);
        EncodeUploads(commandBuffer, ref slot);
        EncodeScene(commandBuffer, _offscreenTarget, size, scene, clear, ref slot, layout, targetReadable: true);

        ReadBack(commandBuffer, _offscreenTarget, size, byteCount, ref slot, rgba);
    }

    /// <summary>Copies a target to the read-back buffer, runs the command buffer to completion and converts the pixels to RGBA.</summary>
    private void ReadBack(nint commandBuffer, nint target, PixelSize size, nuint byteCount, ref FrameSlot slot, Span<byte> rgba)
    {
        nint blit = Msg.Id(commandBuffer, Sel.BlitCommandEncoder);
        MetalMsg.Void(blit, Sel.CopyFromTextureToBuffer,
            target, 0, 0, default(MTLOrigin),
            new MTLSize { Width = (nuint)size.Width, Height = (nuint)size.Height, Depth = 1 },
            _readback, 0, (nuint)size.Width * 4, byteCount);
        Msg.Void(blit, Sel.EndEncoding);

        Msg.Void(commandBuffer, Sel.Commit);
        Msg.Void(commandBuffer, Sel.WaitUntilCompleted);
        ThrowIfFailed(commandBuffer);
        FinishSlot(ref slot, commandBuffer);

        // BGRA to RGBA: swap the first and third byte of every pixel.
        uint* source = (uint*)Msg.Id(_readback, Sel.Contents);
        Span<uint> destination = MemoryMarshal.Cast<byte, uint>(rgba[..(int)byteCount]);
        for (int i = 0; i < destination.Length; i++)
        {
            uint p = source[i];
            destination[i] = (p & 0xFF00FF00u) | ((p & 0xFFu) << 16) | ((p >> 16) & 0xFFu);
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// Textures live in GPU-private memory; their contents are written only through
    /// <see cref="UpdateTexture"/>.
    /// </remarks>
    public TextureId CreateTexture(PixelSize size, TextureFormat format) => CreateTexture(size, format, mipmapped: false);

    /// <inheritdoc />
    public bool SupportsMipmaps => true;

    /// <inheritdoc />
    public NativeGraphicsDevice NativeDevice =>
        _disposed ? default : new NativeGraphicsDevice(NativeGraphicsApi.Metal, _context.Device, _context.CommandQueue);

    /// <inheritdoc />
    public bool SupportsExternalTexture(ExternalTextureKind kind) => kind == ExternalTextureKind.IOSurface;

    /// <summary>Creates a private texture object on the device.</summary>
    private nint NewTextureObject(nuint pixelFormat, int width, int height, bool mipmapped)
    {
        nint texture;
        using (ObjC.AutoreleasePool())
        {
            if (s_textureDescriptorClass == 0)
                s_textureDescriptorClass = ObjC.Class("MTLTextureDescriptor"u8);
            nint descriptor = Msg.Id(s_textureDescriptorClass, Sel.Texture2DDescriptor,
                pixelFormat, (nuint)width, (nuint)height, mipmapped ? (byte)1 : (byte)0);
            Msg.Void(descriptor, Sel.SetUsage, MTL.TextureUsageShaderRead);
            Msg.Void(descriptor, Sel.SetStorageMode, MTL.StorageModePrivate);
            texture = Msg.Id(_context.Device, Sel.NewTextureWithDescriptor, descriptor);
        }

        if (texture == 0)
            throw new InvalidOperationException("Metal could not create a texture.");
        return texture;
    }

    /// <inheritdoc />
    /// <remarks>
    /// The smaller levels of a mipmapped texture are generated on the GPU, after the updates of a frame
    /// are copied in and before the frame draws.
    /// </remarks>
    public TextureId CreateTexture(PixelSize size, TextureFormat format, bool mipmapped)
    {
        ThrowIfDisposed();
        if (size.Width <= 0 || size.Height <= 0 || size.Width > MaxTextureDimension || size.Height > MaxTextureDimension)
            throw new ArgumentOutOfRangeException(nameof(size), "Texture dimensions must be between 1 and MaxTextureSize.");

        nuint pixelFormat = format switch
        {
            TextureFormat.Alpha8 => MTL.PixelFormatR8Unorm,
            TextureFormat.Rgba8 or TextureFormat.Rgba8Premultiplied => MTL.PixelFormatRGBA8Unorm,
            _ => throw new ArgumentOutOfRangeException(nameof(format)),
        };

        nint texture = NewTextureObject(pixelFormat, size.Width, size.Height, mipmapped);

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

        _textures[id] = new TextureEntry
        {
            Handle = texture,
            Width = size.Width,
            Height = size.Height,
            Format = format,
            Mipmapped = mipmapped,
            Live = true,
        };
        return new TextureId((uint)id);
    }

    /// <inheritdoc />
    public TextureId ImportExternalTexture(in ExternalTextureDescriptor descriptor)
    {
        ThrowIfDisposed();
        if (!descriptor.IsValid)
            throw new ArgumentException("External texture descriptor must specify a valid handle and positive dimensions.", nameof(descriptor));
        if (!SupportsExternalTexture(descriptor.Kind))
            throw new NotSupportedException("Unsupported external texture kind for Metal.");

        nint texture = NewExternalTextureObject(in descriptor);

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

        _textures[id] = new TextureEntry
        {
            Handle = texture,
            Width = descriptor.Width,
            Height = descriptor.Height,
            Format = descriptor.PixelFormat == ExternalTexturePixelFormat.Rgba8Unorm ? TextureFormat.Rgba8 : TextureFormat.Rgba8Premultiplied,
            Mipmapped = false,
            Live = true,
            IsExternal = true,
        };
        return new TextureId((uint)id);
    }

    /// <inheritdoc />
    public void ReplaceExternalTexture(TextureId texture, in ExternalTextureDescriptor descriptor)
    {
        ThrowIfDisposed();
        if (!descriptor.IsValid)
            throw new ArgumentException("External texture descriptor must specify a valid handle and positive dimensions.", nameof(descriptor));
        if (!SupportsExternalTexture(descriptor.Kind))
            throw new NotSupportedException("Unsupported external texture kind for Metal.");

        ref TextureEntry entry = ref GetTexture(texture);
        if (!entry.IsExternal)
            throw new InvalidOperationException("Only external textures can be replaced via ReplaceExternalTexture.");

        nint newHandle = NewExternalTextureObject(in descriptor);
        ObjC.Release(entry.Handle);
        entry.Handle = newHandle;
        entry.Width = descriptor.Width;
        entry.Height = descriptor.Height;
        entry.Format = descriptor.PixelFormat == ExternalTexturePixelFormat.Rgba8Unorm ? TextureFormat.Rgba8 : TextureFormat.Rgba8Premultiplied;
        entry.Mipmapped = false;
        entry.Live = true;
        entry.IsExternal = true;
    }

    private nint NewExternalTextureObject(in ExternalTextureDescriptor descriptor)
    {
        if (descriptor.Width > MaxTextureDimension || descriptor.Height > MaxTextureDimension)
            throw new ArgumentOutOfRangeException(nameof(descriptor), "Texture dimensions exceed Metal's maximum texture size.");

        nuint pixelFormat = descriptor.PixelFormat switch
        {
            ExternalTexturePixelFormat.Bgra8Unorm => MTL.PixelFormatBGRA8Unorm,
            ExternalTexturePixelFormat.Rgba8Unorm or ExternalTexturePixelFormat.Rgba8Premultiplied => MTL.PixelFormatRGBA8Unorm,
            _ => throw new ArgumentOutOfRangeException(nameof(descriptor)),
        };

        nint texture;
        using (ObjC.AutoreleasePool())
        {
            if (s_textureDescriptorClass == 0)
                s_textureDescriptorClass = ObjC.Class("MTLTextureDescriptor"u8);

            nint mtlDescriptor = Msg.Id(s_textureDescriptorClass, Sel.Texture2DDescriptor,
                pixelFormat, (nuint)descriptor.Width, (nuint)descriptor.Height, (byte)0);
            Msg.Void(mtlDescriptor, Sel.SetUsage, MTL.TextureUsageShaderRead);
            Msg.Void(mtlDescriptor, Sel.SetStorageMode, MTL.StorageModeShared);

            texture = MetalMsg.Id(_context.Device, Sel.NewTextureWithDescriptorIosurfacePlane,
                mtlDescriptor, descriptor.Handle, (nuint)descriptor.Plane);
        }

        if (texture == 0)
            throw new InvalidOperationException("Metal failed to import IOSurface into an MTLTexture.");

        return texture;
    }

    /// <inheritdoc />
    /// <remarks>
    /// The pixels are copied immediately; the GPU applies the update before the next frame drawn by
    /// this renderer, in the order updates were made.
    /// </remarks>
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

        int bytesPerPixel = entry.Format == TextureFormat.Alpha8 ? 1 : 4;
        int rowBytes = width * bytesPerPixel;
        if (pixels.Length < rowBytes * height)
            throw new ArgumentException("The pixel data is smaller than width * height texels.", nameof(pixels));

        ref FrameSlot slot = ref PrepareSlot();

        // Rows are padded to four bytes, the strictest alignment a buffer-to-texture copy needs.
        nuint stagedRowBytes = Align((nuint)rowBytes, 4);
        nuint offset = Align(slot.StagingUsed, StagingAlignment);
        nuint end = offset + stagedRowBytes * (nuint)height;
        EnsureBuffer(ref slot.Staging, ref slot.StagingCapacity, end, MTL.ResourceSharedWriteCombined, preserve: slot.StagingUsed);

        byte* staging = (byte*)Msg.Id(slot.Staging, Sel.Contents) + offset;
        if (stagedRowBytes == (nuint)rowBytes)
        {
            pixels[..(rowBytes * height)].CopyTo(new Span<byte>(staging, rowBytes * height));
        }
        else
        {
            for (int row = 0; row < height; row++)
                pixels.Slice(row * rowBytes, rowBytes).CopyTo(new Span<byte>(staging + (nuint)row * stagedRowBytes, rowBytes));
        }
        slot.StagingUsed = end;

        if (_uploadCount == _uploads.Length)
            Array.Resize(ref _uploads, _uploads.Length * 2);
        _uploads[_uploadCount++] = new PendingUpload
        {
            Texture = entry.Handle,
            TextureId = texture.Value,
            Mipmapped = entry.Mipmapped,
            Offset = offset,
            BytesPerRow = stagedRowBytes,
            X = x,
            Y = y,
            Width = width,
            Height = height,
        };

        if (slot.StagingUsed > StagingFlushThreshold)
            FlushUploads();
    }

    /// <inheritdoc />
    public void DestroyTexture(TextureId texture)
    {
        ThrowIfDisposed();
        ref TextureEntry entry = ref GetTexture(texture);

        // Updates not yet submitted would copy into a released texture. Submitted work is safe:
        // command buffers retain the resources they use.
        int kept = 0;
        for (int i = 0; i < _uploadCount; i++)
        {
            if (_uploads[i].TextureId != texture.Value)
                _uploads[kept++] = _uploads[i];
        }
        _uploadCount = kept;

        ObjC.Release(entry.Handle);
        entry = default;

        if (_freeTextureIdCount == _freeTextureIds.Length)
            Array.Resize(ref _freeTextureIds, _freeTextureIds.Length * 2);
        _freeTextureIds[_freeTextureIdCount++] = (int)texture.Value;
    }

    /// <summary>Waits for the GPU to finish this renderer's work and releases every Metal object it owns.</summary>
    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;

        for (int i = 0; i < _slots.Length; i++)
        {
            ref FrameSlot slot = ref _slots[i];
            if (slot.CommandBuffer != 0)
            {
                Msg.Void(slot.CommandBuffer, Sel.WaitUntilCompleted);
                ObjC.Release(slot.CommandBuffer);
            }
            ObjC.Release(slot.Instances);
            ObjC.Release(slot.Staging);
            ObjC.Release(slot.PathVertices);
            slot = default;
        }

        for (int i = 1; i < _textureCount; i++)
            ObjC.Release(_textures[i].Handle);
        _textures = [];
        _uploadCount = 0;

        for (int i = 0; i < _targetCount; i++)
            ObjC.Release(_targets[i].Texture);
        _targetCount = 0;
        ObjC.Release(_dummyTexture);
        ReleasePathTargets();
        ObjC.Release(_offscreenTarget);
        ForgetDrawables();
        ObjC.Release(_keptOffscreen);
        ObjC.Release(_readback);
        ObjC.Release(_layer);
        _offscreenTarget = _readback = _layer = _dummyTexture = _keptOffscreen = 0;
    }

    /// <summary>
    /// Makes the slot of the next frame safe to write: waits, if it has not finished, for the frame
    /// that last used it (three frames ago), and drops that frame's command buffer.
    /// </summary>
    private ref FrameSlot PrepareSlot()
    {
        ref FrameSlot slot = ref _slots[_slot];
        if (!_slotPrepared)
        {
            if (slot.CommandBuffer != 0)
            {
                Msg.Void(slot.CommandBuffer, Sel.WaitUntilCompleted);
                ObjC.Release(slot.CommandBuffer);
                slot.CommandBuffer = 0;
            }
            _slotPrepared = true;
        }
        return ref slot;
    }

    /// <summary>Records the frame's command buffer in its slot and moves on to the next slot.</summary>
    private void FinishSlot(ref FrameSlot slot, nint commandBuffer)
    {
        slot.CommandBuffer = ObjC.Retain(commandBuffer);
        slot.StagingUsed = 0;
        _uploadCount = 0;
        _slot = (_slot + 1) % FramesInFlight;
        _slotPrepared = false;
    }

    /// <summary>Submits pending texture updates on their own, without drawing.</summary>
    private void FlushUploads()
    {
        using ObjC.AutoreleasePoolScope pool = ObjC.AutoreleasePool();
        ref FrameSlot slot = ref PrepareSlot();
        nint commandBuffer = Msg.Id(_context.CommandQueue, Sel.CommandBuffer);
        EncodeUploads(commandBuffer, ref slot);
        Msg.Void(commandBuffer, Sel.Commit);
        FinishSlot(ref slot, commandBuffer);
    }

    /// <summary>Copies the scene's arrays into the slot's instance buffer.</summary>
    private FrameLayout UploadInstances(ref FrameSlot slot, Scene scene)
    {
        ReadOnlySpan<byte> quads = MemoryMarshal.AsBytes(scene.Quads);
        ReadOnlySpan<byte> sprites = MemoryMarshal.AsBytes(scene.MonoSprites);
        ReadOnlySpan<byte> shadows = MemoryMarshal.AsBytes(scene.Shadows);
        ReadOnlySpan<byte> underlines = MemoryMarshal.AsBytes(scene.Underlines);
        ReadOnlySpan<byte> polySprites = MemoryMarshal.AsBytes(scene.PolySprites);
        ReadOnlySpan<byte> composites = MemoryMarshal.AsBytes(scene.LayerComposites);
        ReadOnlySpan<byte> paths = MemoryMarshal.AsBytes(scene.PathFills);
        ReadOnlySpan<byte> clips = MemoryMarshal.AsBytes(scene.Clips);

        FrameLayout layout;
        layout.SpriteOffset = Align((nuint)quads.Length, ArrayAlignment);
        layout.ShadowOffset = Align(layout.SpriteOffset + (nuint)sprites.Length, ArrayAlignment);
        layout.UnderlineOffset = Align(layout.ShadowOffset + (nuint)shadows.Length, ArrayAlignment);
        layout.PolySpriteOffset = Align(layout.UnderlineOffset + (nuint)underlines.Length, ArrayAlignment);
        layout.CompositeOffset = Align(layout.PolySpriteOffset + (nuint)polySprites.Length, ArrayAlignment);
        layout.PathOffset = Align(layout.CompositeOffset + (nuint)composites.Length, ArrayAlignment);
        layout.ClipOffset = Align(layout.PathOffset + (nuint)paths.Length, ArrayAlignment);
        layout.ClipCount = (uint)scene.Clips.Length;
        nuint total = layout.ClipOffset + (nuint)clips.Length;

        EnsureBuffer(ref slot.Instances, ref slot.InstanceCapacity, total, MTL.ResourceSharedWriteCombined, preserve: 0);

        byte* contents = (byte*)Msg.Id(slot.Instances, Sel.Contents);
        quads.CopyTo(new Span<byte>(contents, quads.Length));
        sprites.CopyTo(new Span<byte>(contents + layout.SpriteOffset, sprites.Length));
        if (shadows.Length > 0)
            shadows.CopyTo(new Span<byte>(contents + layout.ShadowOffset, shadows.Length));
        if (underlines.Length > 0)
            underlines.CopyTo(new Span<byte>(contents + layout.UnderlineOffset, underlines.Length));
        if (polySprites.Length > 0)
            polySprites.CopyTo(new Span<byte>(contents + layout.PolySpriteOffset, polySprites.Length));
        if (composites.Length > 0)
            composites.CopyTo(new Span<byte>(contents + layout.CompositeOffset, composites.Length));
        if (paths.Length > 0)
            paths.CopyTo(new Span<byte>(contents + layout.PathOffset, paths.Length));
        clips.CopyTo(new Span<byte>(contents + layout.ClipOffset, clips.Length));
        return layout;
    }

    /// <summary>Encodes the staged texture updates as one blit pass.</summary>
    private void EncodeUploads(nint commandBuffer, ref FrameSlot slot)
    {
        if (_uploadCount == 0)
            return;

        nint blit = Msg.Id(commandBuffer, Sel.BlitCommandEncoder);
        for (int i = 0; i < _uploadCount; i++)
        {
            ref PendingUpload upload = ref _uploads[i];
            MetalMsg.Void(blit, Sel.CopyFromBufferToTexture,
                slot.Staging, upload.Offset, upload.BytesPerRow, upload.BytesPerRow * (nuint)upload.Height,
                new MTLSize { Width = (nuint)upload.Width, Height = (nuint)upload.Height, Depth = 1 },
                upload.Texture, 0, 0,
                new MTLOrigin { X = (nuint)upload.X, Y = (nuint)upload.Y, Z = 0 });
        }

        // The smaller levels of mipmapped textures follow their updated full-size level, once per texture.
        for (int i = 0; i < _uploadCount; i++)
        {
            ref PendingUpload upload = ref _uploads[i];
            if (!upload.Mipmapped)
                continue;
            bool later = false;
            for (int j = i + 1; j < _uploadCount && !later; j++)
                later = _uploads[j].Texture == upload.Texture;
            if (!later)
                Msg.Void(blit, Sel.GenerateMipmapsForTexture, upload.Texture);
        }

        Msg.Void(blit, Sel.EndEncoding);
        _uploadCount = 0;
    }

    /// <summary>
    /// Encodes the scene: one pass over the target without layers; otherwise every layer into its own
    /// texture first, from the last to the first, then layer zero into the target. A backdrop blur of
    /// layer zero needs to sample the target; <c>targetReadable</c> says whether it can. With
    /// <paramref name="damage"/>, layer zero is drawn only there, rectangle by rectangle: each into a pooled
    /// texture of its size, cleared, then copied into the target, whose other pixels are kept.
    /// </summary>
    private void EncodeScene(nint commandBuffer, nint target, PixelSize size, Scene scene, Color clear, ref FrameSlot slot, FrameLayout layout,
        bool targetReadable, ReadOnlySpan<PixelRect> damage = default)
    {
        if (!scene.PathFills.IsEmpty)
            EncodePaths(commandBuffer, size, scene, ref slot, layout, damage);
        ReadOnlySpan<LayerInfo> layers = scene.Layers;
        var surface = new PxRect(0, 0, size.Width, size.Height);
        MTLClearColor clearColor = new() { Red = clear.R * clear.A, Green = clear.G * clear.A, Blue = clear.B * clear.A, Alpha = clear.A };
        if (layers.Length <= 1 && damage.IsEmpty)
        {
            EncodePass(commandBuffer, target, surface, size.Width, size.Height, 0, scene.Batches.Length, clearColor, scene, ref slot, layout);
            return;
        }

        _frameNumber++;
        if (layers.Length > 1)
            EncodeLayers(commandBuffer, surface, scene, ref slot, layout);
        int batchStart = layers.Length > 1 ? layers[0].BatchStart : 0;
        int batchCount = layers.Length > 1 ? layers[0].BatchCount : scene.Batches.Length;

        if (!damage.IsEmpty)
        {
            EncodeDamage(commandBuffer, target, surface, batchStart, batchCount, clearColor, damage, scene, ref slot, layout);
        }
        else if (layers[0].HasBackdrop && !targetReadable)
        {
            // The drawable cannot be sampled: a backdrop blur at the top level draws into a texture that can.
            int index = AcquireTarget(size.Width, size.Height);
            ref PooledTarget root = ref _targets[index];
            EncodePass(commandBuffer, root.Texture, surface, root.Width, root.Height, batchStart, batchCount, clearColor, scene, ref slot, layout);
            BlurUniforms copy = default;
            copy.SourceScaleX = copy.SourceScaleY = 1;
            copy.InverseSourceWidth = 1f / root.Width;
            copy.InverseSourceHeight = 1f / root.Height;
            copy.TapCount = 1;
            EncodeFullscreen(commandBuffer, target, _context.DownsamplePipeline, ref copy, root.Texture);
        }
        else
        {
            EncodePass(commandBuffer, target, surface, size.Width, size.Height, batchStart, batchCount, clearColor, scene, ref slot, layout);
        }

        ReleaseTargets();
    }

    /// <summary>
    /// Encodes every layer but layer zero into a pooled texture of its own: each covers its content, within what its
    /// composite can show of it and within the texture of the layer it is composited into; from the last to the first.
    /// </summary>
    private void EncodeLayers(nint commandBuffer, PxRect surface, Scene scene, ref FrameSlot slot, FrameLayout layout)
    {
        ReadOnlySpan<LayerInfo> layers = scene.Layers;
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

        var transparent = default(MTLClearColor);
        for (int l = count - 1; l >= 1; l--)
        {
            PxRect rect = _layerRects[l];
            if (rect.IsEmpty)
                continue;
            int index = AcquireTarget(rect.Width, rect.Height);
            _layerTargets[l] = index;
            ref PooledTarget texture = ref _targets[index];
            EncodePass(commandBuffer, texture.Texture, rect, texture.Width, texture.Height, layers[l].BatchStart, layers[l].BatchCount, transparent, scene, ref slot, layout);
        }
    }

    /// <summary>
    /// Encodes layer zero only inside the damage, into the kept frame, in one pass that keeps what the frame holds: for
    /// each rectangle, a scissor rectangle, the clear colour filled without blending, and every batch. Drawing in place,
    /// in the coordinates of a full frame, gives exactly its pixels; a pass that loads a large texture costs little more
    /// than a small one on a tiled GPU when it draws only inside a small scissor rectangle. A backdrop blur drawn in a
    /// rectangle reads only inside it (the core puts all a blur reads in the rectangle that draws it).
    /// </summary>
    private void EncodeDamage(nint commandBuffer, nint target, PxRect surface, int batchStart, int batchCount, MTLClearColor clear,
        ReadOnlySpan<PixelRect> damage, Scene scene, ref FrameSlot slot, FrameLayout layout)
    {
        nint encoder = BeginPass(commandBuffer, target, MTL.LoadActionLoad, default);
        Uniforms uniforms = new()
        {
            ViewportWidth = surface.Width,
            ViewportHeight = surface.Height,
            ClipCount = layout.ClipCount,
        };
        SetPassState(encoder, &uniforms, ref slot, layout);
        float* fill = stackalloc float[4] { (float)clear.Red, (float)clear.Green, (float)clear.Blue, (float)clear.Alpha };
        for (int i = 0; i < damage.Length; i++)
        {
            PxRect rect = new PxRect(damage[i].X, damage[i].Y, damage[i].Width, damage[i].Height).Intersect(surface);
            if (rect.IsEmpty)
                continue;
            SetScissor(encoder, rect);
            Msg.Void(encoder, Sel.SetRenderPipelineState, _context.FillPipeline);
            MetalMsg.Void(encoder, Sel.SetFragmentBytesLengthAtIndex, fill, (nuint)(4 * sizeof(float)), BufferIndexComposite);
            MetalMsg.Void(encoder, Sel.DrawPrimitives, MTL.PrimitiveTypeTriangleStrip, 0, 4, (nuint)1);
            if (batchCount > 0)
                encoder = EncodeBatches(commandBuffer, encoder, target, surface, surface.Width, surface.Height, &uniforms, batchStart, batchCount, scene, ref slot, layout, rect);
        }

        Msg.Void(encoder, Sel.EndEncoding);
    }

    private static void SetScissor(nint encoder, PxRect rect) =>
        MetalMsg.Void(encoder, Sel.SetScissorRect, new MTLScissorRect { X = (nuint)rect.X, Y = (nuint)rect.Y, Width = (nuint)rect.Width, Height = (nuint)rect.Height });

    /// <summary>
    /// Encodes the batches of one layer into a target that covers <paramref name="rect"/> of the window
    /// and is <paramref name="width"/> by <paramref name="height"/> texels.
    /// </summary>
    private void EncodePass(nint commandBuffer, nint target, PxRect rect, int width, int height, int batchStart, int batchCount,
        MTLClearColor clear, Scene scene, ref FrameSlot slot, FrameLayout layout)
    {
        nint encoder = BeginPass(commandBuffer, target, MTL.LoadActionClear, clear);
        if (batchCount <= 0)
        {
            Msg.Void(encoder, Sel.EndEncoding);
            return;
        }

        Uniforms uniforms = new()
        {
            ViewportWidth = width,
            ViewportHeight = height,
            ClipCount = layout.ClipCount,
            OriginX = rect.X,
            OriginY = rect.Y,
        };
        SetPassState(encoder, &uniforms, ref slot, layout);
        encoder = EncodeBatches(commandBuffer, encoder, target, rect, width, height, &uniforms, batchStart, batchCount, scene, ref slot, layout, default);
        Msg.Void(encoder, Sel.EndEncoding);
    }

    /// <summary>
    /// Encodes batches into an open pass whose state is set, confined to <paramref name="scissor"/> if it is not empty.
    /// Returns the encoder to continue with: a backdrop blur ends the pass and starts it again.
    /// </summary>
    private nint EncodeBatches(nint commandBuffer, nint encoder, nint target, PxRect rect, int width, int height, Uniforms* uniforms,
        int batchStart, int batchCount, Scene scene, ref FrameSlot slot, FrameLayout layout, PxRect scissor)
    {
        ReadOnlySpan<Batch> batches = scene.Batches;
        int quadCount = scene.Quads.Length;
        int spriteCount = scene.MonoSprites.Length;
        nint pipeline = 0;
        nint boundTexture = 0;

        for (int i = batchStart; i < batchStart + batchCount; i++)
        {
            Batch batch = batches[i];
            if (batch.Count <= 0)
                continue;

            nint batchPipeline;
            nuint offset;
            switch (batch.Kind)
            {
                case PrimitiveKind.Quad:
                    CheckRange(batch, quadCount);
                    batchPipeline = _context.QuadPipeline;
                    offset = (nuint)batch.Start * QuadStride;
                    break;

                case PrimitiveKind.MonoSprite:
                {
                    CheckRange(batch, spriteCount);
                    nint texture = LookUpTexture(batch.Texture);
                    if (texture == 0)
                        continue; // The texture was destroyed; nothing sensible can be drawn.
                    if (texture != boundTexture)
                    {
                        MetalMsg.Void(encoder, Sel.SetFragmentTextureAtIndex, texture, TextureIndexMask);
                        boundTexture = texture;
                    }
                    batchPipeline = _context.MonoSpritePipeline;
                    offset = layout.SpriteOffset + (nuint)batch.Start * MonoSpriteStride;
                    break;
                }

                case PrimitiveKind.Shadow:
                    CheckRange(batch, scene.Shadows.Length);
                    batchPipeline = _context.ShadowPipeline;
                    offset = layout.ShadowOffset + (nuint)batch.Start * ShadowStride;
                    break;

                case PrimitiveKind.Underline:
                    CheckRange(batch, scene.Underlines.Length);
                    batchPipeline = _context.UnderlinePipeline;
                    offset = layout.UnderlineOffset + (nuint)batch.Start * UnderlineStride;
                    break;

                case PrimitiveKind.PolySprite:
                {
                    CheckRange(batch, scene.PolySprites.Length);
                    nint texture = LookUpTexture(batch.Texture);
                    if (texture == 0)
                        continue;
                    if (texture != boundTexture)
                    {
                        MetalMsg.Void(encoder, Sel.SetFragmentTextureAtIndex, texture, TextureIndexMask);
                        boundTexture = texture;
                    }
                    batchPipeline = _context.PolySpritePipeline;
                    offset = layout.PolySpriteOffset + (nuint)batch.Start * PolySpriteStride;
                    break;
                }

                case PrimitiveKind.Path:
                {
                    CheckRange(batch, scene.PathFills.Length);
                    nint texture = _pathCoverage;
                    if (texture != boundTexture)
                    {
                        // The colour texture is bound with it: only path batches read it.
                        MetalMsg.Void(encoder, Sel.SetFragmentTextureAtIndex, texture, TextureIndexMask);
                        MetalMsg.Void(encoder, Sel.SetFragmentTextureAtIndex, _pathColor, TextureIndexPathColor);
                        boundTexture = texture;
                    }
                    batchPipeline = _context.PathPipeline;
                    offset = layout.PathOffset + (nuint)batch.Start * PathStride;
                    break;
                }

                case PrimitiveKind.Layer:
                    CheckRange(batch, scene.LayerComposites.Length);
                    encoder = EncodeComposite(commandBuffer, encoder, target, rect, width, height, uniforms, batch.Start, scene, ref slot, layout, scissor);
                    pipeline = boundTexture = 0; // The composite rebinds both, and may have started a new encoder.
                    continue;

                default:
                    continue;
            }

            if (batchPipeline != pipeline)
            {
                Msg.Void(encoder, Sel.SetRenderPipelineState, batchPipeline);
                pipeline = batchPipeline;
            }
            Msg.Void(encoder, Sel.SetVertexBufferOffset, offset, BufferIndexPrimitives);
            Msg.Void(encoder, Sel.SetFragmentBufferOffset, offset, BufferIndexPrimitives);
            MetalMsg.Void(encoder, Sel.DrawPrimitives, MTL.PrimitiveTypeTriangleStrip, 0, 4, (nuint)batch.Count);
        }

        return encoder;
    }

    /// <summary>
    /// Draws one layer composite into the pass's target. A backdrop blur ends the pass, blurs the region of
    /// the target it reads into a texture, and starts the pass again over what was drawn; the encoder to
    /// continue with is returned.
    /// </summary>
    private nint EncodeComposite(nint commandBuffer, nint encoder, nint target, PxRect rect, int width, int height, Uniforms* uniforms,
        int index, Scene scene, ref FrameSlot slot, FrameLayout layout, PxRect scissor)
    {
        ref readonly LayerComposite composite = ref scene.LayerComposites[index];
        int source = (int)composite.Source;
        int layerTarget = source < _layerTargets.Length && source < scene.Layers.Length ? _layerTargets[source] : -1;
        PxRect content = layerTarget >= 0 ? _layerRects[source] : default;
        bool backdrop = (composite.Flags & LayerComposite.BackdropFlag) != 0 && composite.BackdropSigma > 0;
        if (content.IsEmpty && !backdrop)
            return encoder;

        CompositeUniforms values = new()
        {
            ContentX = content.X,
            ContentY = content.Y,
            ContentWidth = content.Width,
            ContentHeight = content.Height,
            BackdropScale = 1,
            BackdropWidth = 1,
            BackdropHeight = 1,
        };

        nint blurred = 0;
        if (backdrop)
        {
            Msg.Void(encoder, Sel.EndEncoding);
            ReadOnlySpan<ClipRect> clips = scene.Clips;
            Rect clipBounds = composite.Clip < (uint)clips.Length ? clips[(int)composite.Clip].Bounds : clips[0].Bounds;
            int blur = EncodeBackdrop(commandBuffer, target, rect, width, height, composite, clipBounds, ref values);
            if (blur >= 0)
                blurred = _targets[blur].Texture;
            encoder = BeginPass(commandBuffer, target, MTL.LoadActionLoad, default);
            SetPassState(encoder, uniforms, ref slot, layout);
            if (!scissor.IsEmpty)
                SetScissor(encoder, scissor);
            if (blurred == 0 && content.IsEmpty)
                return encoder;
        }

        nint dummy = DummyTexture();
        Msg.Void(encoder, Sel.SetRenderPipelineState, _context.CompositePipeline);
        MetalMsg.Void(encoder, Sel.SetFragmentTextureAtIndex, layerTarget >= 0 ? _targets[layerTarget].Texture : dummy, TextureIndexMask);
        MetalMsg.Void(encoder, Sel.SetFragmentTextureAtIndex, blurred != 0 ? blurred : dummy, TextureIndexBackdrop);
        MetalMsg.Void(encoder, Sel.SetFragmentBytesLengthAtIndex, &values, (nuint)sizeof(CompositeUniforms), BufferIndexComposite);
        nuint offset = layout.CompositeOffset + (nuint)index * CompositeStride;
        Msg.Void(encoder, Sel.SetVertexBufferOffset, offset, BufferIndexPrimitives);
        Msg.Void(encoder, Sel.SetFragmentBufferOffset, offset, BufferIndexPrimitives);
        MetalMsg.Void(encoder, Sel.DrawPrimitives, MTL.PrimitiveTypeTriangleStrip, 0, 4, (nuint)1);
        return encoder;
    }

    /// <summary>
    /// Blurs the part of a pass's target that a backdrop-blurring composite reads: its bounds (and a pixel
    /// of anti-aliasing) grown by three standard deviations, as far as the target goes. A large blur is
    /// computed on a copy reduced by a power of two, so that no pass needs more than
    /// <see cref="MaxBlurTaps"/> taps; the box filter of the reduction and the bilinear enlargement when the
    /// composite samples it are taken out of the blur's variance. Returns the pooled target holding the
    /// result, and fills in where it lies, or -1 if the composite shows nothing.
    /// </summary>
    private int EncodeBackdrop(nint commandBuffer, nint source, PxRect sourceRect, int sourceWidth, int sourceHeight,
        in LayerComposite composite, Rect clipBounds, ref CompositeUniforms values)
    {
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

        BlurUniforms pass = default;
        nint input = source;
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
            EncodeFullscreen(commandBuffer, _targets[down].Texture, _context.DownsamplePipeline, ref pass, source);
            input = _targets[down].Texture;
            offsetX = offsetY = 0;
            inverseWidth = 1f / _targets[down].Width;
            inverseHeight = 1f / _targets[down].Height;
        }

        uint taps = BlurTaps(reduced, ref pass);
        int horizontal = AcquireTarget(width, height);
        pass.SourceOffsetX = offsetX;
        pass.SourceOffsetY = offsetY;
        pass.SourceScaleX = pass.SourceScaleY = 1;
        pass.InverseSourceWidth = inverseWidth;
        pass.InverseSourceHeight = inverseHeight;
        pass.DirectionX = 1;
        pass.DirectionY = 0;
        pass.TapCount = taps;
        EncodeFullscreen(commandBuffer, _targets[horizontal].Texture, _context.BlurPipeline, ref pass, input);

        int vertical = AcquireTarget(width, height);
        pass.SourceOffsetX = pass.SourceOffsetY = 0;
        pass.InverseSourceWidth = 1f / _targets[horizontal].Width;
        pass.InverseSourceHeight = 1f / _targets[horizontal].Height;
        pass.DirectionX = 0;
        pass.DirectionY = 1;
        EncodeFullscreen(commandBuffer, _targets[vertical].Texture, _context.BlurPipeline, ref pass, _targets[horizontal].Texture);

        values.BackdropX = extent.X;
        values.BackdropY = extent.Y;
        values.BackdropScale = factor;
        values.BackdropWidth = _targets[vertical].Width;
        values.BackdropHeight = _targets[vertical].Height;
        return vertical;
    }

    /// <summary>
    /// Fills in the taps of a Gaussian of standard deviation <paramref name="sigma"/> (in texels), cut at
    /// three standard deviations and normalised: the centre, then one tap per pair of neighbouring texels,
    /// placed between them so that one bilinear fetch weighs both. Returns the number of taps.
    /// </summary>
    internal static uint BlurTaps(float sigma, ref BlurUniforms uniforms)
    {
        int radius = Math.Min((int)MathF.Ceiling(3 * sigma), 2 * (MaxBlurTaps - 1));
        float twoSigmaSquared = 2 * sigma * sigma;
        float total = 1;
        for (int i = 1; i <= radius; i++)
            total += 2 * MathF.Exp(-i * i / twoSigmaSquared);

        uniforms.Taps[0] = 0;
        uniforms.Taps[1] = 1 / total;
        uint count = 1;
        for (int i = 1; i <= radius; i += 2)
        {
            float a = MathF.Exp(-i * i / twoSigmaSquared) / total;
            float b = i + 1 <= radius ? MathF.Exp(-(i + 1) * (i + 1) / twoSigmaSquared) / total : 0;
            uniforms.Taps[count * 4] = (i * a + (i + 1) * b) / (a + b);
            uniforms.Taps[count * 4 + 1] = a + b;
            count++;
        }

        return count;
    }

    /// <summary>Draws one triangle strip over the whole of a target, without blending.</summary>
    private void EncodeFullscreen(nint commandBuffer, nint target, nint pipeline, ref BlurUniforms uniforms, nint source)
    {
        nint encoder = BeginPass(commandBuffer, target, MTL.LoadActionDontCare, default);
        Msg.Void(encoder, Sel.SetRenderPipelineState, pipeline);
        fixed (BlurUniforms* values = &uniforms)
            MetalMsg.Void(encoder, Sel.SetFragmentBytesLengthAtIndex, values, (nuint)sizeof(BlurUniforms), BufferIndexUniforms);
        MetalMsg.Void(encoder, Sel.SetFragmentTextureAtIndex, source, TextureIndexMask);
        MetalMsg.Void(encoder, Sel.DrawPrimitives, MTL.PrimitiveTypeTriangleStrip, 0, 4, (nuint)1);
        Msg.Void(encoder, Sel.EndEncoding);
    }

    private static nint BeginPass(nint commandBuffer, nint target, nuint loadAction, MTLClearColor clear)
    {
        if (s_renderPassDescriptorClass == 0)
            s_renderPassDescriptorClass = ObjC.Class("MTLRenderPassDescriptor"u8);

        nint pass = Msg.Id(s_renderPassDescriptorClass, Sel.RenderPassDescriptor);
        nint attachment = Msg.Id(Msg.Id(pass, MetalContext.Sel.ColorAttachments), MetalContext.Sel.ObjectAtIndexedSubscript, (nuint)0);
        Msg.Void(attachment, Sel.SetTexture, target);
        Msg.Void(attachment, Sel.SetLoadAction, loadAction);
        Msg.Void(attachment, Sel.SetStoreAction, MTL.StoreActionStore);
        if (loadAction == MTL.LoadActionClear)
            MetalMsg.Void(attachment, Sel.SetClearColor, clear);
        return Msg.Id(commandBuffer, Sel.RenderCommandEncoderWithDescriptor, pass);
    }

    private static void SetPassState(nint encoder, Uniforms* uniforms, ref FrameSlot slot, FrameLayout layout)
    {
        MetalMsg.Void(encoder, Sel.SetVertexBytesLengthAtIndex, uniforms, (nuint)sizeof(Uniforms), BufferIndexUniforms);
        MetalMsg.Void(encoder, Sel.SetFragmentBytesLengthAtIndex, uniforms, (nuint)sizeof(Uniforms), BufferIndexUniforms);
        MetalMsg.Void(encoder, Sel.SetVertexBufferOffsetAtIndex, slot.Instances, 0, BufferIndexPrimitives);
        MetalMsg.Void(encoder, Sel.SetFragmentBufferOffsetAtIndex, slot.Instances, 0, BufferIndexPrimitives);
        MetalMsg.Void(encoder, Sel.SetVertexBufferOffsetAtIndex, slot.Instances, layout.ClipOffset, BufferIndexClips);
        MetalMsg.Void(encoder, Sel.SetFragmentBufferOffsetAtIndex, slot.Instances, layout.ClipOffset, BufferIndexClips);
    }

    /// <summary>A pooled offscreen target of at least the given size, not yet used in this frame.</summary>
    private int AcquireTarget(int width, int height)
    {
        width = Math.Min(MaxTextureDimension, (width + TargetGranularity - 1) / TargetGranularity * TargetGranularity);
        height = Math.Min(MaxTextureDimension, (height + TargetGranularity - 1) / TargetGranularity * TargetGranularity);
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

        nint texture = NewTargetTexture(width, height);
        if (_targetCount == _targets.Length)
            Array.Resize(ref _targets, _targets.Length * 2);
        _targets[_targetCount] = new PooledTarget { Texture = texture, Width = width, Height = height, LastUsed = _frameNumber, InUse = true };
        return _targetCount++;
    }

    /// <summary>A BGRA8 texture in GPU memory that can be drawn into and sampled.</summary>
    private nint NewTargetTexture(int width, int height)
    {
        if (s_textureDescriptorClass == 0)
            s_textureDescriptorClass = ObjC.Class("MTLTextureDescriptor"u8);
        nint texture;
        using (ObjC.AutoreleasePool())
        {
            nint descriptor = Msg.Id(s_textureDescriptorClass, Sel.Texture2DDescriptor,
                MTL.PixelFormatBGRA8Unorm, (nuint)width, (nuint)height, (byte)0);
            Msg.Void(descriptor, Sel.SetUsage, MTL.TextureUsageRenderTarget | MTL.TextureUsageShaderRead);
            Msg.Void(descriptor, Sel.SetStorageMode, MTL.StorageModePrivate);
            texture = Msg.Id(_context.Device, Sel.NewTextureWithDescriptor, descriptor);
        }

        if (texture == 0)
            throw new InvalidOperationException("Metal could not create an offscreen target.");
        return texture;
    }

    /// <summary>
    /// Makes every pooled target available to the next frame and releases those unused for a while.
    /// Command buffers retain what they use, and Metal orders a later frame's writes after an earlier one's
    /// reads of the same texture, so reuse never races with the GPU.
    /// </summary>
    private void ReleaseTargets()
    {
        int kept = 0;
        for (int i = 0; i < _targetCount; i++)
        {
            PooledTarget target = _targets[i];
            if (_frameNumber - target.LastUsed > TargetIdleFrames)
            {
                ObjC.Release(target.Texture);
                continue;
            }

            target.InUse = false;
            _targets[kept++] = target;
        }

        for (int i = kept; i < _targetCount; i++)
            _targets[i] = default;
        _targetCount = kept;
    }

    /// <summary>A texture bound where a shader declares one that a draw does not read.</summary>
    private nint DummyTexture()
    {
        if (_dummyTexture != 0)
            return _dummyTexture;
        if (s_textureDescriptorClass == 0)
            s_textureDescriptorClass = ObjC.Class("MTLTextureDescriptor"u8);
        using (ObjC.AutoreleasePool())
        {
            nint descriptor = Msg.Id(s_textureDescriptorClass, Sel.Texture2DDescriptor, MTL.PixelFormatBGRA8Unorm, (nuint)1, (nuint)1, (byte)0);
            Msg.Void(descriptor, Sel.SetUsage, MTL.TextureUsageShaderRead);
            Msg.Void(descriptor, Sel.SetStorageMode, MTL.StorageModePrivate);
            _dummyTexture = Msg.Id(_context.Device, Sel.NewTextureWithDescriptor, descriptor);
        }

        return _dummyTexture;
    }

    /// <summary>The number of pooled offscreen targets, for tests.</summary>
    internal int PooledTargetCount => _targetCount;

    private static void CheckRange(Batch batch, int count)
    {
        if (batch.Start < 0 || batch.Start > count - batch.Count)
            throw new InvalidOperationException("A batch refers to primitives the scene does not have.");
    }

    private nint LookUpTexture(TextureId id) =>
        id.Value != 0 && id.Value < (uint)_textureCount ? _textures[id.Value].Handle : 0;

    private ref TextureEntry GetTexture(TextureId id)
    {
        if (id.Value == 0 || id.Value >= (uint)_textureCount || !_textures[id.Value].Live)
            throw new ArgumentException("Unknown texture.", nameof(id));
        return ref _textures[id.Value];
    }

    private void EnsureOffscreenTarget(PixelSize size)
    {
        if (_offscreenTarget != 0 && _offscreenSize == size)
            return;

        ObjC.Release(_offscreenTarget);
        _offscreenTarget = 0;
        if (s_textureDescriptorClass == 0)
            s_textureDescriptorClass = ObjC.Class("MTLTextureDescriptor"u8);
        nint descriptor = Msg.Id(s_textureDescriptorClass, Sel.Texture2DDescriptor,
            MTL.PixelFormatBGRA8Unorm, (nuint)size.Width, (nuint)size.Height, (byte)0);
        // Readable too: a scene whose top level blurs its backdrop reads it back.
        Msg.Void(descriptor, Sel.SetUsage, MTL.TextureUsageRenderTarget | MTL.TextureUsageShaderRead);
        Msg.Void(descriptor, Sel.SetStorageMode, MTL.StorageModePrivate);
        _offscreenTarget = Msg.Id(_context.Device, Sel.NewTextureWithDescriptor, descriptor);
        if (_offscreenTarget == 0)
            throw new InvalidOperationException("Metal could not create the offscreen target.");
        _offscreenSize = size;
    }

    /// <summary>
    /// Grows a buffer to at least <paramref name="required"/> bytes, rounding up to a power of two.
    /// The first <paramref name="preserve"/> bytes are carried over into the new buffer.
    /// </summary>
    private void EnsureBuffer(ref nint buffer, ref nuint capacity, nuint required, nuint options, nuint preserve)
    {
        if (buffer != 0 && capacity >= required)
            return;

        nuint newCapacity = Math.Max((nuint)MinimumBufferSize, System.Numerics.BitOperations.RoundUpToPowerOf2(required));
        nint newBuffer = Msg.Id(_context.Device, Sel.NewBufferWithLengthOptions, newCapacity, options);
        if (newBuffer == 0)
            throw new OutOfMemoryException("Metal could not allocate a buffer of " + newCapacity.ToString() + " bytes.");

        if (buffer != 0)
        {
            if (preserve > 0)
                Buffer.MemoryCopy((void*)Msg.Id(buffer, Sel.Contents), (void*)Msg.Id(newBuffer, Sel.Contents), newCapacity, preserve);
            ObjC.Release(buffer);
        }
        buffer = newBuffer;
        capacity = newCapacity;
    }

    private static void ThrowIfFailed(nint commandBuffer)
    {
        if (Msg.UInt(commandBuffer, Sel.Status) == MTL.CommandBufferStatusError)
            throw new InvalidOperationException("The GPU failed to execute the frame: " + Foundation.Describe(Msg.Id(commandBuffer, Sel.Error)));
    }

    private static nuint Align(nuint value, int alignment) => (value + (nuint)alignment - 1) & ~((nuint)alignment - 1);

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}
