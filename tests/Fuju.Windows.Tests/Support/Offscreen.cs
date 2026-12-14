using Fuju.Graphics;
using Fuju.Windows.Direct3D;

namespace Fuju.Windows.Tests.Support;

/// <summary>
/// Offscreen rendering for tests on a given adapter: <c>"hardware"</c> is the
/// default adapter the renderer uses, <c>"warp"</c> the WARP software rasteriser.
/// </summary>
internal static class OffscreenRenderer
{
    public const string Hardware = "hardware";
    public const string Warp = "warp";

    private static D3D11Context? s_warpContext;

    /// <summary>The WARP context shared by the tests.</summary>
    public static D3D11Context WarpContext => s_warpContext ??= D3D11Context.CreateWarp();

    /// <summary>Creates a renderer of its own on the given adapter.</summary>
    public static D3D11Renderer Create(string adapter) => adapter switch
    {
        Hardware => D3D11Renderer.CreateOffscreen(),
        Warp => D3D11Renderer.CreateOffscreen(WarpContext),
        _ => throw new ArgumentOutOfRangeException(nameof(adapter)),
    };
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
