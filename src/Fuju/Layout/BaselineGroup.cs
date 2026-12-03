namespace Fuju;

/// <summary>
/// The children of a row, or of a line of a flow, that align by their first line of text (<see cref="Align.Baseline"/>),
/// gathered to find where each one goes. The group's top is at zero.
/// </summary>
/// <remarks>
/// The children with a line have their baselines on one line, as low as the deepest first baseline among them needs. A
/// child without one is centred on the middle of that line's letters, taking the child whose letters are tallest; the
/// shared baseline moves down as far as such a child needs to keep its top inside the group. Without any text the
/// children are centred on each other. Add every child first, then read where each goes. The shared baseline and every
/// top are on the device pixel grid: with first lines that are on it (as a text's is), the baselines meet exactly.
/// </remarks>
internal struct BaselineGroup
{
    private readonly PixelGrid _grid;
    private float _baseline;
    private float _letters;
    private float _halfBox;
    private float _descent;
    private bool _hasText;
    private bool _hasBox;

    /// <summary>Creates an empty group whose places are on a grid.</summary>
    public BaselineGroup(PixelGrid grid)
    {
        _grid = grid;
    }

    /// <summary>Whether nothing has been added.</summary>
    public readonly bool IsEmpty => !_hasText && !_hasBox;

    /// <summary>Adds a child: its first line (<see cref="TextLine.None"/> for none) and its height.</summary>
    public void Add(TextLine line, float height)
    {
        if (line.IsNone)
        {
            _halfBox = MathF.Max(_halfBox, height / 2);
            _hasBox = true;
            return;
        }

        _descent = _hasText ? MathF.Max(_descent, height - line.Baseline) : height - line.Baseline;
        _baseline = MathF.Max(_baseline, line.Baseline);
        _letters = MathF.Max(_letters, line.LetterMiddle);
        _hasText = true;
    }

    /// <summary>The shared baseline, down from the group's top.</summary>
    public readonly float Baseline => _grid.Round(MathF.Max(_baseline, _letters + _halfBox));

    /// <summary>
    /// The group's height: the lowest bottom of its children where <see cref="TopOf"/> puts them. Children whose heights are
    /// on the grid (every measured node's is) end exactly there.
    /// </summary>
    public readonly float Height
    {
        get
        {
            float baseline = Baseline;
            float height = _hasText ? _grid.Round(baseline + _descent) : 0;
            if (_hasBox)
                height = MathF.Max(height, _grid.Round(baseline - _letters + _halfBox));
            return height;
        }
    }

    /// <summary>Where the top of a child added with this line and height goes, down from the group's top.</summary>
    public readonly float TopOf(TextLine line, float height) =>
        _grid.Round(line.IsNone ? Baseline - _letters - (height / 2) : Baseline - line.Baseline);

    /// <summary>
    /// How far down the group goes in an extent taller than it, to be centred there: half the free space, rounded to the
    /// grid once, so that every child moves alike; zero when the extent is not taller than the group.
    /// </summary>
    /// <param name="extent">The height the group is placed in: a row's height, a line's thickness, a grid row's.</param>
    public readonly float OffsetIn(float extent) => _grid.Round(MathF.Max(0, (extent - Height) / 2));
}
