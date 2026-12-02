using Fuju.Graphics;

namespace Fuju.Tests;

/// <summary>What a scene holds of its paths (<see cref="Scene.PathFills"/>), for tests.</summary>
internal static class ScenePaths
{
    /// <summary>The pieces of a scene's path.</summary>
    public static PathPiece[] Pieces(Scene scene, int index)
    {
        PathFill path = scene.PathFills[index];
        return scene.PathPieces.Slice((int)path.PieceStart, (int)path.PieceCount).ToArray();
    }

    /// <summary>The triangles' points of a scene's path, relative to its bounds.</summary>
    public static Point[] Points(Scene scene, int index)
    {
        PathFill path = scene.PathFills[index];
        int count = 0;
        foreach (PathPiece piece in Pieces(scene, index))
            count += (int)piece.VertexCount;
        return scene.PathVertices.Slice((int)path.VertexStart, count).ToArray();
    }

    /// <summary>What a scene's path's triangles cover, in the coordinates of its bounds; empty if it has none.</summary>
    public static Rect Ink(Scene scene, int index)
    {
        Point[] points = Points(scene, index);
        if (points.Length == 0)
            return default;
        float left = float.MaxValue, top = float.MaxValue, right = float.MinValue, bottom = float.MinValue;
        foreach (Point p in points)
        {
            left = MathF.Min(left, p.X);
            top = MathF.Min(top, p.Y);
            right = MathF.Max(right, p.X);
            bottom = MathF.Max(bottom, p.Y);
        }

        Rect bounds = scene.PathFills[index].Bounds;
        return new Rect(bounds.X + left, bounds.Y + top, right - left, bottom - top);
    }

    /// <summary>A scene's paths with their pieces and points, as text, for comparing two frames.</summary>
    public static string Describe(Scene scene)
    {
        var text = new System.Text.StringBuilder();
        for (int i = 0; i < scene.PathFills.Length; i++)
        {
            PathFill path = scene.PathFills[i];
            Rect b = path.Bounds;
            Color c = path.Color;
            text.Append(b.X).Append(',').Append(b.Y).Append(',').Append(b.Width).Append(',').Append(b.Height)
                .Append(" rgba ").Append(c.R).Append(',').Append(c.G).Append(',').Append(c.B).Append(',').Append(c.A)
                .Append(" clip ").Append(path.Clip).Append(':');
            foreach (PathPiece piece in Pieces(scene, i))
                text.Append(' ').Append(piece.VertexCount).Append('/').Append(piece.Flags).Append('/').Append(piece.Alpha);
            foreach (Point point in Points(scene, i))
                text.Append(' ').Append(point.X).Append(',').Append(point.Y);
            text.Append('\n');
        }

        return text.ToString();
    }
}
