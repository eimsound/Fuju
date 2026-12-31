using Fuju.Styling;

namespace Fuju.Graphics;

public sealed partial class PaintContext
{
    private BorderDasher? _borderDasher;
    private PathBuilder? _borderPath;

    /// <summary>
    /// Draws the border <see cref="FillQuad"/> draws inside a rectangle, cut into the dashes of <paramref name="style"/>: one
    /// path that holds a contour for each dash, snapped to device pixels as the quad is.
    /// </summary>
    internal void DrawBorder(Rect bounds, Color color, Edges widths, CornerRadii cornerRadii, BorderStyle style)
    {
        if (style.IsSolid)
        {
            FillQuad(bounds, default, color, widths, cornerRadii);
            return;
        }

        if (color.A <= 0)
            return;
        BorderDasher dasher = _borderDasher ??= new BorderDasher();
        PathBuilder path = (_borderPath ??= new PathBuilder()).Clear();
        float s = Scale * _k;
        if (_sink is { } sink)
        {
            CornerRadii radii = cornerRadii.Clamp(bounds.Width, bounds.Height);
            if (!dasher.Append(path, new Size(bounds.Width, bounds.Height), widths, radii, style, 1, s))
            {
                FillQuad(bounds, default, color, widths, cornerRadii);
                return;
            }

            if (path.Commands.IsEmpty)
                return;
            var paintPath = new PaintPath(null, path.Commands, path.Coordinates, FillRule.NonZero, new Point(bounds.X + _ix, bounds.Y + _iy), 1, float.NaN);
            PaintBrush brush = PaintBrush.SolidFill(color);
            sink.DrawPath(in paintPath, in brush);
            return;
        }

        if (!SceneRendering.IsSupported)
            return;
        Rect box = _subpixel ? TransformRect(bounds) : SnapRect(bounds);
        Edges snapped = _subpixel
            ? new Edges(widths.Left * s, widths.Top * s, widths.Right * s, widths.Bottom * s)
            : new Edges(SnapWidth(widths.Left * s), SnapWidth(widths.Top * s), SnapWidth(widths.Right * s), SnapWidth(widths.Bottom * s));
        if (!dasher.Append(path, new Size(box.Width, box.Height), snapped, cornerRadii.Scale(s).Clamp(box.Width, box.Height), style, s, 1))
        {
            FillQuad(bounds, default, color, widths, cornerRadii);
            return;
        }

        PathTriangulator triangles = _triangulator ??= new PathTriangulator();
        triangles.Reset();
        triangles.Append(path.Commands, path.Coordinates, 1, 1, 0, 0);
        triangles.EndPiece(evenOdd: false, 1);
        triangles.Finish();
        if (!triangles.Points.IsEmpty)
            AddPath(triangles.Bounds, box.X, box.Y, color, triangles.Pieces, triangles.Points);
    }
}
