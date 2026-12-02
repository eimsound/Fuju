using Fuju.Typography;
using Fuju.Typography.Rasterization;

namespace Fuju.Graphics;

/// <summary>Premultiplied RGBA8888 bitmap produced by <see cref="ColorPathRasterizer"/>.</summary>
internal readonly struct ColorPathBitmap(int width, int height, int left, int top, byte[] pixels)
{
    public int Width { get; } = width;
    public int Height { get; } = height;
    public int Left { get; } = left;
    public int Top { get; } = top;
    public byte[] Pixels { get; } = pixels;
}

/// <summary>
/// Rasterises a multi-colour and gradient <see cref="ColorPath"/> on the CPU using exact-area
/// <see cref="OutlineRasterizer"/> coverage masks combined with per-pixel straight-sRGB gradient evaluation
/// and source-over compositing.
/// </summary>
internal static class ColorPathRasterizer
{
    /// <summary>Rasterises <paramref name="path"/> at <paramref name="transform"/> into a trimmed premultiplied RGBA8888 bitmap.</summary>
    public static ColorPathBitmap Rasterize(
        OutlineRasterizer rasterizer,
        VectorPath path,
        ColorPath colorPath,
        in OutlineTransform transform,
        Rect window = default,
        float[]? scratchCanvas = null)
    {
        ColorPath.ColorShape[] shapes = colorPath.Shapes;
        if (shapes.Length == 0 || !float.IsFinite(transform.M11) || !float.IsFinite(transform.M22) ||
            transform.M11 == 0 || transform.M22 == 0)
            return default;

        bool windowed = !window.IsEmpty;
        int cropX = 0, cropY = 0, cropW = 0, cropH = 0, shiftX = 0, shiftY = 0;
        if (windowed)
        {
            if (!TryGetCropWindow(window, out cropX, out cropY, out cropW, out cropH))
                return default;
            shiftX = cropX - 1;
            shiftY = cropY - 1;
        }

        float scaleY = MathF.Abs(transform.M22);
        var masks = new GlyphBitmap[shapes.Length];
        int[] shadowPadX = new int[shapes.Length];
        int[] shadowPadY = new int[shapes.Length];
        float[] shadowSx = new float[shapes.Length];
        float[] shadowSy = new float[shapes.Length];
        float[] shadowSigma = new float[shapes.Length];

        int left = int.MaxValue, top = int.MaxValue, right = int.MinValue, bottom = int.MinValue;
        for (int i = 0; i < shapes.Length; i++)
        {
            ref readonly ColorPath.ColorShape shape = ref shapes[i];
            colorPath.GetShape(path, i, out ReadOnlySpan<byte> verbs, out ReadOnlySpan<float> coordinates);

            float sx = 0, sy = 0, sigma = 0;
            int padX = 0, padY = 0;
            if (shape.HasShadow && shape.ShadowSigma > 0 && shape.ShadowColor.A > 0)
            {
                sx = shape.ShadowDx * transform.M11;
                sy = shape.ShadowDy * transform.M22;
                sigma = shape.ShadowSigma * scaleY;
                int blurRad = (int)MathF.Ceiling(3f * sigma) + 1;
                padX = (int)MathF.Ceiling(MathF.Abs(sx)) + blurRad;
                padY = (int)MathF.Ceiling(MathF.Abs(sy)) + blurRad;
                shadowSx[i] = sx;
                shadowSy[i] = sy;
                shadowSigma[i] = sigma;
                shadowPadX[i] = blurRad;
                shadowPadY[i] = blurRad;
            }

            GlyphBitmap mask;
            if (windowed)
            {
                int shapeShiftX = shiftX - padX;
                int shapeShiftY = shiftY - padY;
                int winW = cropW + 2 + 2 * padX;
                int winH = cropH + 2 + 2 * padY;
                if (winW > OutlineRasterizer.MaxDimension || winH > OutlineRasterizer.MaxDimension)
                    return default;
                OutlineTransform winTransform = new(
                    transform.M11, transform.M12, transform.M21, transform.M22,
                    transform.OffsetX - shapeShiftX, transform.OffsetY - shapeShiftY);
                rasterizer.EvenOdd = shape.FillRule == FillRule.EvenOdd;
                rasterizer.SetWindow(new Rect(0, 0, winW, winH));
                try
                {
                    rasterizer.Begin(winTransform);
                    rasterizer.Append(verbs, coordinates);
                    mask = rasterizer.Finish();
                }
                finally
                {
                    rasterizer.ClearWindow();
                }

                if (mask.Width > 0 && mask.Height > 0)
                {
                    mask = new GlyphBitmap(mask.Width, mask.Height, mask.Left + shapeShiftX, mask.Top + shapeShiftY, mask.Coverage);
                }
            }
            else
            {
                rasterizer.EvenOdd = shape.FillRule == FillRule.EvenOdd;
                rasterizer.Begin(transform);
                rasterizer.Append(verbs, coordinates);
                mask = rasterizer.Finish();
            }

            masks[i] = mask;
            if (mask.Width <= 0 || mask.Height <= 0)
                continue;

            left = Math.Min(left, mask.Left);
            top = Math.Min(top, mask.Top);
            right = Math.Max(right, mask.Left + mask.Width);
            bottom = Math.Max(bottom, mask.Top + mask.Height);

            if (sigma > 0)
            {
                int ix = (int)MathF.Floor(sx);
                int iy = (int)MathF.Floor(sy);
                int blurRad = shadowPadX[i];
                left = Math.Min(left, mask.Left + ix - blurRad);
                top = Math.Min(top, mask.Top + iy - blurRad);
                right = Math.Max(right, mask.Left + mask.Width + ix + 1 + blurRad);
                bottom = Math.Max(bottom, mask.Top + mask.Height + iy + 1 + blurRad);
            }
        }

        if (windowed)
        {
            left = cropX;
            top = cropY;
            right = cropX + cropW;
            bottom = cropY + cropH;
        }

        if (right <= left || bottom <= top ||
            right - left > OutlineRasterizer.MaxDimension || bottom - top > OutlineRasterizer.MaxDimension)
            return default;

        int width = right - left;
        int height = bottom - top;
        int canvasFloats = width * height * 4;
        float[] canvas = scratchCanvas is not null && scratchCanvas.Length >= canvasFloats
            ? scratchCanvas
            : new float[canvasFloats];
        canvas.AsSpan(0, canvasFloats).Clear();

        float invScaleX = 1f / transform.M11;
        float invScaleY = 1f / transform.M22;
        float offX = transform.OffsetX;
        float offY = transform.OffsetY;

        for (int i = 0; i < shapes.Length; i++)
        {
            GlyphBitmap mask = masks[i];
            if (mask.Width <= 0 || mask.Height <= 0)
                continue;

            ref readonly ColorPath.ColorShape shape = ref shapes[i];
            if (shadowSigma[i] > 0)
            {
                CompositeShadow(canvas, width, height, left, top, in mask, shadowSx[i], shadowSy[i], shadowSigma[i], shape.ShadowColor);
            }

            CompositeShape(canvas, width, height, left, top, in mask, shape.Paints, offX, offY, invScaleX, invScaleY);
        }

        return PackAndTrim(canvas, width, height, left, top);
    }

    private static void CompositeShape(
        float[] canvas, int canvasW, int canvasH, int canvasLeft, int canvasTop,
        in GlyphBitmap mask, VectorPaint[] paints,
        float offX, float offY, float invScaleX, float invScaleY)
    {
        int x0 = Math.Max(canvasLeft, mask.Left);
        int y0 = Math.Max(canvasTop, mask.Top);
        int x1 = Math.Min(canvasLeft + canvasW, mask.Left + mask.Width);
        int y1 = Math.Min(canvasTop + canvasH, mask.Top + mask.Height);
        if (x1 <= x0 || y1 <= y0)
            return;

        if (paints.Length == 1 && paints[0].Kind == VectorPaint.KindSolid)
        {
            Color c = paints[0].SolidColor;
            if (c.A <= 0)
                return;
            float sa = c.A;
            float sr = c.R * sa;
            float sg = c.G * sa;
            float sb = c.B * sa;
            for (int gy = y0; gy < y1; gy++)
            {
                ReadOnlySpan<byte> covRow = mask.Coverage.AsSpan((gy - mask.Top) * mask.Width + (x0 - mask.Left), x1 - x0);
                int dstIdx = ((gy - canvasTop) * canvasW + (x0 - canvasLeft)) * 4;
                for (int k = 0; k < covRow.Length; k++, dstIdx += 4)
                {
                    byte covByte = covRow[k];
                    if (covByte == 0)
                        continue;
                    float cov = covByte * (1f / 255f);
                    BlendOver(canvas, dstIdx, sr * cov, sg * cov, sb * cov, sa * cov);
                }
            }

            return;
        }

        Span<PreparedPaint> prepared = paints.Length <= 8 ? stackalloc PreparedPaint[paints.Length] : new PreparedPaint[paints.Length];
        for (int p = 0; p < paints.Length; p++)
            prepared[p] = PreparePaint(paints[p]);

        for (int gy = y0; gy < y1; gy++)
        {
            float pathY = ((gy + 0.5f) - offY) * invScaleY;
            ReadOnlySpan<byte> covRow = mask.Coverage.AsSpan((gy - mask.Top) * mask.Width + (x0 - mask.Left), x1 - x0);
            int dstIdx = ((gy - canvasTop) * canvasW + (x0 - canvasLeft)) * 4;
            for (int k = 0; k < covRow.Length; k++, dstIdx += 4)
            {
                byte covByte = covRow[k];
                if (covByte == 0)
                    continue;
                float gx = x0 + k;
                float pathX = ((gx + 0.5f) - offX) * invScaleX;

                // Paints stacked on identical path geometry composite at full opacity before multiplying by coverage once.
                float pr = 0, pg = 0, pb = 0, pa = 0;
                for (int p = prepared.Length - 1; p >= 0; p--)
                {
                    EvaluatePaint(in prepared[p], paints[p], pathX, pathY, out float sr, out float sg, out float sb, out float sa);
                    if (sa <= 0)
                        continue;
                    float inv = 1f - pa;
                    pr += sr * inv;
                    pg += sg * inv;
                    pb += sb * inv;
                    pa += sa * inv;
                    if (pa >= 0.9999f)
                    {
                        pa = 1f;
                        break;
                    }
                }

                if (pa <= 0)
                    continue;
                float cov = covByte * (1f / 255f);
                BlendOver(canvas, dstIdx, pr * cov, pg * cov, pb * cov, pa * cov);
            }
        }
    }

    private static void BlendOver(float[] canvas, int idx, float sr, float sg, float sb, float sa)
    {
        float inv = 1f - sa;
        canvas[idx] = sr + canvas[idx] * inv;
        canvas[idx + 1] = sg + canvas[idx + 1] * inv;
        canvas[idx + 2] = sb + canvas[idx + 2] * inv;
        canvas[idx + 3] = sa + canvas[idx + 3] * inv;
    }

    private static void CompositeShadow(
        float[] canvas, int canvasW, int canvasH, int canvasLeft, int canvasTop,
        in GlyphBitmap mask, float sx, float sy, float sigma, Color shadowColor)
    {
        if (shadowColor.A <= 0 || sigma <= 0)
            return;

        int ix = (int)MathF.Floor(sx);
        int iy = (int)MathF.Floor(sy);
        float fx = sx - ix;
        float fy = sy - iy;
        int rad = Math.Min(64, (int)MathF.Ceiling(3f * sigma) + 1);
        int kLen = 2 * rad + 1;
        Span<float> kernelX = kLen <= 129 ? stackalloc float[kLen] : new float[kLen];
        Span<float> kernelY = kLen <= 129 ? stackalloc float[kLen] : new float[kLen];
        BuildGaussianKernel(kernelX, rad, sigma, fx);
        BuildGaussianKernel(kernelY, rad, sigma, fy);

        int blurW = mask.Width + 2 * rad + 1;
        int blurH = mask.Height;
        float[] horiz = new float[blurW * blurH];
        int maskLeftInBlur = rad;

        for (int y = 0; y < mask.Height; y++)
        {
            ReadOnlySpan<byte> srcRow = mask.Coverage.AsSpan(y * mask.Width, mask.Width);
            int dstRow = y * blurW;
            for (int x = 0; x < mask.Width; x++)
            {
                byte cov = srcRow[x];
                if (cov == 0)
                    continue;
                // Figma drop shadow filters convert SourceAlpha through hardAlpha before blurring.
                float v = cov >= 2 ? 1f : cov * 0.5f;
                int center = maskLeftInBlur + x;
                for (int k = -rad; k <= rad; k++)
                {
                    horiz[dstRow + center + k] += v * kernelX[k + rad];
                }
            }
        }

        int shadowLeft = mask.Left + ix - rad;
        int shadowTop = mask.Top + iy - rad;
        int shadowRight = shadowLeft + blurW;
        int shadowBottom = mask.Top + iy + mask.Height + rad + 1;
        int ox0 = Math.Max(canvasLeft, shadowLeft);
        int oy0 = Math.Max(canvasTop, shadowTop);
        int ox1 = Math.Min(canvasLeft + canvasW, shadowRight);
        int oy1 = Math.Min(canvasTop + canvasH, shadowBottom);
        if (ox1 <= ox0 || oy1 <= oy0)
            return;

        float ca = shadowColor.A;
        float cr = shadowColor.R * ca;
        float cg = shadowColor.G * ca;
        float cb = shadowColor.B * ca;

        for (int oy = oy0; oy < oy1; oy++)
        {
            int dstIdx = ((oy - canvasTop) * canvasW + (ox0 - canvasLeft)) * 4;
            int my = oy - (mask.Top + iy);
            int kMin = Math.Max(-rad, my - (mask.Height - 1));
            int kMax = Math.Min(rad, my);
            for (int ox = ox0; ox < ox1; ox++, dstIdx += 4)
            {
                int bx = ox - shadowLeft;
                float alpha = 0;
                for (int k = kMin; k <= kMax; k++)
                    alpha += horiz[(my - k) * blurW + bx] * kernelY[k + rad];
                if (alpha <= 1e-4f)
                    continue;
                if (alpha > 1f)
                    alpha = 1f;
                BlendOver(canvas, dstIdx, cr * alpha, cg * alpha, cb * alpha, ca * alpha);
            }
        }
    }

    private static void BuildGaussianKernel(Span<float> kernel, int rad, float sigma, float fracOffset)
    {
        float invTwoVar = -0.5f / (sigma * sigma);
        float sum = 0;
        for (int k = -rad; k <= rad; k++)
        {
            float d = k - fracOffset;
            float w = MathF.Exp(d * d * invTwoVar);
            kernel[k + rad] = w;
            sum += w;
        }

        if (sum > 0)
        {
            float invSum = 1f / sum;
            for (int i = 0; i < kernel.Length; i++)
                kernel[i] *= invSum;
        }
    }

    private readonly struct PreparedPaint
    {
        public readonly bool Degenerate;
        public readonly float A, B, C, D, E, F;

        public PreparedPaint(bool degenerate, float a, float b, float c, float d, float e, float f)
        {
            Degenerate = degenerate;
            A = a;
            B = b;
            C = c;
            D = d;
            E = e;
            F = f;
        }
    }

    private static PreparedPaint PreparePaint(VectorPaint paint)
    {
        switch (paint.Kind)
        {
            case VectorPaint.KindLinearGradient:
            {
                float dx = paint.P2 - paint.P0;
                float dy = paint.P3 - paint.P1;
                float len2 = dx * dx + dy * dy;
                if (len2 <= 1e-12f || !float.IsFinite(len2))
                    return new PreparedPaint(true, 0, 0, 0, 0, 0, 0);
                float inv = 1f / len2;
                float ux = dx * inv;
                float uy = dy * inv;
                float u0 = -(paint.P0 * ux + paint.P1 * uy);
                return new PreparedPaint(false, ux, uy, u0, 0, 0, 0);
            }

            case VectorPaint.KindRadialGradient:
            {
                float a = paint.P0, b = paint.P1, c = paint.P2, d = paint.P3, e = paint.P4, f = paint.P5;
                float det = a * d - b * c;
                if (MathF.Abs(det) <= 1e-12f || !float.IsFinite(det))
                    return new PreparedPaint(true, 0, 0, 0, 0, 0, 0);
                float inv = 1f / det;
                float ia = d * inv;
                float ib = -b * inv;
                float ic = -c * inv;
                float id = a * inv;
                float ie = -(ia * e + ic * f);
                float iF = -(ib * e + id * f);
                return new PreparedPaint(false, ia, ib, ic, id, ie, iF);
            }

            default:
                return default;
        }
    }

    private static void EvaluatePaint(
        in PreparedPaint prep, VectorPaint paint, float x, float y,
        out float r, out float g, out float b, out float a)
    {
        if (paint.Kind == VectorPaint.KindSolid)
        {
            Color c = paint.SolidColor;
            a = c.A;
            r = c.R * a;
            g = c.G * a;
            b = c.B * a;
            return;
        }

        GradientStop[] stops = paint.Stops!;
        Color sampled;
        if (prep.Degenerate)
        {
            sampled = stops[^1].Color;
        }
        else
        {
            float t;
            if (paint.Kind == VectorPaint.KindLinearGradient)
            {
                t = x * prep.A + y * prep.B + prep.C;
            }
            else
            {
                float u = x * prep.A + y * prep.C + prep.E;
                float v = x * prep.B + y * prep.D + prep.F;
                t = MathF.Sqrt(u * u + v * v);
            }

            sampled = SampleStops(stops, t);
        }

        a = sampled.A * paint.Opacity;
        r = sampled.R * a;
        g = sampled.G * a;
        b = sampled.B * a;
    }

    private static Color SampleStops(GradientStop[] stops, float t)
    {
        if (t <= stops[0].Offset)
            return stops[0].Color;
        int last = stops.Length - 1;
        if (t >= stops[last].Offset)
            return stops[last].Color;

        int i = 0;
        while (i + 1 < stops.Length && stops[i + 1].Offset <= t)
            i++;
        if (i >= last)
            return stops[last].Color;

        GradientStop s0 = stops[i];
        GradientStop s1 = stops[i + 1];
        float span = s1.Offset - s0.Offset;
        if (span <= 1e-6f)
            return s1.Color;
        float k = (t - s0.Offset) / span;
        return new Color(
            s0.Color.R + (s1.Color.R - s0.Color.R) * k,
            s0.Color.G + (s1.Color.G - s0.Color.G) * k,
            s0.Color.B + (s1.Color.B - s0.Color.B) * k,
            s0.Color.A + (s1.Color.A - s0.Color.A) * k);
    }

    private static ColorPathBitmap PackAndTrim(float[] canvas, int width, int height, int left, int top)
    {
        int firstRow = -1, lastRow = -1, firstCol = width, lastCol = -1;
        for (int y = 0; y < height; y++)
        {
            int rowBase = y * width * 4;
            for (int x = 0; x < width; x++)
            {
                float alpha = canvas[rowBase + x * 4 + 3];
                if (alpha * 255f + 0.5f >= 1f)
                {
                    if (firstRow < 0)
                        firstRow = y;
                    lastRow = y;
                    if (x < firstCol)
                        firstCol = x;
                    if (x > lastCol)
                        lastCol = x;
                }
            }
        }

        if (firstRow < 0)
            return default;

        int w = lastCol - firstCol + 1;
        int h = lastRow - firstRow + 1;
        var pixels = new byte[w * h * 4];
        int dst = 0;
        for (int y = firstRow; y <= lastRow; y++)
        {
            int src = (y * width + firstCol) * 4;
            for (int x = 0; x < w; x++, src += 4, dst += 4)
            {
                byte ba = ToByte(canvas[src + 3]);
                pixels[dst] = Math.Min(ba, ToByte(canvas[src]));
                pixels[dst + 1] = Math.Min(ba, ToByte(canvas[src + 1]));
                pixels[dst + 2] = Math.Min(ba, ToByte(canvas[src + 2]));
                pixels[dst + 3] = ba;
            }
        }

        return new ColorPathBitmap(w, h, left + firstCol, top + firstRow, pixels);

        static byte ToByte(float v)
        {
            if (v <= 0f)
                return 0;
            if (v >= 1f)
                return 255;
            return (byte)(v * 255f + 0.5f);
        }
    }

    private static bool TryGetCropWindow(Rect window, out int cropX, out int cropY, out int cropW, out int cropH)
    {
        float left = MathF.Floor(window.X);
        float top = MathF.Floor(window.Y);
        float right = MathF.Ceiling(window.Right);
        float bottom = MathF.Ceiling(window.Bottom);
        if (!float.IsFinite(left) || !float.IsFinite(top) || !float.IsFinite(right) || !float.IsFinite(bottom) ||
            MathF.Abs(left) > 1e7f || MathF.Abs(top) > 1e7f ||
            right - left > OutlineRasterizer.MaxDimension - 2 || bottom - top > OutlineRasterizer.MaxDimension - 2)
        {
            cropX = cropY = cropW = cropH = 0;
            return false;
        }

        cropX = (int)left;
        cropY = (int)top;
        cropW = (int)(right - left);
        cropH = (int)(bottom - top);
        return cropW > 0 && cropH > 0;
    }
}
