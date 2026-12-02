namespace Fuju.Graphics;

/// <summary>
/// Strokes with round ends built as filled outlines, for shapes that must not need the stroker
/// (<see cref="PathStroker"/>, about 10 KB): the glyphs, and the controls that animate them or draw arcs. Every
/// contour runs clockwise (with y down), as a circle from <see cref="PathBuilder.AddCircle"/> does, so that pieces
/// that overlap add up under the non-zero rule.
/// </summary>
public static class PathOutlines
{
    /// <summary>
    /// The stroke of one line with round ends: a contour of two straight sides and two half circles of radius
    /// <paramref name="half"/>.
    /// </summary>
    public static void AddCapsule(PathBuilder builder, float x0, float y0, float x1, float y1, float half)
    {
        float dx = x1 - x0, dy = y1 - y0, length = MathF.Sqrt(dx * dx + dy * dy);
        if (!(length > 0))
        {
            builder.AddCircle(new Point(x0, y0), half);
            return;
        }

        float nx = -dy / length * half, ny = dx / length * half;
        // From the start's side on the left of the direction of travel (in y-down coordinates, -n), along it,
        // round the end, back along the other side and round the start: clockwise on screen.
        builder.MoveTo(x0 - nx, y0 - ny)
            .LineTo(x1 - nx, y1 - ny)
            .ArcTo(half, half, 0, false, true, x1 + nx, y1 + ny)
            .LineTo(x0 + nx, y0 + ny)
            .ArcTo(half, half, 0, false, true, x0 - nx, y0 - ny)
            .Close();
    }

    /// <summary>
    /// The stroke of a circular arc with round ends, <paramref name="half"/> either side of the circle: from
    /// <paramref name="startDegrees"/> (clockwise from the positive x axis, with y down) for <paramref name="sweepDegrees"/>
    /// clockwise, up to a whole turn, which is a ring without ends.
    /// </summary>
    public static void AddArcStroke(PathBuilder builder, Point centre, float radius, float half, float startDegrees, float sweepDegrees)
    {
        float inner = MathF.Max(0, radius - half), outer = radius + half;
        if (sweepDegrees >= 360)
        {
            builder.AddCircle(centre, outer);
            if (inner > 0)
                builder.AddArc(centre, inner, 0, -360).Close();
            return;
        }

        if (!(sweepDegrees > 0))
            return;
        float end = (startDegrees + sweepDegrees) * (MathF.PI / 180), start = startDegrees * (MathF.PI / 180);
        builder.AddArc(centre, outer, startDegrees, sweepDegrees);
        builder.ArcTo(half, half, 0, false, true, centre.X + inner * MathF.Cos(end), centre.Y + inner * MathF.Sin(end));
        builder.AddArc(centre, inner, startDegrees + sweepDegrees, -sweepDegrees);
        builder.ArcTo(half, half, 0, false, true, centre.X + outer * MathF.Cos(start), centre.Y + outer * MathF.Sin(start));
        builder.Close();
    }
}
