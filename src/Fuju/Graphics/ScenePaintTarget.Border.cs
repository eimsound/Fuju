using Fuju.Styling;

namespace Fuju.Graphics;

internal sealed partial class ScenePaintTarget
{
    private BorderDasher? _borderDasher;
    private PathBuilder? _borderPath;

    /// <summary>One path that holds a contour for each dash, placed as the quad of a solid border is.</summary>
    internal override bool TryDrawBorder(Rect bounds, Color color, Edges widths, CornerRadii cornerRadii, BorderStyle style)
    {
        BorderDasher dasher = _borderDasher ??= new BorderDasher();
        PathBuilder path = (_borderPath ??= new PathBuilder()).Clear();
        float s = Scale * _k;
        Rect box = Place(bounds);
        var scaled = new Edges(widths.Left * s, widths.Top * s, widths.Right * s, widths.Bottom * s);
        if (!dasher.Append(path, new Size(box.Width, box.Height), scaled, cornerRadii.Scale(s).Clamp(box.Width, box.Height), style, s, 1))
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
            AddPath(triangles.Bounds, (float)(box.X - _ox), (float)(box.Y - _oy), color, triangles.Pieces, triangles.Points);
        return true;
    }
}
