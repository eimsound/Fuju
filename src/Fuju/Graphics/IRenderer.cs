namespace Fuju.Graphics;

/// <summary>
/// Draws scenes to one surface. Each platform supplies its own implementation on its native graphics API.
/// </summary>
/// <remarks>
/// <para>
/// A renderer is deliberately thin: it uploads the scene's arrays, draws its batches, and manages
/// textures. Atlas packing, glyph caching and everything else that does not need the graphics API
/// lives in the platform-independent core, so that it is written once.
/// All methods are called on the UI thread.
/// </para>
/// <para>
/// <b>Device loss.</b> A renderer whose device can be lost moves to a new device by itself and keeps every
/// <see cref="TextureId"/> it handed out valid, with its size, format and mipmaps, but not its contents: it keeps no
/// copy of them. Its platform then tells the core (<see cref="Platform.IWindowEvents.OnRendererReset"/>), which writes
/// again everything it draws. Until then, drawing a texture draws undefined contents.
/// </para>
/// </remarks>
public interface IRenderer : IDisposable
{
    /// <summary>The largest texture dimension the device supports.</summary>
    int MaxTextureSize { get; }

    /// <summary>Tells the renderer the surface's size in device pixels has changed.</summary>
    /// <remarks>
    /// Called by whoever owns the surface. For a window's renderer that is the platform, which resizes the
    /// surface before it reports <see cref="Platform.IWindowEvents.OnResize"/>; the core never calls this
    /// for a window's renderer.
    /// </remarks>
    void Resize(PixelSize size);

    /// <summary>Draws a finished scene over a cleared surface and presents it.</summary>
    void Render(Scene scene, Color clear);

    /// <summary>
    /// Presents a finished scene of a window with what it changes (<see cref="FrameDamage"/>): a renderer that keeps what
    /// it drew may draw only the rectangles that changed since what it holds, and draws nothing for an unchanged frame.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The result must be the pixels <see cref="Render(Scene, Color)"/> would give: the damage is a promise about the scene,
    /// not a request to leave stale pixels. A renderer that draws into one of a swap chain's buffers, or into a texture of
    /// its own that it copies to the surface, remembers the <see cref="FrameDamage.Frame"/> each holds and draws there, for
    /// each rectangle <see cref="FrameDamage.TryGetSince"/> gives, the clear colour and every primitive confined to the
    /// rectangle (a scissor rectangle); everything when it gives none. Each rectangle already holds everything a primitive
    /// drawn in it reads, such as all a backdrop blur reads.
    /// </para>
    /// <para>
    /// An unchanged frame (<see cref="FrameDamage.IsUnchanged"/>) is neither drawn nor presented by a renderer that keeps
    /// what it drew. The default draws every frame whole.
    /// </para>
    /// </remarks>
    /// <param name="scene">The scene, already finished.</param>
    /// <param name="clear">The colour the surface is cleared to, which each rectangle is cleared to first.</param>
    /// <param name="damage">What the frame changes, and what changed since the frames before it.</param>
    void Render(Scene scene, Color clear, FrameDamage damage) => Render(scene, clear);

    /// <summary>
    /// Draws a finished scene into an offscreen target of the given size and copies the target's
    /// contents out. The contents are premultiplied alpha.
    /// </summary>
    /// <param name="scene">The scene, already finished.</param>
    /// <param name="size">The size of the target, in device pixels.</param>
    /// <param name="clear">The colour the target is cleared to first.</param>
    /// <param name="rgba">
    /// Receives <c>size.Width * size.Height * 4</c> bytes: rows top to bottom, red, green, blue, alpha.
    /// The values are the target's contents and therefore have premultiplied alpha: a pixel drawn with
    /// straight colour <c>(r, g, b, a)</c> over a transparent clear reads back as <c>(r·a, g·a, b·a, a)</c>.
    /// </param>
    void RenderToPixels(Scene scene, PixelSize size, Color clear, Span<byte> rgba);

    /// <summary>Creates a texture with undefined contents.</summary>
    TextureId CreateTexture(PixelSize size, TextureFormat format);

    /// <summary>Whether <see cref="CreateTexture(PixelSize, TextureFormat, bool)"/> can create textures with mipmaps.</summary>
    bool SupportsMipmaps => false;

    /// <summary>
    /// Creates a texture with undefined contents and, if <paramref name="mipmapped"/>, a full chain of
    /// mipmaps. <see cref="UpdateTexture"/> writes the full-size level; the renderer derives the smaller
    /// levels before the texture is next drawn. Sprites sample such textures trilinearly, which keeps
    /// images drawn much smaller than their size from aliasing.
    /// </summary>
    /// <exception cref="NotSupportedException"><paramref name="mipmapped"/> is set and <see cref="SupportsMipmaps"/> is not.</exception>
    TextureId CreateTexture(PixelSize size, TextureFormat format, bool mipmapped) =>
        mipmapped ? throw new NotSupportedException("This renderer does not support mipmapped textures.") : CreateTexture(size, format);

    /// <summary>Replaces a rectangle of a texture.</summary>
    /// <remarks>
    /// An update takes effect for the next <see cref="Render(Scene, Color)"/> (either overload) or <see cref="RenderToPixels"/> and never for one
    /// called before it, even if that one is still executing on the GPU: the atlases reuse the space of evicted
    /// entries (never one the previous scene drew) and may update the same texture every frame, as for a path whose
    /// size is animated. Updates must not allocate once the renderer has warmed up.
    /// </remarks>
    /// <param name="texture">The texture.</param>
    /// <param name="x">The left edge of the rectangle, in texels.</param>
    /// <param name="y">The top edge of the rectangle, in texels.</param>
    /// <param name="width">The width of the rectangle, in texels.</param>
    /// <param name="height">The height of the rectangle, in texels.</param>
    /// <param name="pixels">Tightly packed rows in the texture's format.</param>
    void UpdateTexture(TextureId texture, int x, int y, int width, int height, ReadOnlySpan<byte> pixels);

    /// <summary>Releases a texture.</summary>
    void DestroyTexture(TextureId texture);

    /// <summary>The native GPU device handle backing this renderer, or <see langword="default"/> when none is exposed.</summary>
    NativeGraphicsDevice NativeDevice => default;

    /// <summary>Whether this renderer can import external GPU surfaces of the specified <paramref name="kind"/>.</summary>
    /// <param name="kind">The native handle kind to query.</param>
    bool SupportsExternalTexture(ExternalTextureKind kind) => false;

    /// <summary>Imports a native GPU surface into the renderer as a zero-copy drawable texture.</summary>
    /// <param name="descriptor">The external surface descriptor.</param>
    /// <returns>The renderer texture identifier bound to the imported surface.</returns>
    TextureId ImportExternalTexture(in ExternalTextureDescriptor descriptor) =>
        throw new NotSupportedException("Importing external textures is not supported by this renderer.");

    /// <summary>
    /// The DRM format modifiers with which this renderer imports a <see cref="ExternalTextureKind.DmaBuf"/> of a format;
    /// empty when it imports none.
    /// </summary>
    /// <param name="pixelFormat">The surface's format.</param>
    ulong[] GetDmaBufModifiers(ExternalTexturePixelFormat pixelFormat) => [];

    /// <summary>Whether this renderer draws video textures (<see cref="CreateVideoTexture"/>).</summary>
    bool SupportsVideoTextures => false;

    /// <summary>
    /// Creates a video texture: drawn like any texture, written as 8-bit NV12 planes with
    /// <see cref="UpdateVideoTexture(TextureId, ReadOnlySpan{byte}, int, ReadOnlySpan{byte}, int, VideoColorimetry)"/> or
    /// as packed 8-bit YUY2 with <see cref="UpdateVideoTexture(TextureId, ReadOnlySpan{byte}, int, VideoColorimetry)"/>,
    /// and turned into RGB on the GPU before the next frame draws it.
    /// </summary>
    /// <param name="size">The size of the frames, in pixels.</param>
    /// <param name="format">How the frames' samples are laid out.</param>
    /// <exception cref="NotSupportedException"><see cref="SupportsVideoTextures"/> is not set.</exception>
    TextureId CreateVideoTexture(PixelSize size, VideoPixelFormat format) =>
        throw new NotSupportedException("This renderer does not draw video textures.");

    /// <summary>Writes a YUY2 video texture's next frame; the samples are copied before this returns.</summary>
    /// <param name="texture">A texture made by <see cref="CreateVideoTexture"/> in <see cref="VideoPixelFormat.Yuy2"/>.</param>
    /// <param name="packed">
    /// The samples: each row is pairs of pixels, four bytes a pair (Y'0, Cb, Y'1, Cr), (width + 1) / 2 pairs, rows
    /// <paramref name="stride"/> bytes apart.
    /// </param>
    /// <param name="stride">Bytes from one row to the next.</param>
    /// <param name="colorimetry">How the samples map to RGB.</param>
    /// <exception cref="NotSupportedException"><see cref="SupportsVideoTextures"/> is not set.</exception>
    void UpdateVideoTexture(TextureId texture, ReadOnlySpan<byte> packed, int stride, VideoColorimetry colorimetry) =>
        throw new NotSupportedException("This renderer does not draw video textures.");

    /// <summary>Writes a video texture's next frame; the planes are copied before this returns.</summary>
    /// <param name="texture">A texture made by <see cref="CreateVideoTexture"/>.</param>
    /// <param name="luma">The Y' plane: one byte per pixel, rows <paramref name="lumaStride"/> bytes apart.</param>
    /// <param name="lumaStride">Bytes from one luma row to the next.</param>
    /// <param name="chroma">The Cb Cr plane at half the size, rounded up: two bytes per pair, rows <paramref name="chromaStride"/> bytes apart.</param>
    /// <param name="chromaStride">Bytes from one chroma row to the next.</param>
    /// <param name="colorimetry">How the samples map to RGB.</param>
    /// <exception cref="NotSupportedException"><see cref="SupportsVideoTextures"/> is not set.</exception>
    void UpdateVideoTexture(TextureId texture, ReadOnlySpan<byte> luma, int lumaStride, ReadOnlySpan<byte> chroma, int chromaStride, VideoColorimetry colorimetry) =>
        throw new NotSupportedException("This renderer does not draw video textures.");

    /// <summary>
    /// Whether this renderer draws Android hardware buffers into video textures
    /// (<see cref="UpdateVideoTexture(TextureId, nint, PixelRect, VideoColorimetry)"/>): on Android with Vulkan.
    /// </summary>
    bool SupportsVideoHardwareBuffers => false;

    /// <summary>
    /// Draws an Android hardware buffer into a video texture on the GPU, converting it to RGB as it reads, without a copy
    /// through the CPU. The GPU work is submitted before this returns.
    /// </summary>
    /// <param name="texture">A texture made by <see cref="CreateVideoTexture"/>.</param>
    /// <param name="hardwareBuffer">An <c>AHardwareBuffer*</c> the GPU can sample, as an <c>AImageReader</c> made with
    /// <c>AHARDWAREBUFFER_USAGE_GPU_SAMPLED_IMAGE</c> gives; any format the device's Vulkan imports.</param>
    /// <param name="visible">The part of the buffer that is the frame, in the buffer's pixels (a decoder's crop).</param>
    /// <param name="colorimetry">How the buffer's Y'CbCr samples map to RGB (not used for a buffer of RGB pixels).</param>
    /// <returns>
    /// A sync file descriptor, which the caller now owns, that signals when the GPU has finished reading the buffer (to
    /// give the producer with it, as <c>AImage_deleteAsync</c> takes); or -1 when it has already finished.
    /// </returns>
    /// <exception cref="NotSupportedException"><see cref="SupportsVideoHardwareBuffers"/> is not set.</exception>
    int UpdateVideoTexture(TextureId texture, nint hardwareBuffer, PixelRect visible, VideoColorimetry colorimetry) =>
        throw new NotSupportedException("This renderer does not draw hardware buffers.");

    /// <summary>Replaces an existing imported external texture slot with a new native surface descriptor.</summary>
    /// <param name="texture">An existing texture handle returned by <see cref="ImportExternalTexture"/>.</param>
    /// <param name="descriptor">The replacement external surface descriptor.</param>
    void ReplaceExternalTexture(TextureId texture, in ExternalTextureDescriptor descriptor) =>
        throw new NotSupportedException("Replacing external textures is not supported by this renderer.");

    /// <summary>Whether this renderer can compile and run <paramref name="shader"/> inside a layer effect chain.</summary>
    /// <param name="shader">The custom fragment shader to query.</param>
    bool SupportsEffect(EffectShader shader) => false;
}
