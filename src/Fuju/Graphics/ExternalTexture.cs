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
}

/// <summary>
/// Pixel layout of an imported external GPU texture: the order of its channels. What its fourth channel holds is the
/// descriptor's <see cref="ExternalTextureDescriptor.Alpha"/>.
/// </summary>
public enum ExternalTexturePixelFormat : byte
{
    /// <summary>8-bit-per-channel BGRA unsigned normalized format (<c>DXGI_FORMAT_B8G8R8A8_UNORM</c> / <c>MTLPixelFormatBGRA8Unorm</c>).</summary>
    Bgra8Unorm = 0,

    /// <summary>8-bit-per-channel RGBA unsigned normalized format (<c>DXGI_FORMAT_R8G8B8A8_UNORM</c> / <c>MTLPixelFormatRGBA8Unorm</c>).</summary>
    Rgba8Unorm = 1,

    /// <summary>
    /// Video as two planes: a luma plane (Y', one byte a texel), then a plane of interleaved Cb and Cr bytes at half the
    /// width and half the height (4:2:0), as a camera or a decoder shares it (<c>DXGI_FORMAT_NV12</c>, a biplanar
    /// <c>IOSurface</c>). The renderer converts it to RGB with the descriptor's
    /// <see cref="ExternalTextureDescriptor.Colorimetry"/>, and draws it opaque.
    /// </summary>
    Nv12 = 2,

    /// <summary>
    /// Video as one plane of pixel pairs, four bytes a pair: Y'0, Cb, Y'1, Cr (4:2:2), as USB cameras share it
    /// (<c>DXGI_FORMAT_YUY2</c>). The renderer converts it to RGB with the descriptor's
    /// <see cref="ExternalTextureDescriptor.Colorimetry"/>, and draws it opaque.
    /// </summary>
    Yuy2 = 3,
}

/// <summary>Describes a native GPU surface to import zero-copy into a window's renderer.</summary>
/// <remarks>
/// A surface of <see cref="ExternalTexturePixelFormat.Nv12"/> or <see cref="ExternalTexturePixelFormat.Yuy2"/> is video:
/// the renderer converts it to RGB when it is imported or replaced and when <see cref="ExternalTexture.NotifyUpdated"/>
/// says it was written, and draws it opaque whatever <see cref="Alpha"/> says. Which renderers accept which: Metal takes
/// NV12 <see cref="ExternalTextureKind.IOSurface"/>s and throws <see cref="NotSupportedException"/> for YUY2; Direct3D 11
/// takes NV12 and YUY2 shared textures; the software and test renderers take both as
/// <see cref="ExternalTextureKind.SoftwarePixels"/>; the wgpu renderer and the web renderers take neither yet.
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
    public ExternalTextureDescriptor(
        ExternalTextureKind kind,
        nint handle,
        int width,
        int height,
        ExternalTexturePixelFormat pixelFormat = ExternalTexturePixelFormat.Bgra8Unorm,
        int plane = 0,
        int stride = 0,
        TextureAlpha alpha = TextureAlpha.Premultiplied,
        VideoColorimetry colorimetry = default)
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
    }

    /// <summary>The native shared-handle kind.</summary>
    public ExternalTextureKind Kind { get; }

    /// <summary>The native shared texture or surface handle.</summary>
    public nint Handle { get; }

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

    /// <summary>Whether <see cref="PixelFormat"/> is a YUV one, converted to RGB when imported and when written.</summary>
    public bool IsYuv => PixelFormat is ExternalTexturePixelFormat.Nv12 or ExternalTexturePixelFormat.Yuy2;

    /// <summary>Whether this descriptor identifies a non-empty, non-zero-sized external surface.</summary>
    public bool IsValid => Kind != ExternalTextureKind.None && Handle != 0 && Width > 0 && Height > 0;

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
        && Colorimetry == other.Colorimetry;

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
    /// so its current picture (a playing video's frame, say) is copied again. A YUV surface is converted to RGB again.
    /// </remarks>
    public void NotifyUpdated()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_isReset)
            throw new InvalidOperationException("The external texture was reset with the renderer and must be replaced before reuse.");

        Version++;
        if (_hasTexture && _registry is { } registry)
        {
            if (Descriptor.Kind == ExternalTextureKind.BrowserExternalImage || Descriptor.IsYuv)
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
