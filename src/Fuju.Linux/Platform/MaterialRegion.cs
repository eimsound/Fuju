namespace Fuju.Linux.Platform;

/// <summary>A rectangle in whole units of a compositor's region (surface-local on Wayland, window pixels on X11).</summary>
internal readonly struct RegionRect(int x, int y, int width, int height) : IEquatable<RegionRect>
{
    public int X { get; } = x;

    public int Y { get; } = y;

    public int Width { get; } = width;

    public int Height { get; } = height;

    public bool Equals(RegionRect other) => X == other.X && Y == other.Y && Width == other.Width && Height == other.Height;

    public override bool Equals(object? obj) => obj is RegionRect other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(X, Y, Width, Height);

    public override string ToString() => X.ToString() + "," + Y.ToString() + " " + Width.ToString() + "x" + Height.ToString();
}

/// <summary>
/// A rounded rectangle as the union of whole-unit rectangles that a compositor's blur region takes
/// (<c>wl_region</c>, <c>_KDE_NET_WM_BLUR_BEHIND_REGION</c>): neither protocol can describe a corner radius, so each
/// corner becomes a staircase of rows one unit high that stays inside the curve, and the rows between the corners are
/// one rectangle. The blur therefore never shows outside the content's rounded corners; at most it stops a unit short
/// of them.
/// </summary>
internal static class MaterialRegion
{
    /// <summary>The most rectangles <see cref="Build"/> writes for corner radii up to <paramref name="radius"/> units.</summary>
    public static int Capacity(float radius) => 2 * (int)MathF.Ceiling(Math.Max(0, radius)) + 1;

    /// <summary>
    /// Writes the rectangles of a rounded rectangle, in the units of its arguments (multiply logical pixels by the scale
    /// first where the region is in device pixels); returns how many. <paramref name="output"/> needs
    /// <see cref="Capacity"/> of the largest radius.
    /// </summary>
    public static int Build(Rect bounds, CornerRadii radii, Span<RegionRect> output)
    {
        int top = (int)MathF.Ceiling(bounds.Y), bottom = (int)MathF.Floor(bounds.Y + bounds.Height);
        if (bottom <= top || bounds.Width <= 0)
            return 0;

        // Radii no larger than the box allows, as the painter clamps them.
        float scaleDown = 1;
        scaleDown = Math.Min(scaleDown, Fit(radii.TopLeft + radii.TopRight, bounds.Width));
        scaleDown = Math.Min(scaleDown, Fit(radii.BottomLeft + radii.BottomRight, bounds.Width));
        scaleDown = Math.Min(scaleDown, Fit(radii.TopLeft + radii.BottomLeft, bounds.Height));
        scaleDown = Math.Min(scaleDown, Fit(radii.TopRight + radii.BottomRight, bounds.Height));
        float tl = radii.TopLeft * scaleDown, tr = radii.TopRight * scaleDown, br = radii.BottomRight * scaleDown, bl = radii.BottomLeft * scaleDown;

        int count = 0;
        int runStart = top, runLeft = 0, runRight = 0;
        bool inRun = false;
        for (int y = top; y < bottom; y++)
        {
            // The row's edge nearer the corner is its tightest: the top edge in the top corners, the bottom in the bottom ones.
            float left = bounds.X + Math.Max(Inset(tl, bounds.Y + tl - y), Inset(bl, y + 1 - (bounds.Y + bounds.Height - bl)));
            float right = bounds.X + bounds.Width - Math.Max(Inset(tr, bounds.Y + tr - y), Inset(br, y + 1 - (bounds.Y + bounds.Height - br)));
            int l = (int)MathF.Ceiling(left - 1e-4f), r = (int)MathF.Floor(right + 1e-4f);
            if (inRun && l == runLeft && r == runRight)
                continue;
            if (inRun && runRight > runLeft)
                output[count++] = new RegionRect(runLeft, runStart, runRight - runLeft, y - runStart);
            runStart = y;
            runLeft = l;
            runRight = r;
            inRun = true;
        }

        if (inRun && runRight > runLeft)
            output[count++] = new RegionRect(runLeft, runStart, runRight - runLeft, bottom - runStart);
        return count;
    }

    private static float Fit(float sum, float extent) => sum > extent && sum > 0 ? extent / sum : 1;

    /// <summary>How far a corner of radius <paramref name="r"/> cuts into a row at distance <paramref name="d"/> from the corner's centre line (positive inside the corner zone).</summary>
    private static float Inset(float r, float d)
    {
        if (r <= 0 || d <= 0)
            return 0;
        if (d >= r)
            return r;
        return r - MathF.Sqrt(r * r - d * d);
    }
}
