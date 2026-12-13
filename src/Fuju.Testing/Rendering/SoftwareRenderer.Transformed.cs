using Fuju.Graphics;

namespace Fuju.Testing;

// Primitives under a transform that is not a positive uniform scale with an offset (a turn, a skew, a mirror, an uneven
// scale): each is shaded in its own coordinates, as the GPU renderers shade it. The quad drawn is the primitive's rectangle
// grown by one target pixel on each side (MarginX and MarginY, in its own units), mapped to the target; at each pixel
// centre the point in the primitive's coordinates is found through the inverse map, and the shading function runs there
// with every length divided by the antialiasing width along the shape's normal at that point (Shading.AntialiasWidth),
// so that it measures in target pixels: exact for a straight edge under any affine map. The clip's box bounds the pixels,
// and its chain of shapes multiplies the coverage.
public sealed partial class SoftwareRenderer
{
    private readonly struct LocalFrame
    {
        public readonly DrawTransform Inverse;
        public readonly float MarginX;
        public readonly float MarginY;

        public LocalFrame(in DrawTransform transform)
        {
            Inverse = transform.Inverse();
            MarginX = MathF.Sqrt(Inverse.M11 * Inverse.M11 + Inverse.M21 * Inverse.M21);
            MarginY = MathF.Sqrt(Inverse.M12 * Inverse.M12 + Inverse.M22 * Inverse.M22);
        }

        public void Local(float px, float py, out float x, out float y)
        {
            x = Inverse.M11 * px + Inverse.M21 * py + Inverse.OffsetX;
            y = Inverse.M12 * px + Inverse.M22 * py + Inverse.OffsetY;
        }
    }

    /// <summary>The pixels of a pass whose centre may lie in a rectangle of the primitive's coordinates once mapped.</summary>
    private static bool CoverMapped(in Pass pass, in DrawTransform transform, float loX, float loY, float hiX, float hiY, in Rect clip,
        out int x0, out int y0, out int x1, out int y1)
    {
        Rect box = transform.Map(new Rect(loX, loY, hiX - loX, hiY - loY));
        return Cover(pass, box.X, box.Y, box.X + box.Width, box.Y + box.Height, clip, out x0, out y0, out x1, out y1);
    }

    private static Edges Divided(in Edges e, float w) => new(e.Left / w, e.Top / w, e.Right / w, e.Bottom / w);

    private static void DrawQuadTransformed(in Pass pass, in Quad quad, ReadOnlySpan<ClipRect> clips, uint clipIndex)
    {
        ref readonly ClipRect clip = ref clips[(int)clipIndex];
        var frame = new LocalFrame(clip.Transform);
        Rect b = quad.Bounds;
        float loX = b.X - frame.MarginX, loY = b.Y - frame.MarginY;
        float hiX = b.X + b.Width + frame.MarginX, hiY = b.Y + b.Height + frame.MarginY;
        if (!CoverMapped(pass, clip.Transform, loX, loY, hiX, hiY, clip.Bounds, out int x0, out int y0, out int x1, out int y1))
            return;
        bool clipped = clipIndex != 0 && clip.NeedsShape;
        for (int y = y0; y < y1; y++)
        {
            float py = pass.OriginY + y + 0.5f;
            for (int x = x0; x < x1; x++)
            {
                float px = pass.OriginX + x + 0.5f;
                frame.Local(px, py, out float lx, out float ly);
                if (lx < loX || lx >= hiX || ly < loY || ly >= hiY)
                    continue;
                Shading.RoundedRectNormal(lx, ly, b, quad.CornerRadii, out float nx, out float ny);
                float w = Shading.AntialiasWidth(frame.Inverse, nx, ny);
                Quad q = quad;
                q.Bounds = Shading.Divided(b, w);
                q.CornerRadii = Shading.Divided(quad.CornerRadii, w);
                q.BorderWidths = Divided(quad.BorderWidths, w);
                Rgba color = Shading.ShadeQuad(lx / w, ly / w, q);
                if (clipped)
                    color *= Shading.ClipChainCoverage(px, py, clips, clipIndex);
                pass.Target.Blend(x, y, color);
            }
        }
    }

    private static void DrawMonoSpriteTransformed(in Pass pass, in MonoSprite sprite, ReadOnlySpan<ClipRect> clips, uint clipIndex, in TextureEntry texture)
    {
        ref readonly ClipRect clip = ref clips[(int)clipIndex];
        var frame = new LocalFrame(clip.Transform);
        Rect b = sprite.Bounds;
        float loX = b.X - frame.MarginX, loY = b.Y - frame.MarginY;
        float hiX = b.X + b.Width + frame.MarginX, hiY = b.Y + b.Height + frame.MarginY;
        if (!CoverMapped(pass, clip.Transform, loX, loY, hiX, hiY, clip.Bounds, out int x0, out int y0, out int x1, out int y1))
            return;
        bool clipped = clipIndex != 0 && clip.NeedsShape;
        float scaleX = sprite.Source.Width / b.Width, scaleY = sprite.Source.Height / b.Height;
        float texLoX = sprite.Source.X + 0.5f, texLoY = sprite.Source.Y + 0.5f;
        float texHiX = MathF.Max(texLoX, sprite.Source.X + sprite.Source.Width - 0.5f);
        float texHiY = MathF.Max(texLoY, sprite.Source.Y + sprite.Source.Height - 0.5f);
        for (int y = y0; y < y1; y++)
        {
            float py = pass.OriginY + y + 0.5f;
            for (int x = x0; x < x1; x++)
            {
                float px = pass.OriginX + x + 0.5f;
                frame.Local(px, py, out float lx, out float ly);
                if (lx < loX || lx >= hiX || ly < loY || ly >= hiY)
                    continue;
                float tx = sprite.Source.X + (lx - b.X) * scaleX, ty = sprite.Source.Y + (ly - b.Y) * scaleY;
                float coverage = texture.Sample1(Math.Clamp(tx, texLoX, texHiX), Math.Clamp(ty, texLoY, texHiY));
                float alpha = sprite.Color.A * coverage * EdgeCoverage(lx, ly, b, default, frame);
                if (clipped)
                    alpha *= Shading.ClipChainCoverage(px, py, clips, clipIndex);
                pass.Target.Blend(x, y, new Rgba(sprite.Color.R * alpha, sprite.Color.G * alpha, sprite.Color.B * alpha, alpha));
            }
        }
    }

    private static void DrawPolySpriteTransformed(in Pass pass, in PolySprite sprite, ReadOnlySpan<ClipRect> clips, uint clipIndex, in TextureEntry texture)
    {
        ref readonly ClipRect clip = ref clips[(int)clipIndex];
        var frame = new LocalFrame(clip.Transform);
        Rect b = sprite.Bounds;
        float loX = b.X - frame.MarginX, loY = b.Y - frame.MarginY;
        float hiX = b.X + b.Width + frame.MarginX, hiY = b.Y + b.Height + frame.MarginY;
        if (!CoverMapped(pass, clip.Transform, loX, loY, hiX, hiY, clip.Bounds, out int x0, out int y0, out int x1, out int y1))
            return;
        bool clipped = clipIndex != 0 && clip.NeedsShape;
        float scaleX = sprite.Source.Width / b.Width, scaleY = sprite.Source.Height / b.Height;
        float firstX = sprite.Source.X, firstY = sprite.Source.Y;
        float lastX = sprite.Source.X + sprite.Source.Width - 1, lastY = sprite.Source.Y + sprite.Source.Height - 1;
        float texLoX = sprite.Source.X + 0.5f, texLoY = sprite.Source.Y + 0.5f;
        float texHiX = MathF.Max(texLoX, sprite.Source.X + sprite.Source.Width - 0.5f);
        float texHiY = MathF.Max(texLoY, sprite.Source.Y + sprite.Source.Height - 0.5f);
        for (int y = y0; y < y1; y++)
        {
            float py = pass.OriginY + y + 0.5f;
            for (int x = x0; x < x1; x++)
            {
                float px = pass.OriginX + x + 0.5f;
                frame.Local(px, py, out float lx, out float ly);
                if (lx < loX || lx >= hiX || ly < loY || ly >= hiY)
                    continue;
                float tx = sprite.Source.X + (lx - b.X) * scaleX, ty = sprite.Source.Y + (ly - b.Y) * scaleY;
                Rgba texel = sprite.Nearest != 0
                    ? texture.Read4((int)Math.Clamp(MathF.Floor(tx), firstX, lastX), (int)Math.Clamp(MathF.Floor(ty), firstY, lastY))
                    : texture.Sample4(Math.Clamp(tx, texLoX, texHiX), Math.Clamp(ty, texLoY, texHiY));
                float coverage = sprite.Tint.A * EdgeCoverage(lx, ly, b, sprite.CornerRadii, frame);
                if (clipped)
                    coverage *= Shading.ClipChainCoverage(px, py, clips, clipIndex);
                pass.Target.Blend(x, y, new Rgba(texel.R * sprite.Tint.R * coverage, texel.G * sprite.Tint.G * coverage, texel.B * sprite.Tint.B * coverage, texel.A * coverage));
            }
        }
    }

    /// <summary><c>edge_coverage</c>: the coverage of a pixel by a rounded rectangle in a primitive's coordinates.</summary>
    private static float EdgeCoverage(float lx, float ly, in Rect b, in CornerRadii radii, in LocalFrame frame)
    {
        Shading.RoundedRectNormal(lx, ly, b, radii, out float nx, out float ny);
        float w = Shading.AntialiasWidth(frame.Inverse, nx, ny);
        return Shading.Saturate(Shading.AntialiasThreshold - Shading.RoundedRectSdf(lx, ly, b, radii) / w);
    }

    private static void DrawShadowTransformed(in Pass pass, in ShadowPrimitive shadow, ReadOnlySpan<ClipRect> clips, uint clipIndex)
    {
        ref readonly ClipRect clip = ref clips[(int)clipIndex];
        var frame = new LocalFrame(clip.Transform);
        float loX, loY, hiX, hiY;
        if (shadow.Inset != 0)
        {
            loX = shadow.Bounds.X - frame.MarginX;
            loY = shadow.Bounds.Y - frame.MarginY;
            hiX = shadow.Bounds.X + shadow.Bounds.Width + frame.MarginX;
            hiY = shadow.Bounds.Y + shadow.Bounds.Height + frame.MarginY;
        }
        else
        {
            float reach = 3 * shadow.Sigma;
            loX = shadow.ShapeBounds.X - reach - frame.MarginX;
            loY = shadow.ShapeBounds.Y - reach - frame.MarginY;
            hiX = shadow.ShapeBounds.X + shadow.ShapeBounds.Width + reach + frame.MarginX;
            hiY = shadow.ShapeBounds.Y + shadow.ShapeBounds.Height + reach + frame.MarginY;
        }

        if (!CoverMapped(pass, clip.Transform, loX, loY, hiX, hiY, clip.Bounds, out int x0, out int y0, out int x1, out int y1))
            return;
        bool clipped = clipIndex != 0 && clip.NeedsShape;
        for (int y = y0; y < y1; y++)
        {
            float py = pass.OriginY + y + 0.5f;
            for (int x = x0; x < x1; x++)
            {
                float px = pass.OriginX + x + 0.5f;
                frame.Local(px, py, out float lx, out float ly);
                if (lx < loX || lx >= hiX || ly < loY || ly >= hiY)
                    continue;
                Shading.RoundedRectNormal(lx, ly, shadow.Bounds, shadow.CornerRadii, out float nx, out float ny);
                float w = Shading.AntialiasWidth(frame.Inverse, nx, ny);
                ShadowPrimitive s = shadow;
                s.Bounds = Shading.Divided(shadow.Bounds, w);
                s.CornerRadii = Shading.Divided(shadow.CornerRadii, w);
                s.ShapeBounds = Shading.Divided(shadow.ShapeBounds, w);
                s.ShapeRadii = Shading.Divided(shadow.ShapeRadii, w);
                s.Sigma = shadow.Sigma / w;
                float alpha = Shading.ShadowAlpha(lx / w, ly / w, s);
                if (clipped)
                    alpha *= Shading.ClipChainCoverage(px, py, clips, clipIndex);
                pass.Target.Blend(x, y, new Rgba(shadow.Color.R * alpha, shadow.Color.G * alpha, shadow.Color.B * alpha, alpha));
            }
        }
    }

    private static void DrawUnderlineTransformed(in Pass pass, in Underline underline, ReadOnlySpan<ClipRect> clips, uint clipIndex)
    {
        ref readonly ClipRect clip = ref clips[(int)clipIndex];
        var frame = new LocalFrame(clip.Transform);
        Rect b = underline.Bounds;
        float loX = b.X - frame.MarginX, loY = b.Y - frame.MarginY;
        float hiX = b.X + b.Width + frame.MarginX, hiY = b.Y + b.Height + frame.MarginY;
        if (!CoverMapped(pass, clip.Transform, loX, loY, hiX, hiY, clip.Bounds, out int x0, out int y0, out int x1, out int y1))
            return;
        bool clipped = clipIndex != 0 && clip.NeedsShape;
        for (int y = y0; y < y1; y++)
        {
            float py = pass.OriginY + y + 0.5f;
            for (int x = x0; x < x1; x++)
            {
                float px = pass.OriginX + x + 0.5f;
                frame.Local(px, py, out float lx, out float ly);
                if (lx < loX || lx >= hiX || ly < loY || ly >= hiY)
                    continue;
                Shading.RoundedRectNormal(lx, ly, b, default, out float nx, out float ny);
                float w = Shading.AntialiasWidth(frame.Inverse, nx, ny);
                Underline u = underline;
                u.Bounds = Shading.Divided(b, w);
                u.Thickness = underline.Thickness / w;
                u.Amplitude = underline.Amplitude / w;
                u.Wavelength = underline.Wavelength / w;
                float alpha = Shading.UnderlineAlpha(lx / w, ly / w, u) *
                    Shading.Saturate(Shading.AntialiasThreshold - Shading.RoundedRectSdf(lx / w, ly / w, u.Bounds, default));
                if (clipped)
                    alpha *= Shading.ClipChainCoverage(px, py, clips, clipIndex);
                pass.Target.Blend(x, y, new Rgba(underline.Color.R * alpha, underline.Color.G * alpha, underline.Color.B * alpha, alpha));
            }
        }
    }
}
