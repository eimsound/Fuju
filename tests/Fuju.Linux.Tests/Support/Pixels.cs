using Fuju.Graphics;
using Fuju.Wgpu;

namespace Fuju.Linux.Tests.Support;

/// <summary>An 8-bit RGBA pixel.</summary>
internal readonly record struct Rgba(byte R, byte G, byte B, byte A)
{
    public override string ToString() => "(" + R + ", " + G + ", " + B + ", " + A + ")";
}

/// <summary>Read-back pixels of an offscreen render.</summary>
internal sealed class Image(int width, int height, byte[] rgba)
{
    public int Width { get; } = width;

    public int Height { get; } = height;

    /// <summary>The pixels: rows top to bottom, red, green, blue, alpha, premultiplied.</summary>
    public byte[] Bytes { get; } = rgba;

    public Rgba this[int x, int y]
    {
        get
        {
            int i = (y * Width + x) * 4;
            return new Rgba(Bytes[i], Bytes[i + 1], Bytes[i + 2], Bytes[i + 3]);
        }
    }
}

/// <summary>
/// Offscreen rendering for tests through one shared renderer per configuration: wgpu's Vulkan back end (lavapipe
/// where there is no GPU) and its GL back end (llvmpipe through EGL), each with the scene read from storage buffers and from
/// data textures (the GL ES 3.0 path).
/// </summary>
internal static class OffscreenRenderer
{
    public const string Vulkan = "vulkan";
    public const string Gl = "gl";
    public const string VulkanTexels = "vulkan-texels";
    public const string GlTexels = "gl-texels";

    private static readonly Dictionary<string, WgpuContext> s_contexts = [];

    /// <summary>The context of a configuration, created on first use and kept for the test run.</summary>
    public static WgpuContext ContextFor(string configuration)
    {
        if (!s_contexts.TryGetValue(configuration, out WgpuContext? context))
        {
            context = configuration switch
            {
                Vulkan => WgpuContext.CreateHeadless(WgpuBackend.Vulkan, false),
                Gl => WgpuContext.CreateHeadless(WgpuBackend.Gl, false),
                VulkanTexels => WgpuContext.CreateHeadless(WgpuBackend.Vulkan, true),
                GlTexels => WgpuContext.CreateHeadless(WgpuBackend.Gl, true),
                _ => throw new ArgumentOutOfRangeException(nameof(configuration)),
            };
            s_contexts[configuration] = context;
        }
        return context;
    }

    /// <summary>Creates a renderer of its own on a configuration's context.</summary>
    public static WgpuRenderer Create(string configuration) => WgpuRenderer.CreateOffscreen(ContextFor(configuration));

    /// <summary>Finishes the scene and renders it.</summary>
    public static Image Render(WgpuRenderer renderer, Scene scene, int width, int height, Color clear)
    {
        scene.Finish();
        byte[] pixels = new byte[width * height * 4];
        renderer.RenderToPixels(scene, new PixelSize(width, height), clear, pixels);
        return new Image(width, height, pixels);
    }
}

/// <summary>Shorthands for building primitives.</summary>
internal static class Prim
{
    public static Quad Quad(float x, float y, float w, float h, Color background, uint clip = 0) => new()
    {
        Bounds = new Rect(x, y, w, h),
        Background = background,
        Clip = clip,
    };

    public static Quad Rounded(float x, float y, float w, float h, Color background, CornerRadii radii)
    {
        Quad quad = Quad(x, y, w, h, background);
        quad.CornerRadii = radii;
        return quad;
    }

    public static Quad Bordered(float x, float y, float w, float h, Color background, Color border, Edges widths, CornerRadii radii = default)
    {
        Quad quad = Quad(x, y, w, h, background);
        quad.BorderColor = border;
        quad.BorderWidths = widths;
        quad.CornerRadii = radii;
        return quad;
    }

    public static MonoSprite Sprite(TextureId texture, Rect bounds, Rect source, Color color, uint clip = 0) => new()
    {
        Texture = texture,
        Bounds = bounds,
        Source = source,
        Color = color,
        Clip = clip,
    };
}
