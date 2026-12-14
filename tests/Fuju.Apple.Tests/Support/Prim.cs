using Fuju.Graphics;

namespace Fuju.Apple.Tests.Support;

/// <summary>Shorthands for building primitives.</summary>
internal static class Prim
{
    public static Quad Quad(float x, float y, float w, float h, Color background, uint clip = 0) => new()
    {
        Bounds = new Rect(x, y, w, h),
        Background = background,
        Clip = clip,
    };

    public static Quad Rounded(float x, float y, float w, float h, Color background, CornerRadii radii) =>
        Quad(x, y, w, h, background) with { CornerRadii = radii };

    public static Quad Bordered(float x, float y, float w, float h, Color background, Color border, Edges widths, CornerRadii radii = default) =>
        Quad(x, y, w, h, background) with { BorderColor = border, BorderWidths = widths, CornerRadii = radii };

    public static MonoSprite Sprite(TextureId texture, Rect bounds, Rect source, Color color, uint clip = 0) => new()
    {
        Texture = texture,
        Bounds = bounds,
        Source = source,
        Color = color,
        Clip = clip,
    };
}
