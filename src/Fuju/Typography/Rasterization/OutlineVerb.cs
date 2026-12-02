namespace Fuju.Typography.Rasterization;

/// <summary>One command of a glyph outline, as passed in bulk to <see cref="OutlineRasterizer.Append"/>.</summary>
public enum OutlineVerb : byte
{
    /// <summary>Starts a new contour at one point, closing the current one. Takes two coordinates.</summary>
    MoveTo,

    /// <summary>A straight line to one point. Takes two coordinates.</summary>
    LineTo,

    /// <summary>A quadratic Bézier curve through one control point to an end point. Takes four coordinates.</summary>
    QuadTo,

    /// <summary>A cubic Bézier curve through two control points to an end point. Takes six coordinates.</summary>
    CubicTo,

    /// <summary>Closes the current contour with a line back to its first point. Takes no coordinates.</summary>
    Close,
}
