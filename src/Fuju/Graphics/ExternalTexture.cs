namespace Fuju.Graphics;

/// <summary>Identifies the native GPU graphics API backing a window renderer.</summary>
public enum NativeGraphicsApi : byte
{
    /// <summary>No native graphics device handle is available.</summary>
    None = 0,

    /// <summary>Microsoft Direct3D 11 (<c>ID3D11Device</c>).</summary>
    Direct3D11 = 1,

    /// <summary>Apple Metal (<c>id&lt;MTLDevice&gt;</c>).</summary>
    Metal = 2,

    /// <summary>Khronos Vulkan (<c>VkDevice</c>).</summary>
    Vulkan = 3,

    /// <summary>W3C WebGPU (<c>WGPUDevice</c>).</summary>
    WebGpu = 4,

    /// <summary>WebGL 2.0 context.</summary>
    WebGl2 = 5,

    /// <summary>In-memory software renderer used for headless tests.</summary>
    Software = 6,
}

/// <summary>Identifies the native GPU device associated with a window's renderer.</summary>
public readonly struct NativeGraphicsDevice : IEquatable<NativeGraphicsDevice>
{
    /// <summary>Creates a native graphics device descriptor.</summary>
    /// <param name="api">The underlying graphics API.</param>
    /// <param name="handle">The primary native device handle (for example, <c>ID3D11Device*</c> or <c>id&lt;MTLDevice&gt;</c>).</param>
    /// <param name="secondaryHandle">An optional companion handle (for example, <c>ID3D11DeviceContext*</c> or <c>id&lt;MTLCommandQueue&gt;</c>).</param>
    public NativeGraphicsDevice(NativeGraphicsApi api, nint handle, nint secondaryHandle = 0)
    {
        Api = api;
        Handle = handle;
        SecondaryHandle = secondaryHandle;
    }

    /// <summary>The underlying native graphics API.</summary>
    public NativeGraphicsApi Api { get; }

    /// <summary>The primary native device pointer or handle.</summary>
    public nint Handle { get; }

    /// <summary>An optional companion handle such as an immediate context or command queue.</summary>
    public nint SecondaryHandle { get; }

    /// <summary>Whether a native graphics device handle is available.</summary>
    public bool IsAvailable => Api != NativeGraphicsApi.None && Handle != 0;

    /// <inheritdoc/>
    public bool Equals(NativeGraphicsDevice other) =>
        Api == other.Api && Handle == other.Handle && SecondaryHandle == other.SecondaryHandle;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is NativeGraphicsDevice other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine((int)Api, Handle, SecondaryHandle);

    /// <inheritdoc/>
    public override string ToString()
    {
        if (!IsAvailable)
            return "NativeGraphicsDevice(None)";

        string name = Api switch
        {
            NativeGraphicsApi.Direct3D11 => "Direct3D11",
            NativeGraphicsApi.Metal => "Metal",
            NativeGraphicsApi.Vulkan => "Vulkan",
            NativeGraphicsApi.WebGpu => "WebGpu",
            NativeGraphicsApi.WebGl2 => "WebGl2",
            NativeGraphicsApi.Software => "Software",
            _ => "Unknown",
        };
        return $"NativeGraphicsDevice({name}, 0x{Handle:X})";
    }

    /// <summary>Checks whether two native graphics device descriptors are equal.</summary>
    public static bool operator ==(NativeGraphicsDevice left, NativeGraphicsDevice right) => left.Equals(right);

    /// <summary>Checks whether two native graphics device descriptors differ.</summary>
    public static bool operator !=(NativeGraphicsDevice left, NativeGraphicsDevice right) => !left.Equals(right);
}

/// <summary>Identifies the native handle kind carried by an <see cref="ExternalTextureDescriptor"/>.</summary>
public enum ExternalTextureKind : byte
{
    /// <summary>No external texture handle.</summary>
    None = 0,

    /// <summary>Direct3D 11 legacy shared resource <c>HANDLE</c> opened via <c>ID3D11Device.OpenSharedResource</c>.</summary>
    D3D11SharedHandle = 1,

    /// <summary>Direct3D 11 NT shared resource <c>HANDLE</c> opened via <c>ID3D11Device1.OpenSharedResource1</c>.</summary>
    D3D11SharedNtHandle = 2,

    /// <summary>Apple <c>IOSurfaceRef</c> imported via <c>MTLDevice newTextureWithDescriptor:iosurface:plane:</c>.</summary>
    IOSurface = 3,

    /// <summary>
    /// Pixels in memory, for the software and test renderers (Fuju.Testing's <c>SoftwareSurface</c>): the handle is the
    /// address of the first row, which stays valid while the texture reads it; rows are the descriptor's stride apart
    /// (four bytes a texel when it is 0). They are read where they are each time a frame is drawn, as a GPU renderer
    /// samples a shared surface. For <see cref="ExternalTexturePixelFormat.Nv12"/> the handle is the first luma row, the
    /// stride is the bytes between rows (the width when 0), and the chroma plane starts stride times height bytes after
    /// the handle with rows of the same stride; for <see cref="ExternalTexturePixelFormat.Yuy2"/> the stride is the bytes
    /// between rows of pairs (four bytes a pair when 0). They are converted to RGB when imported, replaced or notified.
    /// </summary>
    SoftwarePixels = 4,

    /// <summary>
    /// Browser external visual source (such as <c>HTMLVideoElement</c>, <c>VideoFrame</c>, or <c>HTMLCanvasElement</c>)
    /// identified by an integer handle registered with the web host's external image table. Its current picture is
    /// copied into the texture when it is imported or replaced and on <see cref="ExternalTexture.NotifyUpdated"/>.
    /// </summary>
    BrowserExternalImage = 5,

    /// <summary>
    /// A Linux DMA-BUF, as a camera, a decoder or another graphics device shares it, imported with Vulkan; made with the
    /// descriptor's constructor that takes a <see cref="DmaBufLayout"/>. It is copied on the GPU, never through the CPU,
    /// into the texture when it is imported or replaced and on <see cref="ExternalTexture.NotifyUpdated"/>.
    /// </summary>
    /// <remarks>
    /// The renderer orders its copy with the producer through the buffer's own fences: it waits for the work the producer
    /// submitted to finish writing (up to 100 milliseconds; after that the last picture stays), and adds its own reading
    /// to the buffer. A producer that does not honour those fences (a camera driver) asks for the end of the reading with
    /// <c>poll</c> and <c>POLLOUT</c> on the file descriptor before it writes the buffer again. The renderer keeps the
    /// last buffers it imported, up to eight, so a producer that cycles a pool has each imported once; the file
    /// descriptors stay the caller's, who may close them once <see cref="ExternalTexture.NotifyUpdated"/> will not be
    /// called for them.
    /// </remarks>
    DmaBuf = 6,
}

/// <summary>
/// Pixel layout of an imported external GPU texture: the order of its channels. What its fourth channel holds is the
/// descriptor's <see cref="ExternalTextureDescriptor.Alpha"/>.
/// </summary>
public enum ExternalTexturePixelFormat : byte
{
    /// <summary>8-bit-per-channel BGRA unsigned normalized format (<c>DXGI_FORMAT_B8G8R8A8_UNORM</c> / <c>MTLPixelFormatBGRA8Unorm</c> / <c>DRM_FORMAT_ARGB8888</c>, and <c>DRM_FORMAT_XRGB8888</c> when read as opaque).</summary>
    Bgra8Unorm = 0,

    /// <summary>8-bit-per-channel RGBA unsigned normalized format (<c>DXGI_FORMAT_R8G8B8A8_UNORM</c> / <c>MTLPixelFormatRGBA8Unorm</c> / <c>DRM_FORMAT_ABGR8888</c>, and <c>DRM_FORMAT_XBGR8888</c> when read as opaque).</summary>
    Rgba8Unorm = 1,

    /// <summary>
    /// Video as two planes: a luma plane (Y', one byte a texel), then a plane of interleaved Cb and Cr bytes at half the
    /// width and half the height (4:2:0), as a camera or a decoder shares it (<c>DXGI_FORMAT_NV12</c>, a biplanar
    /// <c>IOSurface</c>, <c>DRM_FORMAT_NV12</c>). The renderer converts it to RGB with the descriptor's
    /// <see cref="ExternalTextureDescriptor.Colorimetry"/>, and draws it opaque.
    /// </summary>
    Nv12 = 2,

    /// <summary>
    /// Video as one plane of pixel pairs, four bytes a pair: Y'0, Cb, Y'1, Cr (4:2:2), as USB cameras share it
    /// (<c>DXGI_FORMAT_YUY2</c>, <c>DRM_FORMAT_YUYV</c>). The renderer converts it to RGB with the descriptor's
    /// <see cref="ExternalTextureDescriptor.Colorimetry"/>, and draws it opaque.
    /// </summary>
    Yuy2 = 3,
}

/// <summary>How a shared Direct3D 11 surface is synchronised between the device that writes it and the renderer that draws it.</summary>
public enum ExternalTextureSyncKind : byte
{
    /// <summary>No synchronisation: the producer and the renderer order their use of the surface themselves.</summary>
    None = 0,

    /// <summary>
    /// The surface was created with <c>D3D11_RESOURCE_MISC_SHARED_KEYEDMUTEX</c>: the renderer acquires its keyed mutex with
    /// the acquire key, copies the surface, and releases the mutex with the release key.
    /// </summary>
    KeyedMutex = 1,

    /// <summary>
    /// A shared <c>ID3D11Fence</c> orders the work: the renderer's GPU waits for the fence to reach a value before it copies
    /// the surface, and signals a value after.
    /// </summary>
    Fence = 2,
}

/// <summary>
/// How the renderer waits for the producer of a surface shared between devices (<see cref="ExternalTextureDescriptor.Sync"/>).
/// </summary>
/// <remarks>
/// Only Direct3D 11 honours it; another renderer throws <see cref="NotSupportedException"/> for a descriptor that has one.
/// A synchronised surface is never drawn from directly: each time it is imported, replaced or notified updated
/// (<see cref="ExternalTexture.NotifyUpdated"/>) the renderer waits as this says, copies it (an RGB surface) or converts it
/// (a YUV one) into a picture of its own, and lets go of the surface, so the producer may write it again at once. A keyed
/// mutex that is not released in time leaves the last picture on screen. A fence is waited on at one value: to wait on a
/// later one, replace the texture's descriptor with a new <see cref="Fence"/>.
/// </remarks>
public readonly struct ExternalTextureSync : IEquatable<ExternalTextureSync>
{
    private ExternalTextureSync(ExternalTextureSyncKind kind, ulong acquireKey, ulong releaseKey, int timeoutMilliseconds,
        nint fenceHandle, ulong waitValue, ulong signalValue)
    {
        Kind = kind;
        AcquireKey = acquireKey;
        ReleaseKey = releaseKey;
        TimeoutMilliseconds = timeoutMilliseconds;
        FenceHandle = fenceHandle;
        WaitValue = waitValue;
        SignalValue = signalValue;
    }

    /// <summary>How the surface is synchronised; <see cref="ExternalTextureSyncKind.None"/> for a default value.</summary>
    public ExternalTextureSyncKind Kind { get; }

    /// <summary>For a keyed mutex, the key the renderer acquires it with (the key the producer released it with).</summary>
    public ulong AcquireKey { get; }

    /// <summary>For a keyed mutex, the key the renderer releases it with (the key the producer acquires it with).</summary>
    public ulong ReleaseKey { get; }

    /// <summary>For a keyed mutex, how long the renderer waits to acquire it, in milliseconds.</summary>
    public int TimeoutMilliseconds { get; }

    /// <summary>For a fence, the shared <c>HANDLE</c> of the <c>ID3D11Fence</c>.</summary>
    public nint FenceHandle { get; }

    /// <summary>For a fence, the value the GPU waits for before it reads the surface.</summary>
    public ulong WaitValue { get; }

    /// <summary>For a fence, the value the GPU signals after it has read the surface; 0 signals nothing.</summary>
    public ulong SignalValue { get; }

    /// <summary>Synchronises with a keyed mutex.</summary>
    /// <param name="acquireKey">The key the producer released the mutex with.</param>
    /// <param name="releaseKey">The key the renderer releases the mutex with once it has copied the surface.</param>
    /// <param name="timeoutMilliseconds">
    /// How long to wait for the mutex, 100 by default. When it is not released in time the update is skipped and the
    /// last picture stays.
    /// </param>
    public static ExternalTextureSync KeyedMutex(ulong acquireKey, ulong releaseKey, int timeoutMilliseconds = 100)
    {
        if (timeoutMilliseconds < 0)
            throw new ArgumentOutOfRangeException(nameof(timeoutMilliseconds), timeoutMilliseconds, "The timeout cannot be negative.");
        return new ExternalTextureSync(ExternalTextureSyncKind.KeyedMutex, acquireKey, releaseKey, timeoutMilliseconds, 0, 0, 0);
    }

    /// <summary>Synchronises with a shared fence.</summary>
    /// <param name="sharedFenceHandle">The shared <c>HANDLE</c> of an <c>ID3D11Fence</c> created with <c>D3D11_FENCE_FLAG_SHARED</c>.</param>
    /// <param name="waitValue">The value the GPU waits for before it reads the surface.</param>
    /// <param name="signalValue">The value the GPU signals when it has read the surface, or 0 to signal nothing.</param>
    public static ExternalTextureSync Fence(nint sharedFenceHandle, ulong waitValue, ulong signalValue = 0)
    {
        if (sharedFenceHandle == 0)
            throw new ArgumentException("The shared fence handle cannot be null.", nameof(sharedFenceHandle));
        return new ExternalTextureSync(ExternalTextureSyncKind.Fence, 0, 0, 0, sharedFenceHandle, waitValue, signalValue);
    }

    /// <inheritdoc/>
    public bool Equals(ExternalTextureSync other) =>
        Kind == other.Kind
        && AcquireKey == other.AcquireKey
        && ReleaseKey == other.ReleaseKey
        && TimeoutMilliseconds == other.TimeoutMilliseconds
        && FenceHandle == other.FenceHandle
        && WaitValue == other.WaitValue
        && SignalValue == other.SignalValue;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is ExternalTextureSync other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add((int)Kind);
        hash.Add(AcquireKey);
        hash.Add(ReleaseKey);
        hash.Add(TimeoutMilliseconds);
        hash.Add(FenceHandle);
        hash.Add(WaitValue);
        hash.Add(SignalValue);
        return hash.ToHashCode();
    }

    /// <summary>Checks whether two synchronisations are equal.</summary>
    public static bool operator ==(ExternalTextureSync left, ExternalTextureSync right) => left.Equals(right);

    /// <summary>Checks whether two synchronisations differ.</summary>
    public static bool operator !=(ExternalTextureSync left, ExternalTextureSync right) => !left.Equals(right);
}

/// <summary>Describes a native GPU surface to import zero-copy into a window's renderer.</summary>
/// <remarks>
/// A surface of <see cref="ExternalTexturePixelFormat.Nv12"/> or <see cref="ExternalTexturePixelFormat.Yuy2"/> is video:
/// the renderer converts it to RGB when it is imported or replaced and when <see cref="ExternalTexture.NotifyUpdated"/>
/// says it was written, and draws it opaque whatever <see cref="Alpha"/> says. Which renderers accept which: Metal takes
/// NV12 <see cref="ExternalTextureKind.IOSurface"/>s and throws <see cref="NotSupportedException"/> for YUY2; Direct3D 11
/// takes NV12 and YUY2 shared textures; the software and test renderers take both as
/// <see cref="ExternalTextureKind.SoftwarePixels"/>; wgpu on Linux takes both as
/// <see cref="ExternalTextureKind.DmaBuf"/>s; the web renderers take neither yet.
/// A descriptor with an <see cref="ExternalTextureSync"/> is honoured by Direct3D 11 only; every other renderer throws
/// <see cref="NotSupportedException"/> for it.
/// </remarks>
public readonly struct ExternalTextureDescriptor : IEquatable<ExternalTextureDescriptor>
{
    /// <summary>Creates an external GPU texture descriptor.</summary>
    /// <param name="kind">The native shared-handle kind.</param>
    /// <param name="handle">The native shared texture or surface handle.</param>
    /// <param name="width">The texture width in texels.</param>
    /// <param name="height">The texture height in texels.</param>
    /// <param name="pixelFormat">The pixel layout of the external surface.</param>
    /// <param name="plane">The planar surface index (used by planar <c>IOSurface</c> images; 0 for packed formats).</param>
    /// <param name="stride">Optional row stride in bytes, or 0 when determined by the native surface.</param>
    /// <param name="alpha">
    /// What the fourth channel holds: alpha that the colour is multiplied by, alpha that it is not, or nothing (an opaque
    /// surface, such as RGB32 whose fourth byte is unused). A <see cref="ExternalTextureKind.BrowserExternalImage"/> is
    /// premultiplied as it is copied, so straight alpha reads as premultiplied there. Ignored for a YUV surface, which is opaque.
    /// </param>
    /// <param name="colorimetry">
    /// The matrix and range that convert a YUV surface's samples to RGB (BT.601 limited range when left default). Ignored
    /// for an RGB surface.
    /// </param>
    /// <param name="sync">
    /// How the renderer waits for the producer, for a surface shared between devices (none when left default). Honoured by
    /// Direct3D 11; any other renderer throws <see cref="NotSupportedException"/> for a surface that has one.
    /// </param>
    public ExternalTextureDescriptor(
        ExternalTextureKind kind,
        nint handle,
        int width,
        int height,
        ExternalTexturePixelFormat pixelFormat = ExternalTexturePixelFormat.Bgra8Unorm,
        int plane = 0,
        int stride = 0,
        TextureAlpha alpha = TextureAlpha.Premultiplied,
        VideoColorimetry colorimetry = default,
        ExternalTextureSync sync = default)
    {
        if (width < 0)
            throw new ArgumentOutOfRangeException(nameof(width), width, "Width cannot be negative.");
        if (height < 0)
            throw new ArgumentOutOfRangeException(nameof(height), height, "Height cannot be negative.");
        if (plane < 0)
            throw new ArgumentOutOfRangeException(nameof(plane), plane, "Plane index cannot be negative.");
        if (stride < 0)
            throw new ArgumentOutOfRangeException(nameof(stride), stride, "Stride cannot be negative.");

        Kind = kind;
        Handle = handle;
        Width = width;
        Height = height;
        PixelFormat = pixelFormat;
        Plane = plane;
        Stride = stride;
        Alpha = alpha;
        Colorimetry = colorimetry;
        Sync = sync;
    }

    /// <summary>Creates the descriptor of a Linux DMA-BUF surface (<see cref="ExternalTextureKind.DmaBuf"/>).</summary>
    /// <param name="dmaBuf">The surface's modifier and planes.</param>
    /// <param name="width">The surface's width in pixels.</param>
    /// <param name="height">The surface's height in pixels.</param>
    /// <param name="pixelFormat">The pixel layout, which names the surface's DRM format.</param>
    /// <param name="alpha">What the fourth channel holds; opaque for DRM's formats with an X. Ignored for a YUV surface, which is opaque.</param>
    /// <param name="colorimetry">
    /// The matrix and range that convert a YUV surface's samples to RGB (BT.601 limited range when left default). Ignored
    /// for an RGB surface.
    /// </param>
    public ExternalTextureDescriptor(
        in DmaBufLayout dmaBuf,
        int width,
        int height,
        ExternalTexturePixelFormat pixelFormat = ExternalTexturePixelFormat.Bgra8Unorm,
        TextureAlpha alpha = TextureAlpha.Premultiplied,
        VideoColorimetry colorimetry = default)
        : this(ExternalTextureKind.DmaBuf, dmaBuf.PlaneCount > 0 ? dmaBuf[0].FileDescriptor : 0, width, height, pixelFormat, alpha: alpha, colorimetry: colorimetry)
    {
        DmaBuf = dmaBuf;
    }

    /// <summary>The native shared-handle kind.</summary>
    public ExternalTextureKind Kind { get; }

    /// <summary>The native shared texture or surface handle; the first plane's file descriptor for a DMA-BUF.</summary>
    public nint Handle { get; }

    /// <summary>The modifier and planes of a <see cref="ExternalTextureKind.DmaBuf"/>; empty for another kind.</summary>
    public DmaBufLayout DmaBuf { get; }

    /// <summary>The texture width in texels.</summary>
    public int Width { get; }

    /// <summary>The texture height in texels.</summary>
    public int Height { get; }

    /// <summary>The pixel format of the external surface.</summary>
    public ExternalTexturePixelFormat PixelFormat { get; }

    /// <summary>The plane index for multi-planar surfaces, or 0 for packed surfaces.</summary>
    public int Plane { get; }

    /// <summary>Optional row stride in bytes, or 0 when owned by the native surface.</summary>
    public int Stride { get; }

    /// <summary>What the fourth channel holds: premultiplied or straight alpha, or nothing (the surface is opaque).</summary>
    public TextureAlpha Alpha { get; }

    /// <summary>How a YUV surface's samples map to RGB; unused for an RGB surface.</summary>
    public VideoColorimetry Colorimetry { get; }

    /// <summary>How the renderer waits for the producer before it reads the surface; none by default.</summary>
    public ExternalTextureSync Sync { get; }

    /// <summary>Whether <see cref="PixelFormat"/> is a YUV one, converted to RGB when imported and when written.</summary>
    public bool IsYuv => PixelFormat is ExternalTexturePixelFormat.Nv12 or ExternalTexturePixelFormat.Yuy2;

    /// <summary>Whether this descriptor identifies a non-empty, non-zero-sized external surface.</summary>
    public bool IsValid =>
        Kind != ExternalTextureKind.None && (Kind == ExternalTextureKind.DmaBuf ? DmaBuf.PlaneCount > 0 : Handle != 0) && Width > 0 && Height > 0;

    /// <inheritdoc/>
    public bool Equals(ExternalTextureDescriptor other) =>
        Kind == other.Kind
        && Handle == other.Handle
        && Width == other.Width
        && Height == other.Height
        && PixelFormat == other.PixelFormat
        && Plane == other.Plane
        && Stride == other.Stride
        && Alpha == other.Alpha
        && Colorimetry == other.Colorimetry
        && Sync == other.Sync
        && DmaBuf == other.DmaBuf;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is ExternalTextureDescriptor other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add((int)Kind);
        hash.Add(Handle);
        hash.Add(Width);
        hash.Add(Height);
        hash.Add((int)PixelFormat);
        hash.Add(Plane);
        hash.Add(Stride);
        hash.Add((int)Alpha);
        hash.Add((int)Colorimetry.Matrix);
        hash.Add((int)Colorimetry.Range);
        hash.Add(Sync);
        hash.Add(DmaBuf);
        return hash.ToHashCode();
    }

    /// <summary>Checks whether two external texture descriptors are equal.</summary>
    public static bool operator ==(ExternalTextureDescriptor left, ExternalTextureDescriptor right) => left.Equals(right);

    /// <summary>Checks whether two external texture descriptors differ.</summary>
    public static bool operator !=(ExternalTextureDescriptor left, ExternalTextureDescriptor right) => !left.Equals(right);
}

/// <summary>
/// A zero-copy GPU texture imported into an <see cref="AppWindow"/>'s renderer from an external native surface.
/// </summary>
public sealed class ExternalTexture : IDisposable
{
    private ExternalTextureRegistry? _registry;
    private TextureId _textureId;
    private bool _hasTexture;
    private bool _isReset;
    private bool _disposed;

    internal ExternalTexture(ExternalTextureRegistry registry, TextureId textureId, in ExternalTextureDescriptor descriptor)
    {
        _registry = registry;
        _textureId = textureId;
        _hasTexture = true;
        Descriptor = descriptor;
    }

    /// <summary>The descriptor of the currently bound native surface.</summary>
    public ExternalTextureDescriptor Descriptor { get; private set; }

    /// <summary>The width of the external texture in texels.</summary>
    public int Width => Descriptor.Width;

    /// <summary>The height of the external texture in texels.</summary>
    public int Height => Descriptor.Height;

    /// <summary>Monotonic update counter incremented when the external surface changes or notifies an update.</summary>
    public long Version { get; private set; }

    /// <summary>Whether the underlying renderer lost its textures (for example after GPU device reset) and requires re-import.</summary>
    public bool IsReset => _isReset;

    /// <summary>Whether this external texture has been disposed.</summary>
    public bool IsDisposed => _disposed;

    /// <summary>Raised when the window's renderer resets and invalidates imported textures.</summary>
    public event Action? Reset;

    /// <summary>Replaces the underlying native surface bound to this external texture without changing its renderer slot.</summary>
    /// <param name="descriptor">The new external surface descriptor.</param>
    /// <remarks>
    /// The window draws the texture again from the new surface, replaying what was painted. What a draw call took from
    /// the descriptor holds until its node paints again: the size, for a call that draws the whole texture, and
    /// <see cref="ExternalTextureDescriptor.Alpha"/>. A node that replaces a surface with one of another size or alpha
    /// invalidates its paint.
    /// </remarks>
    public void Replace(in ExternalTextureDescriptor descriptor)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!descriptor.IsValid)
            throw new ArgumentException("External texture descriptor must specify a valid handle and positive dimensions.", nameof(descriptor));

        ExternalTextureRegistry registry = _registry
            ?? throw new ObjectDisposedException(nameof(ExternalTexture));

        if (_isReset || !_hasTexture)
        {
            _textureId = registry.Import(in descriptor);
            _hasTexture = true;
            _isReset = false;
        }
        else
        {
            registry.Replace(_textureId, in descriptor);
            if (_disposed)
                return;
            if (_isReset || !_hasTexture)
            {
                _textureId = registry.Import(in descriptor);
                _hasTexture = true;
                _isReset = false;
            }
        }

        Descriptor = descriptor;
        Version++;
    }

    /// <summary>Marks an already-bound shared surface as having updated contents in GPU memory.</summary>
    /// <remarks>
    /// The window draws every sprite of this texture again in its next frame (see <see cref="IRenderer.Render(Scene, Color, FrameDamage)"/>).
    /// A <see cref="ExternalTextureKind.BrowserExternalImage"/> is copied into the texture rather than shared with it,
    /// so its current picture (a playing video's frame, say) is copied again, and so is a
    /// <see cref="ExternalTextureKind.DmaBuf"/>. A YUV surface is converted to RGB again.
    /// A surface with an <see cref="ExternalTextureDescriptor.Sync"/> is waited for and copied again; if its keyed mutex is
    /// not released in time, the last picture stays.
    /// </remarks>
    public void NotifyUpdated()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_isReset)
            throw new InvalidOperationException("The external texture was reset with the renderer and must be replaced before reuse.");

        Version++;
        if (_hasTexture && _registry is { } registry)
        {
            if (Descriptor.Kind is ExternalTextureKind.BrowserExternalImage or ExternalTextureKind.DmaBuf || Descriptor.IsYuv || Descriptor.Sync.Kind != ExternalTextureSyncKind.None)
                registry.Replace(_textureId, Descriptor);
            registry.Updated(_textureId);
        }
    }

    /// <summary>What the fourth channel of the texture the renderer samples holds: a browser's picture is premultiplied as it is copied.</summary>
    internal TextureAlpha SampledAlpha =>
        Descriptor.IsYuv ? TextureAlpha.Opaque : Descriptor.Kind == ExternalTextureKind.BrowserExternalImage && Descriptor.Alpha == TextureAlpha.Straight ? TextureAlpha.Premultiplied : Descriptor.Alpha;

    internal bool TryGetDrawable(out TextureId textureId, out int width, out int height)
    {
        if (_disposed || _isReset || !_hasTexture || Descriptor.Width <= 0 || Descriptor.Height <= 0)
        {
            textureId = default;
            width = 0;
            height = 0;
            return false;
        }

        textureId = _textureId;
        width = Descriptor.Width;
        height = Descriptor.Height;
        return true;
    }

    internal void OnRendererReset(IRenderer renderer)
    {
        if (_disposed)
            return;

        if (_hasTexture)
        {
            renderer.DestroyTexture(_textureId);
            _hasTexture = false;
            _textureId = default;
        }

        _isReset = true;
        Reset?.Invoke();
    }

    internal void DisposeFromRegistry(IRenderer? renderer)
    {
        if (_disposed)
            return;

        _disposed = true;
        Reset = null;
        _registry = null;

        if (_hasTexture && renderer is not null)
        {
            renderer.DestroyTexture(_textureId);
        }

        _hasTexture = false;
        _textureId = default;
    }

    /// <summary>Releases the renderer slot and wrapper associated with this external texture.</summary>
    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        Reset = null;

        ExternalTextureRegistry? registry = _registry;
        _registry = null;
        TextureId id = _textureId;
        bool hasTexture = _hasTexture;
        _hasTexture = false;
        _textureId = default;

        registry?.Release(this, hasTexture, id);
    }
}

internal sealed class ExternalTextureRegistry : IDisposable
{
    private readonly IRenderer _renderer;
    private readonly DamageTracker? _damage;
    private readonly List<ExternalTexture> _textures = [];
    private bool _disposed;

    public ExternalTextureRegistry(IRenderer renderer, DamageTracker? damage = null)
    {
        _renderer = renderer;
        _damage = damage;
    }

    /// <summary>A texture's surface was written in place: what draws it differs although no texture call was made.</summary>
    public void Updated(TextureId textureId) => _damage?.TextureChanged(textureId, default);

    public ExternalTexture Create(in ExternalTextureDescriptor descriptor)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!descriptor.IsValid)
            throw new ArgumentException("External texture descriptor must specify a valid handle and positive dimensions.", nameof(descriptor));

        TextureId id = Import(in descriptor);
        var texture = new ExternalTexture(this, id, in descriptor);
        _textures.Add(texture);
        return texture;
    }

    public TextureId Import(in ExternalTextureDescriptor descriptor)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return _renderer.ImportExternalTexture(in descriptor);
    }

    public void Replace(TextureId textureId, in ExternalTextureDescriptor descriptor)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _renderer.ReplaceExternalTexture(textureId, in descriptor);
    }

    public void Release(ExternalTexture texture, bool hasTexture, TextureId textureId)
    {
        _textures.Remove(texture);
        if (!_disposed && hasTexture)
            _renderer.DestroyTexture(textureId);
    }

    public void ResetContents()
    {
        if (_disposed || _textures.Count == 0)
            return;

        ExternalTexture[] snapshot = _textures.ToArray();
        for (int i = 0; i < snapshot.Length; i++)
            snapshot[i].OnRendererReset(_renderer);
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        if (_textures.Count == 0)
            return;

        ExternalTexture[] snapshot = _textures.ToArray();
        _textures.Clear();
        for (int i = 0; i < snapshot.Length; i++)
            snapshot[i].DisposeFromRegistry(_renderer);
    }
}
