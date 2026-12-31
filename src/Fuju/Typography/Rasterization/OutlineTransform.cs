namespace Fuju.Typography.Rasterization;

/// <summary>
/// An affine map from outline coordinates to the rasteriser's device space: x to the right and y down,
/// in device pixels, with the glyph origin (on the baseline) at <c>(subpixelX, subpixelY)</c>.
/// </summary>
/// <remarks>
/// A point <c>(x, y)</c> maps to <c>(M11 * x + M21 * y + OffsetX, M12 * x + M22 * y + OffsetY)</c>.
/// Font outlines are y-up, so <see cref="ForFontUnits"/> negates y. A synthetic oblique is a nonzero
/// <see cref="M21"/>.
/// </remarks>
public readonly struct OutlineTransform : IEquatable<OutlineTransform>
{
    /// <summary>Creates a transform from its six coefficients.</summary>
    /// <param name="M11">How much device x changes per unit of outline x.</param>
    /// <param name="M12">How much device y changes per unit of outline x.</param>
    /// <param name="M21">How much device x changes per unit of outline y.</param>
    /// <param name="M22">How much device y changes per unit of outline y.</param>
    /// <param name="OffsetX">The device x of the outline's origin.</param>
    /// <param name="OffsetY">The device y of the outline's origin.</param>
    public OutlineTransform(float M11, float M12, float M21, float M22, float OffsetX, float OffsetY)
    {
        this.M11 = M11;
        this.M12 = M12;
        this.M21 = M21;
        this.M22 = M22;
        this.OffsetX = OffsetX;
        this.OffsetY = OffsetY;
    }

    /// <summary>How much device x changes per unit of outline x.</summary>
    public float M11 { get; init; }

    /// <summary>How much device y changes per unit of outline x.</summary>
    public float M12 { get; init; }

    /// <summary>How much device x changes per unit of outline y.</summary>
    public float M21 { get; init; }

    /// <summary>How much device y changes per unit of outline y.</summary>
    public float M22 { get; init; }

    /// <summary>The device x of the outline's origin.</summary>
    public float OffsetX { get; init; }

    /// <summary>The device y of the outline's origin.</summary>
    public float OffsetY { get; init; }

    /// <summary>
    /// The transform for an outline in font units (y up), drawn at a font size in logical pixels on a
    /// surface with <paramref name="scale"/> device pixels per logical pixel.
    /// </summary>
    /// <param name="unitsPerEm">The font's units per em.</param>
    /// <param name="size">The font size, in logical pixels per em.</param>
    /// <param name="scale">The device pixels per logical pixel.</param>
    /// <param name="subpixelX">The glyph origin's position inside its device pixel, from 0 up to but not including 1.</param>
    /// <param name="subpixelY">The glyph origin's position inside its device pixel, from 0 up to but not including 1.</param>
    public static OutlineTransform ForFontUnits(float unitsPerEm, float size, float scale, float subpixelX, float subpixelY)
    {
        float s = size * scale / unitsPerEm;
        return new OutlineTransform(s, 0, 0, -s, subpixelX, subpixelY);
    }

    /// <summary>The transform for an outline already scaled to device pixels with y up, as font outlines are.</summary>
    /// <param name="subpixelX">The glyph origin's position inside its device pixel, from 0 up to but not including 1.</param>
    /// <param name="subpixelY">The glyph origin's position inside its device pixel, from 0 up to but not including 1.</param>
    public static OutlineTransform ForPixelsYUp(float subpixelX, float subpixelY) => new(1, 0, 0, -1, subpixelX, subpixelY);

    /// <inheritdoc/>
    public bool Equals(OutlineTransform other) =>
        M11.Equals(other.M11) && M12.Equals(other.M12) && M21.Equals(other.M21) && M22.Equals(other.M22) &&
        OffsetX.Equals(other.OffsetX) && OffsetY.Equals(other.OffsetY);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is OutlineTransform other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(M11, M12, M21, M22, OffsetX, OffsetY);

    /// <summary>Whether two transforms are equal.</summary>
    public static bool operator ==(OutlineTransform left, OutlineTransform right) => left.Equals(right);

    /// <summary>Whether two transforms differ.</summary>
    public static bool operator !=(OutlineTransform left, OutlineTransform right) => !left.Equals(right);
}
