using Fuju.Styling;

namespace Fuju.Graphics;

internal sealed partial class ScenePaintTarget
{
    private BorderDasher? _borderDasher;
    private PathBuilder? _borderPath;

    /// <summary>One path that holds a contour for each dash, snapped to device pixels as the quad of a solid border is.</summary>
    internal override bool TryDrawBorder(Rect bounds, Color color, Edges widths, CornerRadii cornerRadii, BorderStyle style)
    {
        BorderDasher dasher = _borderDasher ??= new BorderDasher();
        PathBuilder path = (_borderPath ??= new PathBuilder()).Clear();
        float s = Scale * _k;
        Rect box = _subpixel ? TransformRect(bounds) : SnapRect(bounds);
        Edges snapped = _subpixel
            ? new Edges(widths.Left * s, widths.Top * s, widths.Right * s, widths.Bottom * s)
            : new Edges(SnapWidth(widths.Left * s), SnapWidth(widths.Top * s), SnapWidth(widths.Right * s), SnapWidth(widths.Bottom * s));
        if (!dasher.Append(path, new Size(box.Width, box.Height), snapped, cornerRadii.Scale(s).Clamp(box.Width, box.Height), style, s, 1))
        {
            if (widths.Left > 0 || widths.Top > 0 || widths.Right > 0 || widths.Bottom > 0)
                FillQuad(bounds, default, color, widths, cornerRadii);
            return true;
        }

        PathTriangulator triangles = _triangulator ??= new PathTriangulator();
        triangles.Reset();
        triangles.Append(path.Commands, path.Coordinates, 1, 1, 0, 0);
        triangles.EndPiece(evenOdd: false, 1);
        triangles.Finish();
        if (!triangles.Points.IsEmpty)
            AddPath(triangles.Bounds, box.X, box.Y, color, triangles.Pieces, triangles.Points);
        return true;
    }
}
