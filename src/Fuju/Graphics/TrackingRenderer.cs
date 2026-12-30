namespace Fuju.Graphics;

/// <summary>
/// The renderer a window's atlases and external textures write through: it forwards everything to the window's
/// renderer and tells the window's <see cref="DamageTracker"/> which texels changed, which hashing a scene cannot see.
/// </summary>
/// <remarks>
/// Creating, importing, replacing and destroying a texture count as changing all of it: a renderer may hand a destroyed
/// texture's number to the next texture it creates, which a sprite of the last frame would otherwise seem to still draw.
/// <para>
/// With <c>exclusive</c>, the changes are the glyph atlas's: a glyph or colour path written where nothing the last scene
/// draws samples (its slots are only evicted when no sprite of that scene draws them). Only sprites painted in the same
/// frame can sample them, which lets a patched frame
/// (<see cref="DamageTracker.ComputePatched"/>) look at those alone.
/// </para>
/// </remarks>
internal sealed class TrackingRenderer(IRenderer inner, DamageTracker damage, bool exclusive = false) : IRenderer
{
    private readonly HashSet<uint> _mipmapped = [];

    /// <summary>The window's renderer.</summary>
    internal IRenderer Inner { get; } = inner;

    /// <inheritdoc/>
    public int MaxTextureSize => Inner.MaxTextureSize;

    /// <inheritdoc/>
    public bool SupportsMipmaps => Inner.SupportsMipmaps;

    /// <inheritdoc/>
    public NativeGraphicsDevice NativeDevice => Inner.NativeDevice;

    /// <inheritdoc/>
    public bool SupportsEffect(EffectShader shader) => Inner.SupportsEffect(shader);

    /// <inheritdoc/>
    public void Resize(PixelSize size) => Inner.Resize(size);

    /// <inheritdoc/>
    public void Render(Scene scene, Color clear) => Inner.Render(scene, clear);

    /// <inheritdoc/>
    public void Render(Scene scene, Color clear, FrameDamage damage) => Inner.Render(scene, clear, damage);

    /// <inheritdoc/>
    public void RenderToPixels(Scene scene, PixelSize size, Color clear, Span<byte> rgba) => Inner.RenderToPixels(scene, size, clear, rgba);

    /// <inheritdoc/>
    public TextureId CreateTexture(PixelSize size, TextureFormat format) => Changed(Inner.CreateTexture(size, format));

    /// <inheritdoc/>
    public TextureId CreateTexture(PixelSize size, TextureFormat format, bool mipmapped)
    {
        TextureId texture = Changed(Inner.CreateTexture(size, format, mipmapped));
        if (mipmapped)
            _mipmapped.Add(texture.Value);
        return texture;
    }

    /// <inheritdoc/>
    public void UpdateTexture(TextureId texture, int x, int y, int width, int height, ReadOnlySpan<byte> pixels)
    {
        Inner.UpdateTexture(texture, x, y, width, height, pixels);
        // A mipmapped texture's smaller levels are derived again from all of it, and a texel of one covers many of the
        // full-size level: every sprite drawing from it counts as changed.
        bool whole = width <= 0 || height <= 0 || (_mipmapped.Count > 0 && _mipmapped.Contains(texture.Value));
        damage.TextureChanged(texture, whole ? default : new PixelRect(x, y, width, height), exclusive);
    }

    /// <inheritdoc/>
    public void DestroyTexture(TextureId texture)
    {
        Inner.DestroyTexture(texture);
        _mipmapped.Remove(texture.Value);
        damage.TextureChanged(texture, default, exclusive);
    }

    /// <inheritdoc/>
    public bool SupportsExternalTexture(ExternalTextureKind kind) => Inner.SupportsExternalTexture(kind);

    /// <inheritdoc/>
    public ulong[] GetDmaBufModifiers(ExternalTexturePixelFormat pixelFormat) => Inner.GetDmaBufModifiers(pixelFormat);

    /// <inheritdoc/>
    public TextureId ImportExternalTexture(in ExternalTextureDescriptor descriptor) => Changed(Inner.ImportExternalTexture(in descriptor));

    /// <inheritdoc/>
    public void ReplaceExternalTexture(TextureId texture, in ExternalTextureDescriptor descriptor)
    {
        Inner.ReplaceExternalTexture(texture, in descriptor);
        damage.TextureChanged(texture, default, exclusive);
    }

    /// <inheritdoc/>
    public bool SupportsVideoTextures => Inner.SupportsVideoTextures;

    /// <inheritdoc/>
    public TextureId CreateVideoTexture(PixelSize size, VideoPixelFormat format) => Changed(Inner.CreateVideoTexture(size, format));

    /// <inheritdoc/>
    public void UpdateVideoTexture(TextureId texture, ReadOnlySpan<byte> packed, int stride, VideoColorimetry colorimetry)
    {
        Inner.UpdateVideoTexture(texture, packed, stride, colorimetry);
        damage.TextureChanged(texture, default);
    }

    /// <inheritdoc/>
    public void UpdateVideoTexture(TextureId texture, ReadOnlySpan<byte> luma, int lumaStride, ReadOnlySpan<byte> chroma, int chromaStride, VideoColorimetry colorimetry)
    {
        Inner.UpdateVideoTexture(texture, luma, lumaStride, chroma, chromaStride, colorimetry);
        damage.TextureChanged(texture, default);
    }

    /// <inheritdoc/>
    public bool SupportsVideoHardwareBuffers => Inner.SupportsVideoHardwareBuffers;

    /// <inheritdoc/>
    public int UpdateVideoTexture(TextureId texture, nint hardwareBuffer, PixelRect visible, VideoColorimetry colorimetry)
    {
        int fence = Inner.UpdateVideoTexture(texture, hardwareBuffer, visible, colorimetry);
        damage.TextureChanged(texture, default);
        return fence;
    }

    /// <summary>The renderer belongs to the window: the window disposes it, not its users.</summary>
    public void Dispose()
    {
    }

    private TextureId Changed(TextureId texture)
    {
        damage.TextureChanged(texture, default, exclusive);
        return texture;
    }
}
