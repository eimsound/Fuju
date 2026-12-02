namespace Fuju.Graphics;

/// <summary>
/// One texture of an atlas and the packing of rectangles into it: shelf packing with freeing.
/// </summary>
/// <remarks>
/// Rectangles go left to right on horizontal shelves, each shelf as tall as the first rectangle that
/// opened it. A rectangle goes onto the first shelf that is tall enough without wasting more than a
/// quarter of its height, into a freed gap of the shelf if one is wide enough, else after the shelf's
/// last rectangle; otherwise a new shelf is opened below the last. Freed space is merged with free
/// neighbours; a page whose every rectangle is freed starts over empty.
/// </remarks>
internal sealed class AtlasPage
{
    private readonly List<Shelf> _shelves = [];
    private readonly List<Shelf> _spare = []; // Shelves of a page that started over, reused so that recycling allocates nothing.
    private int _nextY;

    public AtlasPage(TextureId texture, int size)
    {
        Texture = texture;
        Size = size;
    }

    /// <summary>The page's texture.</summary>
    public TextureId Texture { get; }

    /// <summary>The side of the page, in texels.</summary>
    public int Size { get; }

    /// <summary>The number of rectangles allocated and not freed.</summary>
    public int LiveCount { get; private set; }

    /// <summary>Finds room for a rectangle.</summary>
    /// <param name="width">The width, in texels.</param>
    /// <param name="height">The height, in texels.</param>
    /// <param name="x">The left edge of the room found.</param>
    /// <param name="y">The top edge of the room found.</param>
    /// <param name="shelf">The shelf it is on, for <see cref="Free"/>.</param>
    /// <returns>Whether there was room.</returns>
    public bool TryAllocate(int width, int height, out int x, out int y, out int shelf)
    {
        for (int i = 0; i < _shelves.Count; i++)
        {
            Shelf s = _shelves[i];
            if (height > s.Height || s.Height > height + (height >> 2) + 1)
                continue;

            // A freed gap first, then the end of the shelf.
            for (int g = 0; g < s.Gaps.Count; g++)
            {
                (int gapX, int gapWidth) = s.Gaps[g];
                if (gapWidth < width)
                    continue;
                if (gapWidth == width)
                    s.Gaps.RemoveAt(g);
                else
                    s.Gaps[g] = (gapX + width, gapWidth - width);
                x = gapX;
                y = s.Y;
                shelf = i;
                LiveCount++;
                return true;
            }

            if (s.End + width <= Size)
            {
                x = s.End;
                y = s.Y;
                s.End += width;
                shelf = i;
                LiveCount++;
                return true;
            }
        }

        if (_nextY + height <= Size)
        {
            Shelf opened;
            if (_spare.Count > 0)
            {
                opened = _spare[^1];
                _spare.RemoveAt(_spare.Count - 1);
                opened.Reset(_nextY, height);
            }
            else
            {
                opened = new Shelf(_nextY, height);
            }

            opened.End = width;
            _shelves.Add(opened);
            x = 0;
            y = _nextY;
            _nextY += height;
            shelf = _shelves.Count - 1;
            LiveCount++;
            return true;
        }

        x = y = shelf = 0;
        return false;
    }

    /// <summary>Gives back a rectangle allocated on a shelf.</summary>
    public void Free(int shelf, int x, int width)
    {
        LiveCount--;
        if (LiveCount == 0)
        {
            _spare.AddRange(_shelves);
            _shelves.Clear();
            _nextY = 0;
            return;
        }

        Shelf s = _shelves[shelf];
        int start = x;
        int end = x + width;

        // Merge with adjacent gaps.
        for (int g = s.Gaps.Count - 1; g >= 0; g--)
        {
            (int gapX, int gapWidth) = s.Gaps[g];
            if (gapX + gapWidth == start || gapX == end)
            {
                start = Math.Min(start, gapX);
                end = Math.Max(end, gapX + gapWidth);
                s.Gaps.RemoveAt(g);
            }
        }

        if (end == s.End)
            s.End = start;
        else
            s.Gaps.Add((start, end - start));
    }

    private sealed class Shelf(int y, int height)
    {
        public int Y { get; private set; } = y;

        public int Height { get; private set; } = height;

        public void Reset(int y, int height)
        {
            Y = y;
            Height = height;
            End = 0;
            Gaps.Clear();
        }

        /// <summary>Where the shelf's last rectangle ends.</summary>
        public int End { get; set; }

        /// <summary>Freed space before <see cref="End"/>, as (x, width).</summary>
        public List<(int X, int Width)> Gaps { get; } = [];
    }
}
