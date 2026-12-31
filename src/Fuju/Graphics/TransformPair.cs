namespace Fuju.Graphics;

/// <summary>
/// A paint-time transform, as the <c>PushTransform</c> overloads of <see cref="PaintContext"/> and a node's style describe
/// it to a <see cref="PaintTarget"/>: the value it is painted at (laid out, rasterised) and the one it is shown at.
/// </summary>
/// <remarks>
/// Both maps apply about the pivot, in the coordinates of the node being painted: a point <c>p</c> goes to
/// <c>pivot + L (p − pivot) + offset</c>. A translation with a positive uniform scale is kept apart from any other map
/// (<see cref="IsScaleTranslate"/>), since a scene paints it in place instead of drawing through it.
/// </remarks>
internal readonly struct TransformPair
{
    private TransformPair(in AffineTransform painted, in AffineTransform shown, Point pivot, bool isScaleTranslate, bool isSettled)
    {
        Painted = painted;
        Shown = shown;
        Pivot = pivot;
        IsScaleTranslate = isScaleTranslate;
        IsSettled = isSettled;
    }

    /// <summary>The map what follows is painted under.</summary>
    public AffineTransform Painted { get; }

    /// <summary>The map what follows is shown under.</summary>
    public AffineTransform Shown { get; }

    /// <summary>
    /// The point both maps apply about: the node's coordinates that are the maps' zero, and for a translation and scale
    /// (<see cref="IsScaleTranslate"/>) the point that stays where it is.
    /// </summary>
    public Point Pivot { get; }

    /// <summary>Whether both maps are a translation (the offset) and one scale for both axes (<c>M11</c>).</summary>
    public bool IsScaleTranslate { get; }

    /// <summary>Whether the transform was given as one value, painted and shown alike.</summary>
    public bool IsSettled { get; }

    /// <summary>A translation, then a uniform scale about a pivot, shown as it is painted.</summary>
    public static TransformPair Settled(float translateX, float translateY, float scale, Point pivot)
    {
        var value = new AffineTransform(scale, 0, 0, scale, translateX, translateY);
        return new(value, value, pivot, isScaleTranslate: true, isSettled: true);
    }

    /// <summary>A translation, then a uniform scale about a pivot, painted at one value and shown at another.</summary>
    public static TransformPair Shifting(float translateX, float translateY, float scale, Point pivot,
        float shownTranslateX, float shownTranslateY, float shownScale) =>
        new(new AffineTransform(scale, 0, 0, scale, translateX, translateY),
            new AffineTransform(shownScale, 0, 0, shownScale, shownTranslateX, shownTranslateY),
            pivot, isScaleTranslate: true, isSettled: false);

    /// <summary>Affine maps, which are taken as a translation and a scale where both are no more than that.</summary>
    public static TransformPair Of(in AffineTransform painted, in AffineTransform shown)
    {
        bool isScaleTranslate = IsPositiveScaleTranslate(painted) && IsPositiveScaleTranslate(shown);
        return new(painted, shown, default, isScaleTranslate, isSettled: painted == shown);
    }

    /// <summary>The transform about its pivot moved, as the coordinates it was given in start there.</summary>
    public TransformPair Placed(float x, float y) => new(Painted, Shown, new Point(Pivot.X + x, Pivot.Y + y), IsScaleTranslate, IsSettled);

    private static bool IsPositiveScaleTranslate(in AffineTransform t) =>
        t.M12 == 0 && t.M21 == 0 && t.M11 == t.M22 && t.M11 > 0 && float.IsFinite(t.M11);
}
