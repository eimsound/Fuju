using System.Runtime.CompilerServices;
using Fuju.Graphics;

namespace Fuju.Testing;

/// <summary>
/// The fragment functions of <c>shaders/metal/Fuju.metal</c>, line by line in C#. Each takes the window
/// position of a pixel centre and returns a premultiplied colour (or a coverage), with the same float
/// arithmetic as the shader, so that the software renderer and the GPU renderers can be compared numerically.
/// </summary>
internal static class Shading
{
    /// <summary><c>antialias_threshold</c> in the shader.</summary>
    internal const float AntialiasThreshold = 0.5f;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static float Saturate(float value) => value < 0 ? 0 : value > 1 ? 1 : value;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static float PickCornerRadius(float cx, float cy, in CornerRadii radii)
    {
        if (cx < 0)
            return cy < 0 ? radii.TopLeft : radii.BottomLeft;
        return cy < 0 ? radii.TopRight : radii.BottomRight;
    }

    internal static float RoundedRectSdfImpl(float x, float y, float radius)
    {
        if (radius == 0)
            return MathF.Max(x, y);
        float ox = MathF.Max(0, x), oy = MathF.Max(0, y);
        float outside = MathF.Sqrt(ox * ox + oy * oy);
        float inside = MathF.Min(0, MathF.Max(x, y));
        return outside + inside - radius;
    }

    internal static float RoundedRectSdf(float px, float py, in Rect bounds, in CornerRadii radii)
    {
        float hx = bounds.Width * 0.5f, hy = bounds.Height * 0.5f;
        float cx = px - (bounds.X + hx), cy = py - (bounds.Y + hy);
        float radius = PickCornerRadius(cx, cy, radii);
        float kx = MathF.Abs(cx) - hx, ky = MathF.Abs(cy) - hy;
        return RoundedRectSdfImpl(kx + radius, ky + radius, radius);
    }

    internal static float ClipCoverage(float px, float py, in ClipRect clip) =>
        Saturate(AntialiasThreshold - RoundedRectSdf(px, py, clip.Bounds, clip.CornerRadii));

    /// <summary>
    /// <c>rounded_rect_normal</c>: the direction a rounded rectangle's distance grows in at a point, the outward normal of
    /// its nearest edge or corner (unit length, the signs of the point's side).
    /// </summary>
    internal static void RoundedRectNormal(float px, float py, in Rect bounds, in CornerRadii radii, out float nx, out float ny)
    {
        float hx = bounds.Width * 0.5f, hy = bounds.Height * 0.5f;
        float cx = px - (bounds.X + hx), cy = py - (bounds.Y + hy);
        float radius = PickCornerRadius(cx, cy, radii);
        float kx = MathF.Abs(cx) - hx + radius, ky = MathF.Abs(cy) - hy + radius;
        float sx = cx < 0 ? -1 : 1, sy = cy < 0 ? -1 : 1;
        if (radius > 0 && kx > 0 && ky > 0)
        {
            float length = MathF.Sqrt(kx * kx + ky * ky);
            nx = sx * kx / length;
            ny = sy * ky / length;
        }
        else if (kx > ky)
        {
            nx = sx;
            ny = 0;
        }
        else
        {
            nx = 0;
            ny = sy;
        }
    }

    /// <summary>
    /// <c>antialias_width</c>: how many units of a frame one target pixel spans along a normal of that frame, for
    /// <paramref name="inverse"/>, the map from target pixels to the frame. A distance in the frame divided by it is a
    /// distance in target pixels, exact for a straight edge under any affine map.
    /// </summary>
    internal static float AntialiasWidth(in DrawTransform inverse, float nx, float ny)
    {
        float gx = nx * inverse.M11 + ny * inverse.M12, gy = nx * inverse.M21 + ny * inverse.M22;
        return MathF.Sqrt(gx * gx + gy * gy);
    }

    /// <summary><c>shape_coverage</c>: the coverage of a pixel by one clip entry's shape, in its own frame.</summary>
    internal static float ShapeCoverage(float px, float py, in ClipRect clip)
    {
        if (clip.Frame.IsIdentity)
            return Saturate(AntialiasThreshold - RoundedRectSdf(px, py, clip.Shape, clip.CornerRadii));
        ref readonly DrawTransform f = ref clip.Frame;
        float qx = f.M11 * px + f.M21 * py + f.OffsetX, qy = f.M12 * px + f.M22 * py + f.OffsetY;
        RoundedRectNormal(qx, qy, clip.Shape, clip.CornerRadii, out float nx, out float ny);
        float w = AntialiasWidth(f, nx, ny);
        return Saturate(AntialiasThreshold - RoundedRectSdf(qx, qy, clip.Shape, clip.CornerRadii) / w);
    }

    /// <summary><c>clip_coverage</c>: the coverage of a pixel by a clip entry's shape and those of the entries it chains to, the least of them.</summary>
    internal static float ClipChainCoverage(float px, float py, ReadOnlySpan<ClipRect> clips, uint index)
    {
        float coverage = 1;
        while (index != 0 && index < (uint)clips.Length)
        {
            ref readonly ClipRect clip = ref clips[(int)index];
            coverage = MathF.Min(coverage, ShapeCoverage(px, py, clip));
            index = clip.Outer < index ? clip.Outer : 0; // An earlier entry, so the walk ends.
        }

        return coverage;
    }

    /// <summary><c>is_aligned</c>: whether a rectangle's edges all lie between pixels, so that it covers each pixel wholly or not at all.</summary>
    internal static bool IsAligned(in Rect r)
    {
        float right = r.X + r.Width, bottom = r.Y + r.Height;
        return MathF.Floor(r.X) == r.X && MathF.Floor(r.Y) == r.Y && MathF.Floor(right) == right && MathF.Floor(bottom) == bottom;
    }

    /// <summary>Lengths divided by <paramref name="w"/>: a rectangle in the units a shading function measures in pixels.</summary>
    internal static Rect Divided(in Rect r, float w) => new(r.X / w, r.Y / w, r.Width / w, r.Height / w);

    internal static CornerRadii Divided(in CornerRadii r, float w) => new(r.TopLeft / w, r.TopRight / w, r.BottomRight / w, r.BottomLeft / w);

    internal static bool HasRadii(in CornerRadii r) => r.TopLeft != 0 || r.TopRight != 0 || r.BottomRight != 0 || r.BottomLeft != 0;

    private static float QuarterEllipseSdf(float x, float y, float rx, float ry)
    {
        float vx = x / rx, vy = y / ry;
        float unit = MathF.Sqrt(vx * vx + vy * vy) - 1;
        return unit * (rx + ry) * -0.5f;
    }

    /// <summary><c>shade_quad</c>: premultiplied colour of a quad at a pixel centre.</summary>
    internal static Rgba ShadeQuad(float px, float py, in Quad quad)
    {
        Rgba background = Rgba.Premultiply(quad.Background);

        float hx = quad.Bounds.Width * 0.5f, hy = quad.Bounds.Height * 0.5f;
        float cx = px - (quad.Bounds.X + hx), cy = py - (quad.Bounds.Y + hy);
        float cornerRadius = PickCornerRadius(cx, cy, quad.CornerRadii);

        float borderX = cx < 0 ? quad.BorderWidths.Left : quad.BorderWidths.Right;
        float borderY = cy < 0 ? quad.BorderWidths.Top : quad.BorderWidths.Bottom;
        float reducedX = borderX == 0 ? -AntialiasThreshold : borderX;
        float reducedY = borderY == 0 ? -AntialiasThreshold : borderY;

        float ctpX = MathF.Abs(cx) - hx, ctpY = MathF.Abs(cy) - hy;
        float cctpX = ctpX + cornerRadius, cctpY = ctpY + cornerRadius;
        bool nearRoundedCorner = cctpX >= 0 && cctpY >= 0;

        float innerX = ctpX + reducedX, innerY = ctpY + reducedY;
        bool beyondInner = innerX > 0 || innerY > 0;
        // Half a pixel inside the inner edge and the outer one: a borderless quad's edge is anti-aliased on both sides.
        bool withinInner = innerX < -AntialiasThreshold && innerY < -AntialiasThreshold &&
            ctpX <= -AntialiasThreshold && ctpY <= -AntialiasThreshold;

        if (withinInner && !nearRoundedCorner)
            return background;

        float outerSdf = RoundedRectSdfImpl(cctpX, cctpY, cornerRadius);

        float innerSdf;
        if (cctpX <= 0 || cctpY <= 0)
        {
            innerSdf = -MathF.Max(innerX, innerY);
        }
        else if (beyondInner)
        {
            innerSdf = -1;
        }
        else if (reducedX == reducedY)
        {
            innerSdf = -(outerSdf + reducedX);
        }
        else
        {
            float ex = MathF.Max(0, cornerRadius - reducedX), ey = MathF.Max(0, cornerRadius - reducedY);
            if (ex <= 0 || ey <= 0)
                innerSdf = -MathF.Max(innerX, innerY);
            else
                innerSdf = QuarterEllipseSdf(cctpX, cctpY, ex, ey);
        }

        Rgba color = background;
        float borderSdf = MathF.Max(innerSdf, outerSdf);
        if (borderSdf < AntialiasThreshold)
        {
            Rgba border = Rgba.Premultiply(quad.BorderColor);
            Rgba over = border + background * (1 - border.A);
            color = Rgba.Mix(background, over, Saturate(AntialiasThreshold - innerSdf));
        }

        return color * Saturate(AntialiasThreshold - outerSdf);
    }

    /// <summary><c>erf_approx</c>: Abramowitz and Stegun 7.1.26.</summary>
    internal static float Erf(float x)
    {
        float a = MathF.Abs(x);
        float t = 1 / (1 + 0.3275911f * a);
        float poly = ((((1.061405429f * t - 1.453152027f) * t + 1.421413741f) * t - 0.284496736f) * t + 0.254829592f) * t;
        float y = 1 - poly * MathF.Exp(-a * a);
        return x < 0 ? -y : y;
    }

    private static float RowCoverage(float x0, float x1, float px, float k)
    {
        if (x1 <= x0)
            return 0;
        return 0.5f * (Erf((x1 - px) * k) - Erf((x0 - px) * k));
    }

    private static float BandCoverage(float px, float py, float bandLo, float bandHi, float centreY, float r, float x0, float x1, float sigma, float k)
    {
        float lo = MathF.Max(bandLo, py - 3 * sigma);
        float hi = MathF.Min(bandHi, py + 3 * sigma);
        if (hi <= lo || r <= 0)
            return 0;

        float side = bandLo < centreY ? -1 : 1;
        float angleLo = MathF.Acos(MathF.Min(1, MathF.Abs(lo - centreY) / r));
        float angleHi = MathF.Acos(MathF.Min(1, MathF.Abs(hi - centreY) / r));
        float step = (angleHi - angleLo) / 6;
        float previousY = lo;
        float previous = Erf((lo - py) * k);
        float total = 0;
        for (int i = 1; i <= 6; i++)
        {
            float y = i == 6 ? hi : centreY + side * r * MathF.Cos(angleLo + step * i);
            float next = Erf((y - py) * k);
            float dy = MathF.Abs(0.5f * (previousY + y) - centreY);
            float inset = r - MathF.Sqrt(MathF.Max(0, r * r - dy * dy));
            total += 0.5f * MathF.Abs(next - previous) * RowCoverage(x0 + inset, x1 - inset, px, k);
            previous = next;
            previousY = y;
        }

        return total;
    }

    /// <summary><c>blurred_rounded_rect</c>: the coverage of a rounded rectangle blurred by a Gaussian.</summary>
    internal static float BlurredRoundedRect(float px, float py, in Rect rect, in CornerRadii radii, float sigma)
    {
        float x0 = rect.X, y0 = rect.Y, x1 = rect.X + rect.Width, y1 = rect.Y + rect.Height;
        if (rect.Width <= 0 || rect.Height <= 0)
            return 0;

        float k = 1 / (sigma * 1.41421356f);
        bool left = px < x0 + rect.Width * 0.5f;
        float limit = 0.5f * MathF.Min(rect.Width, rect.Height);
        float rTop = MathF.Min(left ? radii.TopLeft : radii.TopRight, limit);
        float rBottom = MathF.Min(left ? radii.BottomLeft : radii.BottomRight, limit);

        float middle = RowCoverage(x0, x1, px, k) * 0.5f * (Erf((y1 - rBottom - py) * k) - Erf((y0 + rTop - py) * k));
        float top = BandCoverage(px, py, y0, y0 + rTop, y0 + rTop, rTop, x0, x1, sigma, k);
        float bottom = BandCoverage(px, py, y1 - rBottom, y1, y1 - rBottom, rBottom, x0, x1, sigma, k);
        return Saturate(middle + top + bottom);
    }

    /// <summary><c>shadow_fragment</c> without the rounded clip: the shadow's alpha at a point.</summary>
    internal static float ShadowAlpha(float px, float py, in ShadowPrimitive shadow)
    {
        float box = Saturate(AntialiasThreshold - RoundedRectSdf(px, py, shadow.Bounds, shadow.CornerRadii));
        float shape = shadow.Sigma > 0
            ? BlurredRoundedRect(px, py, shadow.ShapeBounds, shadow.ShapeRadii, shadow.Sigma)
            : (shadow.ShapeBounds.Width > 0 && shadow.ShapeBounds.Height > 0
                ? Saturate(AntialiasThreshold - RoundedRectSdf(px, py, shadow.ShapeBounds, shadow.ShapeRadii))
                : 0);
        float alpha = shadow.Inset != 0 ? (1 - shape) * box : shape * (1 - box);
        return alpha * shadow.Color.A;
    }

    /// <summary><c>underline_fragment</c> without the rounded clip: the line's alpha at a point.</summary>
    internal static float UnderlineAlpha(float px, float py, in Underline underline)
    {
        float alpha = underline.Color.A * Saturate(AntialiasThreshold - RoundedRectSdf(px, py, underline.Bounds, default));
        if (underline.Wavy != 0)
        {
            float frequency = 6.28318531f / underline.Wavelength;
            float phase = (px - underline.Bounds.X) * frequency;
            float centre = underline.Bounds.Y + underline.Bounds.Height * 0.5f;
            float curve = centre + underline.Amplitude * MathF.Sin(phase);
            float slope = underline.Amplitude * frequency * MathF.Cos(phase);
            float distance = MathF.Abs(py - curve) / MathF.Sqrt(1 + slope * slope);
            alpha *= Saturate(underline.Thickness * 0.5f + AntialiasThreshold - distance);
        }

        return alpha;
    }
}

/// <summary>A float RGBA value, as a shader computes with it.</summary>
internal readonly struct Rgba
{
    public readonly float R;
    public readonly float G;
    public readonly float B;
    public readonly float A;

    public Rgba(float r, float g, float b, float a)
    {
        R = r;
        G = g;
        B = b;
        A = a;
    }

    public static Rgba Premultiply(Color c) => new(c.R * c.A, c.G * c.A, c.B * c.A, c.A);

    public static Rgba operator +(Rgba x, Rgba y) => new(x.R + y.R, x.G + y.G, x.B + y.B, x.A + y.A);

    public static Rgba operator *(Rgba x, float s) => new(x.R * s, x.G * s, x.B * s, x.A * s);

    public static Rgba Mix(Rgba x, Rgba y, float t) =>
        new(x.R + (y.R - x.R) * t, x.G + (y.G - x.G) * t, x.B + (y.B - x.B) * t, x.A + (y.A - x.A) * t);
}
