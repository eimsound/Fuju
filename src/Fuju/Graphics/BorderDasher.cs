using Fuju.Styling;

namespace Fuju.Graphics;

/// <summary>
/// Cuts a border into dashes: closed contours, one for each dash, that together are the part of the solid border's shape the
/// dashes cover, for the non-zero rule to fill.
/// </summary>
/// <remarks>
/// The border is followed clockwise as a run of points on its outer edge, each with the point of the inner edge across from
/// it, so a cut between them crosses the border squarely along a side and radially round a corner. Lengths are measured half
/// way between the two edges. Sides without a width separate runs; the corner towards such a side narrows to nothing, as the
/// quad's border does.
/// </remarks>
internal sealed class BorderDasher
{
    private Point[] _outer = new Point[64];
    private Point[] _inner = new Point[64];
    private float[] _widths = new float[64];
    private float[] _at = new float[64]; // The length of the run up to each point.
    private int _count;
    private float _origin; // Where on the run a pattern starts.
    private PathBuilder _path = null!;

    /// <summary>Appends the dashes of a border inside a box at the origin to <paramref name="path"/>.</summary>
    /// <param name="path">What the contours are added to.</param>
    /// <param name="size">The size of the box.</param>
    /// <param name="widths">The border's widths.</param>
    /// <param name="radii">The box's corner radii, clamped to it.</param>
    /// <param name="style">The style, not a solid one.</param>
    /// <param name="logical">Units per logical pixel.</param>
    /// <param name="device">Device pixels per unit.</param>
    /// <returns>Whether the border has dashes to see; if not, nothing was added and it is drawn whole.</returns>
    public bool Append(PathBuilder path, Size size, Edges widths, CornerRadii radii, BorderStyle style, float logical, float device)
    {
        float top = MathF.Max(0, widths.Top), right = MathF.Max(0, widths.Right), bottom = MathF.Max(0, widths.Bottom), left = MathF.Max(0, widths.Left);
        if (left + right >= size.Width || top + bottom >= size.Height)
            return false;
        if (style.Pattern is { } dashes)
        {
            float period = dashes.Length * logical * device;
            if (!(period >= 0.25f) || !float.IsFinite(period))
                return false; // Too fine to see.
        }

        _path = path;
        ReadOnlySpan<float> sides = [top, right, bottom, left];
        ReadOnlySpan<float> corners = [radii.TopRight, radii.BottomRight, radii.BottomLeft, radii.TopLeft];
        bool closed = top > 0 && right > 0 && bottom > 0 && left > 0;
        Span<float> middles = stackalloc float[4];
        for (int first = 0; first < 4; first++)
        {
            if (!(sides[first] > 0) || !closed && sides[(first + 3) & 3] > 0)
                continue;
            int count = 1;
            while (count < 4 && sides[(first + count) & 3] > 0)
                count++;

            _count = 0;
            if (!closed)
                Corner(size, (first + 3) & 3, sides, corners, device, runStarts: true);
            for (int i = 0; i < count; i++)
                middles[i] = Corner(size, (first + i) & 3, sides, corners, device, runStarts: false);
            float length;
            _origin = 0;
            if (closed)
            {
                // A pattern starts where the top side does: at its corner, or where a round corner ends.
                _origin = corners[3] > 0 ? _at[_count - 1] : middles[3];

                // Once more round, so that a dash over the start is a range like any other.
                int points = _count;
                Add(_outer[0], _inner[0], _widths[0]);
                length = _at[points];
                for (int i = 1; i < points; i++)
                    Add(_outer[i], _inner[i], _widths[i]);
                Add(_outer[0], _inner[0], _widths[0]);
            }
            else
            {
                length = _at[_count - 1];
            }

            if (style.Pattern is { } pattern)
            {
                Pattern(pattern, style.Cap, logical, closed, length);
            }
            else
            {
                for (int i = 0; i < count; i++)
                {
                    bool startsFree = !closed && i == 0, endsFree = !closed && i == count - 1;
                    float from = i > 0 ? middles[i - 1] : closed ? middles[3] : 0;
                    float to = endsFree ? length : closed && i == 0 ? middles[0] + length : middles[i];
                    Side(style.Dashes == BorderDashes.Dotted, sides[(first + i) & 3], from, to, startsFree, endsFree, logical, device);
                }
            }

            if (closed)
                break;
        }

        return true;
    }

    /// <summary>One side of a dashed or dotted border, with a whole number of dashes between the middles of its corners.</summary>
    private void Side(bool dotted, float width, float from, float to, bool startsFree, bool endsFree, float logical, float device)
    {
        // Source: Chromium's StyledStrokeData (third_party/blink/renderer/platform/graphics/styled_stroke_data.cc), which
        // draws dashes of three widths two apart, or of two widths one apart from 3 px on, and dots a width apart.
        bool thick = width >= 3 * logical;
        float dash = dotted ? width : thick ? 2 * width : 3 * width;
        float gap = dotted || thick ? width : 2 * width;
        bool round = dotted && width * device >= 3;

        // A side that ends free ends with a whole dash, one that meets another with half of the dash they share.
        float length = to - from, ends = ((startsFree ? 1 : 0) + (endsFree ? 1 : 0)) * dash / 2;
        int count = (int)MathF.Round((length - ends) / (dash + gap));
        if (count < 1)
        {
            if (round)
                Dot((from + to) / 2);
            else
                Slice(from, to);
            return;
        }

        float stretch = length / (count * (dash + gap) + ends);
        dash *= stretch;
        float period = dash + gap * stretch, start = startsFree ? from : from - dash / 2;
        for (int i = 0; i <= count; i++)
        {
            float a = start + i * period;
            if (!round)
                Slice(MathF.Max(from, a), MathF.Min(to, a + dash));
            else if (i > 0 || startsFree)
                Dot(a + dash / 2); // The dot on the corner before is the last of the side before.
        }
    }

    /// <summary>The dashes of a pattern along the whole run.</summary>
    private void Pattern(DashPattern pattern, StrokeCap cap, float logical, bool closed, float length)
    {
        ReadOnlySpan<float> intervals = pattern.Intervals;
        float period = pattern.Length * logical;
        float phase = pattern.Offset * logical % period;
        if (phase < 0)
            phase += period;

        // On a closed border the dash that is on where the run ends goes on through its start.
        float head = closed ? OnFor(intervals, logical, phase) : 0;
        if (closed && !(head > 0 && OnFor(intervals, logical, (phase + length) % period) > 0))
            head = 0;
        if (head >= length)
        {
            Slice(0, length);
            return;
        }

        float position = -phase;
        bool joined = head == 0;
        for (int i = 0; position < length; i = (i + 2) % intervals.Length)
        {
            float a = position, b = a + intervals[i] * logical;
            position = b + intervals[i + 1] * logical;
            if (b < 0 || b == 0 && a < 0 || head > 0 && a <= 0)
                continue;
            a = MathF.Max(a, 0);
            if (b >= length)
            {
                b = length + head;
                joined = true;
            }

            Dash(a, b, cap, closed, length);
        }

        if (!joined)
            Dash(0, head, cap, closed, length); // Rounding ended the last dash short of the start.
    }

    /// <summary>How much of a dash is left at a point of the pattern; zero in a gap.</summary>
    private static float OnFor(ReadOnlySpan<float> intervals, float logical, float phase)
    {
        for (int i = 0; i < intervals.Length; i++)
        {
            float interval = intervals[i] * logical;
            if (phase < interval)
                return (i & 1) == 0 ? interval - phase : 0;
            phase -= interval;
        }

        return 0;
    }

    private void Dash(float a, float b, StrokeCap cap, bool closed, float length)
    {
        a += _origin;
        b += _origin;
        if (a >= length && closed)
        {
            a -= length;
            b -= length;
        }

        if (cap == StrokeCap.Round)
        {
            if (!closed)
            {
                // The disc at the end of a run lies inside it.
                a = MathF.Max(a, MathF.Min(WidthAt(0), length) / 2);
                b = MathF.Max(a, MathF.Min(b, length - MathF.Min(WidthAt(length), length) / 2));
            }

            Dot(a);
            if (b > a)
                Dot(b);
        }
        else if (cap == StrokeCap.Square)
        {
            a -= WidthAt(a) / 2;
            b += WidthAt(b) / 2;
            if (!closed)
            {
                a = MathF.Max(0, a);
                b = MathF.Min(length, b);
            }
            else if (a < 0)
            {
                a += length;
                b += length;
            }
        }

        if (closed)
            b = MathF.Min(b, a + length);
        Slice(a, b);
    }

    /// <summary>The part of the border between two lengths along the run, as one contour.</summary>
    private void Slice(float a, float b)
    {
        if (!(b > a))
            return;
        int start = At(a, out float t), end = At(b, out float u);
        Point point = Lerp(_outer, start, t);
        _path.MoveTo(point.X, point.Y);
        for (int i = start + 1; i <= end; i++)
            LineTo(_outer[i]);
        LineTo(Lerp(_outer, end, u));
        LineTo(Lerp(_inner, end, u));
        for (int i = end; i > start; i--)
            LineTo(_inner[i]);
        LineTo(Lerp(_inner, start, t));
        _path.Close();
    }

    private void LineTo(Point point) => _path.LineTo(point.X, point.Y);

    /// <summary>A disc as wide as the border at a length along the run.</summary>
    private void Dot(float at)
    {
        int i = At(at, out float t);
        Point outer = Lerp(_outer, i, t), inner = Lerp(_inner, i, t);
        float radius = WidthAt(at) / 2;
        if (radius > 0)
            _path.AddCircle(new Point((outer.X + inner.X) / 2, (outer.Y + inner.Y) / 2), radius);
    }

    private float WidthAt(float at)
    {
        int i = At(at, out float t);
        return _widths[i] + (_widths[i + 1] - _widths[i]) * t;
    }

    /// <summary>The segment a length along the run lies in, and how far into it from 0 to 1.</summary>
    private int At(float at, out float t)
    {
        int low = 0, high = _count - 1;
        while (high - low > 1)
        {
            int middle = (low + high) / 2;
            if (_at[middle] <= at)
                low = middle;
            else
                high = middle;
        }

        float length = _at[low + 1] - _at[low];
        t = length > 0 ? Math.Clamp((at - _at[low]) / length, 0, 1) : 0;
        return low;
    }

    private static Point Lerp(Point[] points, int i, float t)
    {
        Point a = points[i], b = points[i + 1];
        return new Point(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
    }

    /// <summary>
    /// Adds the corner at the end of a side (top, right, bottom, left), from where the border first turns to where the next
    /// side runs straight, and returns the length along the run of its middle. A corner square towards a side without a width
    /// is only the end of the other.
    /// </summary>
    private float Corner(Size size, int side, ReadOnlySpan<float> sides, ReadOnlySpan<float> radii, float device, bool runStarts)
    {
        // Along the side before, which is into the box from the side after, and along the side after, into it from the one before.
        (float X, float Y) d = side switch { 0 => (1, 0), 1 => (0, 1), 2 => (-1, 0), _ => (0, -1) };
        (float X, float Y) e = (-d.Y, d.X);
        var corner = new Point(side is 0 or 1 ? size.Width : 0, side is 1 or 2 ? size.Height : 0);
        float r = radii[side], before = sides[side], after = sides[(side + 1) & 3];

        // A point given by how far it is back from the corner along the side before, and on from it along the side after.
        Point P(float back, float on) => new(corner.X - d.X * back + e.X * on, corner.Y - d.Y * back + e.Y * on);

        if (!(r > 0) && !(before > 0 && after > 0))
        {
            Add(corner, runStarts ? P(after, 0) : P(0, before), runStarts ? after : before);
            return _at[_count - 1];
        }

        float back = MathF.Max(r, after), on = MathF.Max(r, before), middle;
        bool curved = r > before && r > after;
        Add(P(back, 0), P(back, before), before);
        if (r > 0)
        {
            // Chords that stay within 1/32 of a device pixel of the arc, an even number of them for the middle.
            float pixels = r * device;
            int half = Math.Clamp((int)MathF.Ceiling(MathF.PI / 8 / MathF.Acos(MathF.Max(0, 1 - 1 / (32 * MathF.Max(pixels, 1))))), 1, 64);
            int middleIndex = 0;
            for (int i = 0; i <= 2 * half; i++)
            {
                (float sin, float cos) = MathF.SinCos(MathF.PI / 4 * i / half);
                Point inner = curved ? P(r - (r - after) * sin, r - (r - before) * cos) : P(after, before);
                Add(P(r - r * sin, r - r * cos), inner, before + (after - before) * i / (2 * half));
                if (i == half)
                    middleIndex = _count - 1;
            }

            middle = _at[middleIndex];
        }
        else
        {
            Add(corner, P(after, before), (before + after) / 2);
            middle = _at[_count - 1];
        }

        Add(P(0, on), P(after, on), after);
        return middle;
    }

    private void Add(Point outer, Point inner, float width)
    {
        float at = 0;
        if (_count > 0)
        {
            Point o = _outer[_count - 1], i = _inner[_count - 1];
            float dx = (outer.X + inner.X - o.X - i.X) / 2, dy = (outer.Y + inner.Y - o.Y - i.Y) / 2;
            at = _at[_count - 1] + MathF.Sqrt(dx * dx + dy * dy);
        }

        if (_count == _outer.Length)
        {
            Array.Resize(ref _outer, _count * 2);
            Array.Resize(ref _inner, _count * 2);
            Array.Resize(ref _widths, _count * 2);
            Array.Resize(ref _at, _count * 2);
        }

        _outer[_count] = outer;
        _inner[_count] = inner;
        _widths[_count] = width;
        _at[_count++] = at;
    }
}
