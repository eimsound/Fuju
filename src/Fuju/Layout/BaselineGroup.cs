namespace Fuju;

/// <summary>
/// Children placed side by side that align by their first line of text (<see cref="Align.Baseline"/>), gathered to find
/// where each one goes: what a row, a line of a wrap and a row of a grid use, for a container of one's own to place
/// children the same way. The group's top is at zero.
/// </summary>
/// <remarks>
/// <para>
/// The children with a line (<see cref="Node.FirstLine"/>) have their baselines on one line, as low as the deepest first
/// baseline among them needs. A child without one (an icon, a box) is centred on the middle of that line's letters,
/// taking the child whose letters are tallest; the shared baseline moves down as far as such a child needs to keep its
/// top inside the group. Without any text the children are centred on each other. The group is as tall as the lowest
/// bottom among them (<see cref="Height"/>); placed in something taller, it is centred there as a whole
/// (<see cref="OffsetIn"/>), every child moved alike.
/// </para>
/// <para>
/// Add every child after measuring it, then read where each goes. The shared baseline, every top and the offset are on
/// the device pixel grid the group is created with: with first lines that are on it (as a text's is) the baselines meet
/// exactly. The struct holds a few numbers and allocates nothing; a container that reads each child's line once keeps
/// the lines itself, as it reads them. Reading <see cref="Node.FirstLine"/> makes the container's layout depend on it
/// (see that property), which is what keeps the alignment right when a child's text changes.
/// </para>
/// <para>In a container's <see cref="Layout.Arrange"/>, after measuring the children:</para>
/// <code>
/// var group = new BaselineGroup(children.Grid);
/// for (int i = 0; i &lt; children.Count; i++)
///     group.Add(lines[i] = children[i].FirstLine, children[i].Size.Height);
/// float height = MathF.Max(group.Height, othersHeight);
/// float top = group.OffsetIn(height);
/// for (int i = 0; i &lt; children.Count; i++)
///     children[i].Place(x[i], top + group.TopOf(lines[i], children[i].Size.Height));
/// </code>
/// </remarks>
public struct BaselineGroup
{
    private readonly PixelGrid _grid;
    private float _baseline;
    private float _letters;
    private float _halfBox;
    private float _descent;
    private bool _hasText;
    private bool _hasBox;

    /// <summary>Creates an empty group whose places are on a grid.</summary>
    /// <param name="grid">The device pixel grid of the layout pass: <see cref="LayoutChildren.Grid"/>, <see cref="LayoutPass.Grid"/>.</param>
    public BaselineGroup(PixelGrid grid)
    {
        _grid = grid;
    }

    /// <summary>Whether no child has been added.</summary>
    public readonly bool IsEmpty => !_hasText && !_hasBox;

    /// <summary>The shared baseline, down from the group's top.</summary>
    public readonly float Baseline => _grid.Round(MathF.Max(_baseline, _letters + _halfBox));

    /// <summary>
    /// The group's height: the lowest bottom of its children where <see cref="TopOf"/> puts them; zero when it is empty.
    /// Children whose heights are on the grid (every measured node's is) end exactly there.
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

    /// <summary>Adds a child, measured.</summary>
    /// <param name="line">Its first line, from its top (<see cref="Node.FirstLine"/>); <see cref="TextLine.None"/> for none.</param>
    /// <param name="height">Its height.</param>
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

    /// <summary>Where the top of a child added with this line and height goes, down from the group's top.</summary>
    /// <param name="line">The line the child was added with.</param>
    /// <param name="height">The height the child was added with.</param>
    public readonly float TopOf(TextLine line, float height) =>
        _grid.Round(line.IsNone ? Baseline - _letters - (height / 2) : Baseline - line.Baseline);

    /// <summary>
    /// How far down the group's top goes to centre the group in an extent taller than it: half the free space, rounded to
    /// the grid once, so that every child moves alike and distances inside the group do not change; zero when the extent
    /// is not taller than the group, which then stays at the top.
    /// </summary>
    /// <param name="extent">The height the group is placed in: a row's height, a line's thickness, a grid row's.</param>
    public readonly float OffsetIn(float extent) => _grid.Round(MathF.Max(0, (extent - Height) / 2));
}
