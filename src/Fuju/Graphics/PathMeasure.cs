using System.Numerics;
using Fuju.Typography.Rasterization;

namespace Fuju.Graphics;

/// <summary>
/// Measures a path by its length: where the point a distance along it falls, and which way the path runs there. It is
/// what lays text, dashes or a moving marker along a curve.
/// </summary>
/// <remarks>
/// <para>
/// A measure flattens the path's curves into short straight pieces (to within a sixteenth of a logical pixel at the
/// scale given to <see cref="Reset(VectorPath, float)"/>) and keeps them with their running lengths, so a lookup is a
/// binary search. It measures the path's first contour only, as a vector animation's and SVG's <c>textPath</c> do: a
/// contour that was closed with <see cref="PathBuilder.Close"/> counts its closing line. Lengths and positions are in
/// the path's own units.
/// </para>
/// <para>
/// A measure is reused: <see cref="Reset(PathBuilder)"/> and <see cref="Reset(VectorPath, float)"/> keep the buffers
/// they grew, so measuring a path that changes every frame allocates nothing once they are as large as the path needs.
/// </para>
/// </remarks>
public sealed class PathMeasure
{
    private const float Tolerance = 1f / 16;
    private const int MaxSegments = 200; // Pieces of one curve.

    private float[] _xy = new float[64];     // The flattened contour's points, x then y.
    private float[] _along = new float[32];  // Each point's distance from the start.
    private int _count;
    private float _tolerance;

    /// <summary>The length of the path's first contour, in path units; 0 when it has none.</summary>
    public float Length => _count > 1 ? _along[_count - 1] : 0;

    /// <summary>Measures what a builder holds now.</summary>
    /// <param name="path">The path builder.</param>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
    public void Reset(PathBuilder path)
    {
        ArgumentNullException.ThrowIfNull(path);
        Flatten(path.Commands, path.Coordinates, 1);
    }

    /// <summary>Measures a path.</summary>
    /// <param name="path">The path.</param>
    /// <param name="scale">How many logical pixels a path unit is drawn as: curves are flattened finely enough for the
    /// pixels, so a path drawn large is measured more finely.</param>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="scale"/> is not above zero.</exception>
    public void Reset(VectorPath path, float scale = 1)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (!(scale > 0 && float.IsFinite(scale)))
            throw new ArgumentOutOfRangeException(nameof(scale), "The scale must be above zero.");
        Flatten(path.Commands, path.Coordinates, scale);
    }

    /// <summary>Finds the point a distance along the path and the direction the path runs there.</summary>
    /// <param name="distance">The distance from the path's start, in path units.</param>
    /// <param name="position">The point.</param>
    /// <param name="tangent">The unit vector along the path at the point: the direction of the flattened piece it falls on.</param>
    /// <param name="extend">Whether a distance before the start or past the end continues in a straight line along the
    /// first or the last piece's direction; otherwise there is no point there.</param>
    /// <returns>Whether there is a point at the distance: <see langword="false"/> when the path has no length, or the
    /// distance is outside it and <paramref name="extend"/> is not set.</returns>
    public bool TryGetPosition(float distance, out Point position, out Vector2 tangent, bool extend = false)
    {
        position = default;
        tangent = default;
        float length = Length;
        if (!(length > 0) || float.IsNaN(distance))
            return false;
        if (!extend && (distance < 0 || distance > length))
            return false;
        // The piece whose end is the first one at or past the distance.
        int lo = 1, hi = _count - 1;
        float clamped = Math.Clamp(distance, 0, length);
        while (lo < hi)
        {
            int mid = (lo + hi) >> 1;
            if (_along[mid] < clamped)
                lo = mid + 1;
            else
                hi = mid;
        }

        int i = lo;
        float ax = _xy[(i - 1) * 2], ay = _xy[((i - 1) * 2) + 1], bx = _xy[i * 2], by = _xy[(i * 2) + 1];
        float piece = _along[i] - _along[i - 1];
        tangent = new Vector2((bx - ax) / piece, (by - ay) / piece);
        float t = (distance - _along[i - 1]) / piece; // Outside [0, 1] only when extending.
        position = new Point(ax + ((bx - ax) * t), ay + ((by - ay) * t));
        return true;
    }

    private void Flatten(ReadOnlySpan<byte> verbs, ReadOnlySpan<float> coordinates, float scale)
    {
        _count = 0;
        _tolerance = Tolerance / scale;
        int c = 0;
        float x = 0, y = 0, startX = 0, startY = 0;
        bool started = false;
        foreach (byte verb in verbs)
        {
            switch ((OutlineVerb)verb)
            {
                case OutlineVerb.MoveTo:
                    if (started)
                        return; // The first contour only.
                    started = true;
                    x = startX = coordinates[c++];
                    y = startY = coordinates[c++];
                    Add(x, y);
                    break;
                case OutlineVerb.LineTo:
                    x = coordinates[c++];
                    y = coordinates[c++];
                    Add(x, y);
                    break;
                case OutlineVerb.QuadTo:
                {
                    float cx = coordinates[c++], cy = coordinates[c++], ex = coordinates[c++], ey = coordinates[c++];
                    float dx = x - (2 * cx) + ex, dy = y - (2 * cy) + ey;
                    int n = Pieces(0.25f * MathF.Sqrt((dx * dx) + (dy * dy)));
                    for (int k = 1; k < n; k++)
                    {
                        float t = (float)k / n, u = 1 - t;
                        Add((u * u * x) + (2 * u * t * cx) + (t * t * ex), (u * u * y) + (2 * u * t * cy) + (t * t * ey));
                    }

                    Add(x = ex, y = ey);
                    break;
                }

                case OutlineVerb.CubicTo:
                {
                    float c1x = coordinates[c++], c1y = coordinates[c++], c2x = coordinates[c++], c2y = coordinates[c++];
                    float ex = coordinates[c++], ey = coordinates[c++];
                    float d1x = x - (2 * c1x) + c2x, d1y = y - (2 * c1y) + c2y;
                    float d2x = c1x - (2 * c2x) + ex, d2y = c1y - (2 * c2y) + ey;
                    float dd = MathF.Sqrt(Math.Max((d1x * d1x) + (d1y * d1y), (d2x * d2x) + (d2y * d2y)));
                    int n = Pieces(0.75f * dd);
                    for (int k = 1; k < n; k++)
                    {
                        float t = (float)k / n, u = 1 - t;
                        float b0 = u * u * u, b1 = 3 * u * u * t, b2 = 3 * u * t * t, b3 = t * t * t;
                        Add((b0 * x) + (b1 * c1x) + (b2 * c2x) + (b3 * ex), (b0 * y) + (b1 * c1y) + (b2 * c2y) + (b3 * ey));
                    }

                    Add(x = ex, y = ey);
                    break;
                }

                case OutlineVerb.Close:
                    Add(startX, startY);
                    return;
            }
        }
    }

    // How many pieces keep a curve within the tolerance, given the bound on its deviation from a straight piece.
    private int Pieces(float deviation) =>
        deviation <= _tolerance ? 1 : Math.Min(MaxSegments, (int)MathF.Ceiling(MathF.Sqrt(deviation / _tolerance)));

    // Appends a point, unless it is where the contour already is: a piece needs a direction.
    private void Add(float x, float y)
    {
        if (_count > 0)
        {
            float px = _xy[(_count - 1) * 2], py = _xy[((_count - 1) * 2) + 1];
            float length = MathF.Sqrt(((x - px) * (x - px)) + ((y - py) * (y - py)));
            if (!(length > 0))
                return;
            if (_count * 2 == _xy.Length)
            {
                Array.Resize(ref _xy, _xy.Length * 2);
                Array.Resize(ref _along, _along.Length * 2);
            }

            _along[_count] = _along[_count - 1] + length;
        }
        else
        {
            _along[0] = 0;
        }

        _xy[_count * 2] = x;
        _xy[(_count * 2) + 1] = y;
        _count++;
    }
}
