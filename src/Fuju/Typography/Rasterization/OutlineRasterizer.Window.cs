namespace Fuju.Typography.Rasterization;

/// <summary>Rasterising only a window of an outline: the part of a huge path that can be seen.</summary>
public sealed partial class OutlineRasterizer
{
    private float[] _clipA = [];
    private float[] _clipB = [];
    private float[] _clipPoints = [];
    private int[] _clipStarts = [];

    /// <summary>Whether only <see cref="Window"/> is rasterised; see <see cref="SetWindow"/>.</summary>
    internal bool HasWindow { get; private set; }

    /// <summary>The rectangle, in device pixels, outside which nothing is rasterised while <see cref="HasWindow"/>.</summary>
    internal Rect Window { get; private set; }

    /// <summary>
    /// Rasterises, until <see cref="ClearWindow"/>, only what lies inside a rectangle of device pixels: each contour is
    /// clipped to it (Sutherland-Hodgman, which keeps the winding of everything inside, so coverage inside the rectangle is
    /// that of the whole outline), and the mask is at most the rectangle's size. For a path too large to rasterise whole;
    /// the rectangle should be on whole pixels, and a pixel wider than what is to be shown, so that no shown pixel lies on
    /// its edge.
    /// </summary>
    internal void SetWindow(Rect window)
    {
        HasWindow = true;
        Window = window;
    }

    /// <summary>Rasterises whole outlines again.</summary>
    internal void ClearWindow() => HasWindow = false;

    /// <summary>Clips every contour to <see cref="Window"/>, in place.</summary>
    private void ClipToWindow()
    {
        float left = Window.X, top = Window.Y, right = Window.X + Window.Width, bottom = Window.Y + Window.Height;
        int outCount = 0, outContours = 0;
        for (int c = 0; c < _contourCount; c++)
        {
            ContourRange(c, out int start, out int end);
            int n = end - start;
            if (n < 3)
                continue;
            Ensure(ref _clipA, n * 2 + 16);
            _points.AsSpan(start * 2, n * 2).CopyTo(_clipA);

            // Each edge of the rectangle in turn; a polygon of n points becomes at most n + 4.
            n = ClipEdge(_clipA, n, ref _clipB, 0, left, keepGreater: true);
            n = ClipEdge(_clipB, n, ref _clipA, 0, right, keepGreater: false);
            n = ClipEdge(_clipA, n, ref _clipB, 1, top, keepGreater: true);
            n = ClipEdge(_clipB, n, ref _clipA, 1, bottom, keepGreater: false);
            if (n < 3)
                continue;

            Ensure(ref _clipPoints, (outCount + n) * 2);
            if (_clipStarts.Length <= outContours)
                Array.Resize(ref _clipStarts, Math.Max(16, _clipStarts.Length * 2));
            _clipStarts[outContours++] = outCount;
            _clipA.AsSpan(0, n * 2).CopyTo(_clipPoints.AsSpan(outCount * 2));
            outCount += n;
        }

        (_points, _clipPoints) = (_clipPoints, _points);
        (_contourStarts, _clipStarts) = (_clipStarts, _contourStarts);
        if (_contourStarts.Length < 16)
            Array.Resize(ref _contourStarts, 16);
        if (_points.Length < 64)
            Array.Resize(ref _points, 64); // Growing doubles the length, which must not be zero.
        _pointCount = outCount;
        _contourCount = outContours;
    }

    /// <summary>Keeps the part of a closed polygon on one side of the line where coordinate <paramref name="axis"/> equals <paramref name="at"/>.</summary>
    private static int ClipEdge(float[] from, int n, ref float[] to, int axis, float at, bool keepGreater)
    {
        if (n == 0)
            return 0;
        Ensure(ref to, (n + 4) * 2);
        int count = 0;
        float px = from[(n - 1) * 2], py = from[(n - 1) * 2 + 1];
        bool pIn = Inside(axis == 0 ? px : py, at, keepGreater);
        for (int i = 0; i < n; i++)
        {
            float x = from[i * 2], y = from[i * 2 + 1];
            bool inside = Inside(axis == 0 ? x : y, at, keepGreater);
            if (inside != pIn)
            {
                // The crossing, exactly on the line.
                float t = axis == 0 ? (at - px) / (x - px) : (at - py) / (y - py);
                float cx = axis == 0 ? at : px + ((x - px) * t);
                float cy = axis == 0 ? py + ((y - py) * t) : at;
                Ensure(ref to, (count + 2) * 2);
                to[count * 2] = cx;
                to[count * 2 + 1] = cy;
                count++;
            }

            if (inside)
            {
                Ensure(ref to, (count + 1) * 2);
                to[count * 2] = x;
                to[count * 2 + 1] = y;
                count++;
            }

            px = x;
            py = y;
            pIn = inside;
        }

        return count;

        static bool Inside(float v, float at, bool keepGreater) => keepGreater ? v >= at : v <= at;
    }

    private static void Ensure(ref float[] array, int length)
    {
        if (array.Length < length)
            Array.Resize(ref array, Math.Max(length, array.Length * 2));
    }
}
